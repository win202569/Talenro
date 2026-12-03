using System.Buffers.Binary;
namespace Talenro.Observation.CloseGuardian;

public sealed record PipeConfiguration(string UserSid,bool Duplex,bool Overlapped,bool FirstInstance,
    int MaxInstances,bool RejectRemote,bool ExplicitUserAcl);
public interface IPipeResource:IDisposable
{
    ValueTask<int> ReadAsync(Memory<byte> destination,CancellationToken ct);
    ValueTask<int> WriteAsync(ReadOnlyMemory<byte> source,CancellationToken ct);
}
public interface IPipeAcceptor
{ ValueTask<IPipeResource> AcceptAsync(PipeConfiguration configuration,CancellationToken ct); }
public sealed class PipeLease:IDisposable
{
    private readonly object gate=new();
    private readonly TaskCompletionSource settled=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int users;
    private bool closed;
    internal bool IsClosed {get {lock(gate)return closed;}}
    internal PipeLease(IPipeResource resource) { Resource=resource??throw new ArgumentNullException(nameof(resource)); }
    internal IPipeResource Resource { get; }
    public Task Settled=>settled.Task;
    internal IDisposable Hold()
    { lock(gate) { ObjectDisposedException.ThrowIf(closed,this); users++; return new HoldToken(this); } }
    private sealed class HoldToken(PipeLease lease):IDisposable
    { private PipeLease? owner=lease; public void Dispose()=>Interlocked.Exchange(ref owner,null)?.Drop(); }
    private void Drop() { lock(gate) { users--; if(closed && users==0) Release(); } }
    private void Release() { try { Resource.Dispose(); settled.TrySetResult(); } catch { settled.TrySetException(new InvalidOperationException("PipeReleaseFailed")); } }
    public void Dispose() { lock(gate) { if(closed)return; closed=true; if(users==0)Release(); } }
}
// Gateways and waiters MUST return promptly to their first asynchronous suspension.
// A synchronously blocked submission cannot be interrupted by this managed wrapper.
// No background native worker, timer or default gateway is constructed here.
internal static class BoundedPort
{
    // Only this owner cancels the source. Every caller joins the SAME invocation,
    // not a later CancelAsync call which may return before prior callbacks retire.
    private sealed class CancellationOwner:IDisposable
    {
        private readonly object gate=new();
        internal readonly CancellationTokenSource Source=new();
        private Task<bool>? cancellation;
        internal Task<bool> Request() { lock(gate)return cancellation??=Cancel(Source); }
        public void Dispose()=>Source.Dispose();
    }
    internal static long? Now(IGuardianClock clock,long deadline,bool inclusiveHandshake=false)
    {
        var r=clock.ElapsedMs();
        return deadline is >0 and <=360000 && r.Status==AdapterStatus.Success && r.Value?.Value is >=0 &&
            (r.Value.Value<deadline || (inclusiveHandshake && deadline<=10000 && r.Value.Value==deadline)) ? r.Value.Value : null;
    }
    internal static async ValueTask<AdapterResult<T>> Run<T>(Func<CancellationToken,Task<T>> action,
        IGuardianClock clock,IDeadlineWaiter waiter,long deadline,CancellationToken ct,Func<T,Task>? discard=null,bool inclusiveHandshake=false,OperationContext? owner=null) where T:class
    {
        if(ct.IsCancellationRequested || Now(clock,deadline,inclusiveHandshake) is null) return new(AdapterStatus.TimedOut,null,"PortDeadline");
        // Reserve independent lifetime before the waiter/action can start. Not derived
        // from the caller-visible result or its optional Settlement property.
        var lifetime=owner?.RegisterPort(clock,deadline,ct);
        var cancellationOwner=new CancellationOwner();
        var operationCancel=cancellationOwner.Source; var waitCancel=new CancellationTokenSource();
        Task<T>? operation=null;
        Task? timeout=null;
        bool delivered=false;
        var settlement=new TaskCompletionSource<PortSettlement>(TaskCreationOptions.RunContinuationsAsynchronously);
        AdapterResult<T> Report(AdapterStatus status,T? value,string error)=>new(status,value,error){Settlement=settlement.Task};
        try
        {
            using var forwardCancellation=ct.Register(()=>{_=cancellationOwner.Request();});
            var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration=ct.Register(()=>cancelled.TrySetResult());
            // Millisecond observations: first invalid value for inclusive handshake is deadline+1.
            // This flag cannot make the 300000/360000 caps inclusive or renew the origin.
            timeout=waiter.WaitUntilAsync(inclusiveHandshake && deadline<=10000?deadline+1:deadline,waitCancel.Token);
            // No submission after a cancellation/deadline observed while arming the waiter.
            if(ct.IsCancellationRequested || timeout.IsCompleted || Now(clock,deadline,inclusiveHandshake) is null)
                return Report(timeout.IsFaulted?AdapterStatus.Failed:AdapterStatus.TimedOut,null,"PortStartBlocked");
            operationCancel.Token.ThrowIfCancellationRequested();
            ct.ThrowIfCancellationRequested();
            operation=action(operationCancel.Token);
            var winner=await Task.WhenAny(operation,timeout,cancelled.Task).ConfigureAwait(false);
            if(winner==operation && Now(clock,deadline,inclusiveHandshake) is not null &&
                !ct.IsCancellationRequested && !timeout.IsCompleted)
            {
                var value=await operation.ConfigureAwait(false);
                delivered=value is not null;
                return value is null?Report(AdapterStatus.Failed,null,"MissingPortValue"):Report(AdapterStatus.Success,value,"");
            }
            return Report(timeout.IsFaulted?AdapterStatus.Failed:AdapterStatus.Unknown,null,"PortUnsettled");
        }
        catch { return Report(AdapterStatus.Failed,null,"PortFailed"); }
        finally
        {
            _=Settle(cancellationOwner,waitCancel,operation,timeout,delivered,discard,settlement,clock,lifetime);
        }
    }
    private static async Task<bool> Cancel(CancellationTokenSource cancel)
    { try { await cancel.CancelAsync().ConfigureAwait(false); return true; } catch { return false; } }
    private static async Task Settle<T>(CancellationOwner operationCancel,CancellationTokenSource waitCancel,
        Task<T>? operation,Task? timeout,bool delivered,Func<T,Task>? discard,TaskCompletionSource<PortSettlement> completion,IGuardianClock clock,TaskCompletionSource? lifetime)
    {
        // Cancellation acknowledgment is not task completion. Keep resources until actual
        // completion and expose pending settlement if either operation/waiter never ends.
        var cancelOperation=operationCancel.Request(); var cancelWait=Cancel(waitCancel);
        bool operationEnded=false,waiterEnded=false,cleanup=true,joinedCleanly=false; string error="";
        try
        {
            T? value=default;
            try { if(operation is not null)value=await operation.ConfigureAwait(false); }
            catch { error="OperationFailed"; }
            operationEnded=true;
            // A returned resource can still be used by its cancellation callback.
            // Do not discard it until that callback has actually retired.
            var operationCancellationEnded=await cancelOperation.ConfigureAwait(false);
            if(!delivered && value is not null && discard is not null)
            { try { await discard(value).ConfigureAwait(false); } catch { cleanup=false; error="CleanupFailed"; } }
            try { if(timeout is not null)await timeout.ConfigureAwait(false); }
            catch(OperationCanceledException) { }
            catch { error="WaiterFailed"; }
            waiterEnded=true;
            var cancellationEnded=operationCancellationEnded & await cancelWait.ConfigureAwait(false);
            joinedCleanly=cancellationEnded&&cleanup;
            if(!cancellationEnded)error="CancellationFailed";
            var observed=clock.ElapsedMs();
            long? completed=observed.Status==AdapterStatus.Success && observed.Value?.Value is >=0?observed.Value.Value:null;
            if(completed is null)error="SettlementClockInvalid";
            completion.TrySetResult(new(operation is not null,operationEnded,waiterEnded,cancellationEnded,cleanup,error,completed));
        }
        catch { completion.TrySetResult(new(operation is not null,operationEnded,waiterEnded,false,false,"SettlementFailed")); }
        finally
        {
            try { operationCancel.Dispose(); waitCancel.Dispose(); }
            catch { joinedCleanly=false; }
            if(joinedCleanly)lifetime?.TrySetResult();
            else lifetime?.TrySetException(new InvalidOperationException("PortRetirementFailed"));
        }
    }
}
public sealed record SendReceipt(long StartedMs,long CompletedMs,int BytesWritten,bool FullFrame);
public interface ILocalPipe
{ ValueTask<AdapterResult<PipeLease>> AcceptOnceAsync(long deadlineMs,CancellationToken ct); }
public interface IFrameTransport
{
    ValueTask<AdapterResult<byte[]>> ReadOneAsync(PipeLease pipe,long deadlineMs,CancellationToken ct);
    ValueTask<AdapterResult<SendReceipt>> SendOnceAsync(PipeLease pipe,ReadOnlyMemory<byte> frame,long deadlineMs,CancellationToken ct);
}
public sealed class LocalPipe(IPipeAcceptor acceptor,PipeConfiguration config,PeerPolicy policy,
    IGuardianClock clock,IDeadlineWaiter waiter):ILocalPipe,IFrameTransport,IRegisteredLocalPipe,IRegisteredFrameTransport
{
    private readonly object sessionGate=new();
    private int acceptClaim,reading,sending,failed;
    private bool Begin(ref int slot)
    { lock(sessionGate) { if(failed!=0 || slot!=0) { failed=1; return false; } slot=1; return true; } }
    private AdapterResult<T> Publish<T>(ref int slot,AdapterResult<T> result) where T:class
    {
        lock(sessionGate)
        {
            slot=0;
            if(result.Status!=AdapterStatus.Success)failed=1;
            return failed!=0 && result.Status==AdapterStatus.Success?result with {Status=AdapterStatus.Unknown,Value=null,ErrorCode="PipeSessionFailed"}:result;
        }
    }
    private void Fail() { lock(sessionGate)failed=1; }
    public ValueTask<AdapterResult<PipeLease>> AcceptOnceAsync(long deadlineMs,CancellationToken ct)=>AcceptCore(deadlineMs,ct,null);
    public ValueTask<AdapterResult<PipeLease>> AcceptRegisteredAsync(long deadlineMs,OperationContext owner)=>AcceptCore(Math.Min(deadlineMs,owner.DeadlineMs),owner.CancellationToken,owner);
    private async ValueTask<AdapterResult<PipeLease>> AcceptCore(long deadlineMs,CancellationToken ct,OperationContext? owner)
    {
        if(Interlocked.Exchange(ref acceptClaim,1)!=0 || !config.Duplex || !config.Overlapped || !config.FirstInstance ||
            config.MaxInstances!=1 || !config.RejectRemote || !config.ExplicitUserAcl ||
            string.IsNullOrWhiteSpace(policy.UserSid) || config.UserSid!=policy.UserSid)
            return new(AdapterStatus.Rejected,null,"PipeConfigurationRejected");
        return await BoundedPort.Run(async token=>new PipeLease(await acceptor.AcceptAsync(config,token).ConfigureAwait(false)),
            clock,waiter,Math.Min(deadlineMs,10000),ct,async lease=>{lease.Dispose(); await lease.Settled.ConfigureAwait(false);},inclusiveHandshake:true,owner:owner);
    }
    public ValueTask<AdapterResult<byte[]>> ReadOneAsync(PipeLease pipe,long deadlineMs,CancellationToken ct)=>ReadCore(pipe,deadlineMs,ct,null);
    public ValueTask<AdapterResult<byte[]>> ReadRegisteredAsync(PipeLease pipe,long deadlineMs,OperationContext owner)
    {owner.RequireResources(pipe);return ReadCore(pipe,Math.Min(deadlineMs,owner.DeadlineMs),owner.CancellationToken,owner);}
    private async ValueTask<AdapterResult<byte[]>> ReadCore(PipeLease pipe,long deadlineMs,CancellationToken ct,OperationContext? owner)
    {
        if(!Begin(ref reading))return new(AdapterStatus.Rejected,null,"PipeReadRejected");
        var result=await BoundedPort.Run(async token=>{
            using var hold=pipe.Hold();
            var prefix=new byte[4]; await Fill(prefix,token);
            var length=BinaryPrimitives.ReadUInt32LittleEndian(prefix);
            if(length is 0 or >4092)throw new InvalidOperationException();
            var bytes=new byte[length+4]; prefix.CopyTo(bytes,0); await Fill(bytes.AsMemory(4),token); return bytes;
            async Task Fill(Memory<byte> target,CancellationToken cancel)
            {
                int offset=0;
                while(offset<target.Length)
                {
                    cancel.ThrowIfCancellationRequested(); if(BoundedPort.Now(clock,deadlineMs) is null)throw new TimeoutException();
                    int count=await pipe.Resource.ReadAsync(target[offset..],cancel).ConfigureAwait(false);
                    if(count<=0 || count>target.Length-offset)throw new InvalidOperationException(); offset+=count;
                }
            }
        },clock,waiter,deadlineMs,ct,owner:owner);
        return Publish(ref reading,result);
    }
    public ValueTask<AdapterResult<SendReceipt>> SendOnceAsync(PipeLease pipe,ReadOnlyMemory<byte> frame,long deadlineMs,CancellationToken ct)=>SendCore(pipe,frame,deadlineMs,ct,null);
    public ValueTask<AdapterResult<SendReceipt>> SendRegisteredAsync(PipeLease pipe,ReadOnlyMemory<byte> frame,long deadlineMs,OperationContext owner)
    {owner.RequireResources(pipe);return SendCore(pipe,frame,Math.Min(deadlineMs,owner.DeadlineMs),owner.CancellationToken,owner);}
    private async ValueTask<AdapterResult<SendReceipt>> SendCore(PipeLease pipe,ReadOnlyMemory<byte> frame,long deadlineMs,CancellationToken ct,OperationContext? owner)
    {
        if(!Begin(ref sending))return new(AdapterStatus.Rejected,null,"PipeSendRejected");
        deadlineMs=Math.Min(deadlineMs,300000);
        if(frame.Length is <5 or >4096)
        { Fail(); return new(AdapterStatus.Rejected,null,"FrameLengthRejected"); }
        // Own an immutable buffer until actual completion, even after the public waiter returns.
        var bytes=frame.ToArray();
        if(bytes.Length is <5 or >4096 || BinaryPrimitives.ReadUInt32LittleEndian(bytes)!=(uint)(bytes.Length-4))
        { Fail(); return new(AdapterStatus.Rejected,null,"FrameLengthRejected"); }
        var result=await BoundedPort.Run(async token=>{
            using var hold=pipe.Hold();
            var start=BoundedPort.Now(clock,deadlineMs)??throw new TimeoutException();
            token.ThrowIfCancellationRequested();
            var count=await pipe.Resource.WriteAsync(bytes,token).ConfigureAwait(false);
            var end=BoundedPort.Now(clock,deadlineMs)??throw new TimeoutException();
            if(count!=bytes.Length)throw new InvalidOperationException();
            return new SendReceipt(start,end,count,true);
        },clock,waiter,deadlineMs,ct,owner:owner);
        return Publish(ref sending,result);
    }
}
