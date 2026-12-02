using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianEffectRunnerTests
{
    internal sealed class Fixture
    {
        internal readonly GuardianTransportTests.Time Time=new(){Now=500};
        internal readonly GuardianTransportTests.Pipe Pipe=new();
        internal readonly GuardianPhoneSteps Phone=new();
        internal readonly GuardianFrame Full=GuardianHandshakeTests.Full;
        internal readonly List<ReceiptRow> Rows=[];
        internal readonly List<GuardianFrame> Sends=[];
        internal readonly List<long> Waits=[];
        internal TaskCompletionSource<AdapterResult<ReceiptStamp>>? HoldClaim;
        internal int IdentityCalls;
        internal int InvalidCheck;
        internal long? SendCompletion;
        internal bool Partial;
        internal bool OmitSettlement;
        internal readonly TaskCompletionSource Claim=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Closed=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource SendRecorded=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<AdapterResult<byte[]>> ControlRead=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<AdapterResult<AdapterValue<bool>>> Parent=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal GuardianEffectRunner Runner;
        internal Fixture()
        {
            var control=GuardianHandshakeTests.Control(PeerRole.Guardian);
            GuardianHandshakeTests.Send(control,GuardianControlProtocolTests.Ready,1);
            control.Receive(GuardianHandshakeTests.CW(GuardianControlProtocolTests.Assigned),500);
            control.RecordAdoption(GuardianHandshakeTests.Evidence(Full.App));
            GuardianHandshakeTests.Send(control,GuardianHandshakeTests.Ack(2),500);
            var process=new ProcessLease(new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(Full.App)),Full.App);
            IPeerIdentity Verify()=>new PeerIdentity(GuardianPeerIdentityTests.Policy,new Identity(this),Time,Time);
            Runner=new(new(Full.Policy,Full.Guardian,Full.App,process,new PipeLease(Pipe),new GuardianIdentityChecks(Verify(),Verify(),Verify()),
                new Transport(this),new Receipts(this),Time,new Waiter(this),control,GuardianHandshakeTests.Guardian(),Phone,
                GuardianProtocolTests.Key,
                token=>{token.Register(()=>ControlRead.TrySetResult(Result<byte[]>(AdapterStatus.Unknown,null)));return ControlRead.Task;},
                token=>{token.Register(()=>Parent.TrySetResult(Result<AdapterValue<bool>>(AdapterStatus.Unknown,null)));return Parent.Task;},
                (bytes,deadline,token)=>ValueTask.FromResult(Result(AdapterStatus.Success,new SendReceipt(Time.Now,Time.Now,bytes.Length,true)))));
        }
        internal AdapterResult<T> Result<T>(AdapterStatus status,T? value) where T:class => new(status,value,"")
        { Settlement=OmitSettlement?null:Task.FromResult(new PortSettlement(true,true,true,true,true,"",Time.Now)) };
        private sealed class Identity(Fixture f):IPeerProbe
        {
            public ValueTask<ProcessFacts> QueryAsync(IPipeResource pipe,IProcessResource retained,CancellationToken ct)
            {
                f.IdentityCalls++;
                var facts=GuardianPeerIdentityTests.Facts(f.Full.App);
                if(f.IdentityCalls==f.InvalidCheck)facts=facts with {Identity=facts.Identity with {RetainedCreation=facts.Identity.RetainedCreation+1}};
                return ValueTask.FromResult(facts);
            }
        }
        private sealed class Transport(Fixture f):IFrameTransport
        {
            private int read;
            public ValueTask<AdapterResult<byte[]>> ReadOneAsync(PipeLease pipe,long deadline,CancellationToken ct)
            { var item=GuardianHandshakeTests.Transcript[read*2];read++;return ValueTask.FromResult(f.Result(AdapterStatus.Success,GuardianHandshakeTests.Wire(item))); }
            public ValueTask<AdapterResult<SendReceipt>> SendOnceAsync(PipeLease pipe,ReadOnlyMemory<byte> bytes,long deadline,CancellationToken ct)
            {
                var frame=GuardianProtocol.Decode(bytes.Span,GuardianProtocolTests.Key); f.Sends.Add(frame);
                if(frame.Kind==FrameKind.CloseNormal){if(f.SendCompletion is long time)f.Time.Now=time;f.Closed.TrySetResult();}
                return ValueTask.FromResult(f.Result(AdapterStatus.Success,new SendReceipt(f.Time.Now,f.Time.Now,bytes.Length,frame.Kind!=FrameKind.CloseNormal||!f.Partial)));
            }
        }
        private sealed class Receipts(Fixture f):IReceiptSink
        {
            public ValueTask<AdapterResult<ReceiptStamp>> AppendAsync(ReceiptRow row,long deadline,CancellationToken ct)
            { f.Rows.Add(row);if(row.Event=="SEND_COMPLETE")f.SendRecorded.TrySetResult();if(row.Event=="CLAIM"){f.Claim.TrySetResult();if(f.HoldClaim is not null)return new(f.HoldClaim.Task);}return ValueTask.FromResult(f.Result(AdapterStatus.Success,new ReceiptStamp(f.Time.Now))); }
        }
        private sealed class Waiter(Fixture f):IDeadlineWaiter
        { public Task WaitUntilAsync(long deadline,CancellationToken ct){f.Waits.Add(deadline);return f.Time.WaitUntilAsync(deadline,ct);} }
        internal async Task Finish(Task<AdapterStatus> run)
        { Time.Advance(360000);Assert.Equal(AdapterStatus.Unknown,await run.WaitAsync(TimeSpan.FromSeconds(5))); }
    }
    [Fact] public async Task TimerProgressesWhileControlReadNeverCompletes()
    {
        var f=new Fixture();var run=f.Runner.RunAsync(default);
        f.Time.Advance(289999);Assert.DoesNotContain(f.Rows,r=>r.Event=="CLAIM");
        f.Time.Advance(290000);await f.Closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Single(f.Rows,r=>r.Event=="CLAIM");Assert.Single(f.Sends,r=>r.Kind==FrameKind.CloseNormal);
        Assert.False(f.ControlRead.Task.IsCompleted);await f.Finish(run);
    }
    [Theory][InlineData(300000)][InlineData(360000)]
    public async Task DeadlineWinsOverCompletionBurst(long completion)
    {
        var f=new Fixture{HoldClaim=new(TaskCreationOptions.RunContinuationsAsynchronously)};var run=f.Runner.RunAsync(default);
        f.Time.Advance(290000);await f.Claim.Task.WaitAsync(TimeSpan.FromSeconds(5));
        f.Time.Advance(completion);f.HoldClaim.SetResult(f.Result(AdapterStatus.Success,new ReceiptStamp(299999)));
        f.Time.Advance(360000);await run.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.DoesNotContain(f.Sends,x=>x.Kind==FrameKind.CloseNormal);
    }
    [Theory][InlineData(2)][InlineData(3)]
    public async Task ReverifyBeforePhysicalSend(int badCheck)
    {
        var f=new Fixture{InvalidCheck=badCheck};var run=f.Runner.RunAsync(default);f.Time.Advance(290000);
        Assert.NotEqual(AdapterStatus.Success,await run.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.DoesNotContain(f.Sends,x=>x.Kind==FrameKind.CloseNormal);
    }
    [Fact] public async Task ConcurrentEarlyParentLossAndTickClaimOnce()
    {
        var f=new Fixture();var run=f.Runner.RunAsync(default);
        f.Parent.SetResult(f.Result(AdapterStatus.Success,new AdapterValue<bool>(true)));
        f.Time.Advance(290000);await f.Closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Single(f.Sends,x=>x.Kind==FrameKind.CloseNormal);
        Assert.Equal(f.Rows.Single(x=>x.Event=="CLAIM").Evidence.RequestReason,f.Sends.Last().Reason);
        Assert.False(f.Phone.TryPrompt(0,290000,true));await f.Finish(run);
    }
    [Theory][InlineData(299999,false,true)][InlineData(300000,false,false)][InlineData(299999,true,false)]
    public async Task FullSendBoundary(long at,bool partial,bool timely)
    {
        var f=new Fixture{SendCompletion=at,Partial=partial};var run=f.Runner.RunAsync(default);
        f.Time.Advance(290000);await f.Closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if(timely)await f.SendRecorded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        f.Time.Advance(360000);await run.WaitAsync(TimeSpan.FromSeconds(5));
        // Capture the decision before advancing fake time in a separate continuation.
        Assert.Equal(timely,f.Runner.RequestTimely);Assert.False(f.Runner.Finalized);
    }
    [Fact] public async Task MissingSettlementCannotClaimResourceRetirement()
    {
        var f=new Fixture{OmitSettlement=true};var run=f.Runner.RunAsync(default);
        await f.Finish(run);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Runner.ResourcesSettled.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(0,f.Pipe.Disposals);
    }
}
