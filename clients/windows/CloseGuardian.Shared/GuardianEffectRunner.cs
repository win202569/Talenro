using System.Security.Cryptography;
namespace Talenro.Observation.CloseGuardian;

public sealed record GuardianRunnerPorts(GuardianPolicy Policy,ProcessIdentity Guardian,ProcessIdentity App,
    ProcessLease OriginalApp,PipeLease AppPipe,IPeerIdentity Identity,IFrameTransport Transport,IReceiptSink Receipts,
    IGuardianClock Clock,IDeadlineWaiter Deadlines,GuardianControlSession Control,GuardianHandshake Handshake,
    GuardianPhoneSteps Phone,ReadOnlyMemory<byte> ApplicationKey,
    Func<CancellationToken,Task<AdapterResult<byte[]>>> ReadControl,
    Func<CancellationToken,Task<AdapterResult<AdapterValue<bool>>>> ObserveParentLoss,
    Func<ReadOnlyMemory<byte>,long,CancellationToken,ValueTask<AdapterResult<SendReceipt>>> SendControlAck);

// The trusted composition supplies three distinct one-query adapters, all checking
// the same connected instance and retained original. Failure permanently consumes it.
public sealed class GuardianIdentityChecks(IPeerIdentity initial,IPeerIdentity claim,IPeerIdentity send):IPeerIdentity
{
    private int next,busy,failed;
    private PipeLease? originalPipe; private ProcessLease? originalProcess;
    public async ValueTask<AdapterResult<VerifiedPeer>> VerifyAsync(PipeLease pipe,ProcessLease process,
        ProcessIdentity expected,PeerRole role,long deadline,CancellationToken ct)
    {
        if(Interlocked.Exchange(ref busy,1)!=0){Interlocked.Exchange(ref failed,1);return new(AdapterStatus.Rejected,null,"IdentityOverlap");}
        try
        {
            if(failed!=0 || next>=3 || ReferenceEquals(initial,claim) || ReferenceEquals(initial,send) || ReferenceEquals(claim,send) ||
                (next!=0 && (!ReferenceEquals(pipe,originalPipe)||!ReferenceEquals(process,originalProcess))))
            {failed=1;return new(AdapterStatus.Rejected,null,"IdentityStageRejected");}
            originalPipe=pipe;originalProcess=process;
            var verifier=next++ switch {0=>initial,1=>claim,_=>send};
            var result=await verifier.VerifyAsync(pipe,process,expected,role,deadline,ct).ConfigureAwait(false);
            if(result.Status!=AdapterStatus.Success || result.Value is null)failed=1;
            return failed!=0?result with {Status=AdapterStatus.Rejected,Value=null,ErrorCode="IdentityStageRejected"}:result;
        }
        finally {Volatile.Write(ref busy,0);}
    }
}

public sealed class GuardianEffectRunner
{
    private readonly GuardianRunnerPorts p;
    private readonly byte[] key;
    private readonly List<Task> operations=[];
    private readonly List<Task<PortSettlement>> settlements=[];
    private readonly object retirementGate=new();
    private readonly GuardianState state;
    private readonly CancellationTokenSource stop=new();
    private int started;
    private long last=-1;
    private ulong receiptSequence=1;
    private bool terminal,armed,claiming,sent,missingSettlement;
    private CloseReason reason;
    private BoundSession? bound;
    private VerifiedPeer? peer;
    private Task? work;
    private Action<long>? finishWork;
    public Task ResourcesSettled {get;private set;}=Task.CompletedTask;
    public bool RequestTimely=>state.RequestTimely;
    // A guardian alone cannot certify original exit or a finalized observation.
    public bool Finalized=>false;
    public GuardianEffectRunner(GuardianRunnerPorts ports)
    {
        p=ports??throw new ArgumentNullException(nameof(ports));
        if(!GuardianValidation.Policy(p.Policy)||p.Policy.T0Ticks<=0||!GuardianValidation.Identity(p.Guardian)||
            !GuardianValidation.Identity(p.App)||p.OriginalApp is null||!GuardianValidation.SameIdentity(p.OriginalApp.Identity,p.App)||
            p.AppPipe is null||p.Identity is null||p.Transport is null||p.Receipts is null||p.Clock is null||p.Deadlines is null||
            p.Control is null||p.Handshake is null||p.Phone is null||p.ApplicationKey.Length!=32||p.ReadControl is null||
            p.ObserveParentLoss is null||p.SendControlAck is null)throw new ArgumentException("RunnerConfigurationRejected");
        key=p.ApplicationKey.ToArray();state=new(p.App);
    }
    private long Now()
    {
        var value=p.Clock.ElapsedMs();
        if(value.Status!=AdapterStatus.Success||value.Value is null||value.Value.Value<0||value.Value.Value<last)throw new InvalidOperationException();
        return last=value.Value.Value;
    }
    private Task<AdapterResult<T>> Track<T>(Task<AdapterResult<T>> operation) where T:class
    {
        async Task<AdapterResult<T>> Collect()
        {
            var result=await operation.ConfigureAwait(false);
            lock(retirementGate){if(result.Settlement is null)missingSettlement=true;else settlements.Add(result.Settlement);}
            return result;
        }
        var tracked=Collect();operations.Add(tracked);return tracked;
    }
    private void Submit<T>(ValueTask<AdapterResult<T>> operation,Action<AdapterResult<T>,long> completed) where T:class
    {var task=Track(operation.AsTask());work=task;finishWork=now=>completed(task.GetAwaiter().GetResult(),now);}
    private bool Success<T>(AdapterResult<T> result) where T:class=>result.Status==AdapterStatus.Success&&result.Value is not null;
    private bool Peer(AdapterResult<VerifiedPeer> result)
    {
        if(!Success(result)||result.Value!.Role!=PeerRole.Application||!GuardianValidation.SameIdentity(result.Value.Identity,p.App)||
            !GuardianIdentity.Verify(p.App,result.Value.Evidence)){terminal=true;return false;}
        peer=result.Value;return true;
    }
    private void Verify(Action<long> next,long deadline)
    {Submit(p.Identity.VerifyAsync(p.AppPipe,p.OriginalApp,p.App,PeerRole.Application,deadline,stop.Token),(r,n)=>{if(Peer(r))next(n);});}
    private void Receipt(string evt,long now,Action<long> next)
    {
        bool context=evt=="CONTEXT",identity=context||evt=="BOUND",request=evt is "CLAIM" or "SEND_STARTED" or "SEND_COMPLETE";
        var row=new ReceiptRow(p.Policy.RunId,p.Policy.Digest,PeerRole.Guardian,receiptSequence++,evt,now,"COMPLETED",
            new(p.App,identity?peer!.Evidence:null,context?p.Policy.T0Ticks:null,context?p.Policy.Frequency:null,
                request?reason:null,null,null,context?p.Policy.Digest:null,null,false));
        Submit(p.Receipts.AppendAsync(row,armed?300000:10001,stop.Token),(r,n)=>{
            if(!Success(r)||r.Value!.CompletedMs<now||r.Value.CompletedMs>n||n>=(armed?300000:10001)){terminal=true;return;}next(n);});
    }
    private void ReadHandshake()
    {
        Submit(p.Transport.ReadOneAsync(p.AppPipe,10001,stop.Token),(r,n)=>{
            if(!Success(r)||n>10000){terminal=true;return;}
            var progress=p.Handshake.Receive(r.Value!,n);
            if(progress.Status==AdapterStatus.Pending){WriteHandshake(n);return;}
            if(!Success(progress)||!p.Control.RecordAppBound(progress.Value!,n)){terminal=true;return;}
            bound=progress.Value;armed=true;
            state.Advance(new(GuardianEventKind.Bound,peer!.Evidence,true),n);
            Receipt("BOUND",n,SendBoundAck);
        });
    }
    private void WriteHandshake(long now)
    {
        var prepared=p.Handshake.PrepareNextOutbound(now);
        if(!Success(prepared)){terminal=true;return;}var bytes=prepared.Value!;
        Submit(p.Transport.SendOnceAsync(p.AppPipe,bytes,10001,stop.Token),(r,n)=>{
            if(!Full(r,bytes.Length,10001,n)||p.Handshake.Sent(bytes,r.Value!.CompletedMs).Status!=AdapterStatus.Pending)
            {terminal=true;return;}ReadHandshake();});
    }
    private bool Full(AdapterResult<SendReceipt> r,int length,long deadline,long now)=>Success(r)&&r.Value!.FullFrame&&
        r.Value.BytesWritten==length&&r.Value.StartedMs>=0&&r.Value.CompletedMs>=r.Value.StartedMs&&r.Value.CompletedMs<deadline&&r.Value.CompletedMs<=now&&now<deadline;
    private void SendBoundAck(long now)
    {
        var prepared=p.Control.PrepareAcknowledgement(now);
        if(!Success(prepared)){p.Control.TransportFailed();return;}
        var bytes=prepared.Value!;
        Submit(p.SendControlAck(bytes,10001,stop.Token),(r,n)=>{
            if(!Full(r,bytes.Length,10001,n))p.Control.TransportFailed();
            else p.Control.Sent(bytes,r.Value!.CompletedMs);
            // No failed control delivery can undo the already-bound app session.
        });
    }
    private void Claim(CloseReason selected,long now)
    {
        if(claiming||sent||!armed)return;claiming=true;reason=selected;p.Phone.Cancel();
        Verify(n=>{
            var kind=selected==CloseReason.Early?GuardianEventKind.Early:selected==CloseReason.ParentLost?GuardianEventKind.ParentLost:GuardianEventKind.Tick;
            if(state.Advance(new(kind,peer!.Evidence,true),n).Effect!=CloseEffect.ClaimReceipt){terminal=true;return;}
            Receipt("CLAIM",n,m=>{
                if(state.Advance(new(GuardianEventKind.ClaimWritten,peer!.Evidence,true),m).Effect!=CloseEffect.SendClose){terminal=true;return;}
                Receipt("SEND_STARTED",m,_=>Verify(SendClose,300000));
            });
        },300000);
    }
    private void SendClose(long now)
    {
        if(sent||now>=300000||bound is null||stop.IsCancellationRequested){terminal=true;return;}
        var bytes=GuardianProtocol.Encode(new(ChannelDomain.Application,FrameDirection.GuardianToApp,FrameKind.CloseNormal,p.Policy,
            bound.NextSend,p.Guardian,p.App,bound.GuardianChallenge,bound.AppChallenge,300000,reason),key);
        if(Now()>=300000||stop.IsCancellationRequested){terminal=true;return;}
        sent=true;
        Submit(p.Transport.SendOnceAsync(p.AppPipe,bytes,300000,stop.Token),(r,n)=>{
            if(!Full(r,bytes.Length,300000,n)){terminal=true;return;}
            state.Advance(new(GuardianEventKind.SendComplete,Verified:true),n);
            Receipt("SEND_COMPLETE",n,_=>{});
        });
    }
    public async Task<AdapterStatus> RunAsync(CancellationToken ct)
    {
        if(Interlocked.Exchange(ref started,1)!=0)return AdapterStatus.Rejected;
        var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration=ct.Register(()=>cancelled.TrySetResult());
        Task? tick=null; Task<AdapterResult<byte[]>>? control=null;Task<AdapterResult<AdapterValue<bool>>>? parent=null;
        try
        {
            if(ct.IsCancellationRequested||Now()>10000)return AdapterStatus.Rejected;
            control=Track(p.ReadControl(stop.Token));parent=Track(p.ObserveParentLoss(stop.Token));
            state.Advance(new(GuardianEventKind.Ready,Verified:true),0);
            Verify(n=>{
                state.Advance(new(GuardianEventKind.Launch,peer!.Evidence,true,LaunchedTarget:p.App),n);
                Receipt("CONTEXT",n,_=>ReadHandshake());
            },10001);
            long nextDeadline=10001;
            while(!terminal)
            {
                var now=Now();
                if(ct.IsCancellationRequested||now>=360000||(!armed&&now>10000)||(!sent&&now>=300000))break;
                // Prefer already-ready deadlines and cancellation over queued effects.
                if(work?.IsCompleted==true){var complete=finishWork!;work=null;finishWork=null;complete(now);continue;}
                if(armed&&work is null&&!claiming)
                {
                    if(now>=290000){Claim(CloseReason.Deadline,now);continue;}
                    if(parent?.IsCompleted==true)
                    {var result=await parent.ConfigureAwait(false);parent=null;if(!Success(result)){terminal=true;continue;}if(result.Value!.Value){Claim(CloseReason.ParentLost,now);continue;}}
                    if(control?.IsCompleted==true)
                    {
                        var result=await control.ConfigureAwait(false);control=null;
                        if(!Success(result)){p.Control.TransportFailed();Claim(CloseReason.ParentLost,now);continue;}
                        var message=p.Control.Receive(result.Value!,now);
                        if(!Success(message)){terminal=true;continue;}
                        if(message.Value!.Intent is ControlIntent.EarlyClose or ControlIntent.Abort){Claim(CloseReason.Early,now);continue;}
                    }
                }
                var desired=!armed?10001:!claiming?290000:!sent?300000:360000;
                if(tick is null||nextDeadline!=desired){nextDeadline=desired;tick=p.Deadlines.WaitUntilAsync(desired,stop.Token);operations.Add(tick);}
                if(tick.IsFaulted||tick.IsCanceled){terminal=true;break;}
                var wake=new List<Task>{tick,cancelled.Task};if(work is not null)wake.Add(work);
                if(armed&&work is null&&!claiming){if(control is not null)wake.Add(control);if(parent is not null)wake.Add(parent);}
                await Task.WhenAny(wake).ConfigureAwait(false);
            }
            return AdapterStatus.Unknown;
        }
        catch {return AdapterStatus.Failed;}
        finally
        {
            p.Phone.Cancel();CryptographicOperations.ZeroMemory(key);p.Handshake.Dispose();
            ResourcesSettled=Retire();
        }
    }
    private async Task Retire()
    {
        try
        {
            await stop.CancelAsync().ConfigureAwait(false);
            try {await Task.WhenAll(operations).ConfigureAwait(false);}catch{}
            Task<PortSettlement>[] pending;lock(retirementGate)pending=settlements.ToArray();
            await Task.WhenAll(pending).ConfigureAwait(false);
            if(missingSettlement||pending.Any(t=>!t.Result.AllSettled))throw new InvalidOperationException("RetirementUnproved");
            p.AppPipe.Dispose();p.OriginalApp.Dispose();
            await Task.WhenAll(p.AppPipe.Settled,p.OriginalApp.Settled).ConfigureAwait(false);
        }
        finally {stop.Dispose();}
    }
}
