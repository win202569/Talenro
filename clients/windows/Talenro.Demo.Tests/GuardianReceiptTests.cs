using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianReceiptTests
{
    private static GuardianPolicy Policy=>GuardianHandshakeTests.Full.Policy;
    private static readonly string Manifest=new('a',64);
    private sealed class Writer:IReceiptWriter
    {
        public ReceiptOwner Owner { get; set; }=new(Policy.RunId,PeerRole.Guardian,true,true,true,true);
        public int Appends; public TaskCompletionSource? Pending;
        public ValueTask AppendAndFlushAsync(ReceiptRow row,CancellationToken ct)
        { Appends++; return Pending is null?ValueTask.CompletedTask:new(Pending.Task); }
    }
    private static ReceiptRow Context=>new(Policy.RunId,Policy.Digest,PeerRole.Guardian,1,"CONTEXT",500,"COMPLETED",
        new(GuardianPeerIdentityTests.App,GuardianHandshakeTests.Evidence(GuardianPeerIdentityTests.App),Policy.T0Ticks,Policy.Frequency,
            null,null,null,Manifest,null,false));
    private static GuardianReceipts Sink(Writer w,GuardianTransportTests.Time t)=>new(Policy,GuardianPeerIdentityTests.App,w.Owner.Producer,Manifest,w,t,t);
    [Fact] public async Task RegisteredFlushCannotRetireBeforeWriterCompletes()
    {
        var writer=new Writer{Pending=new(TaskCreationOptions.RunContinuationsAsynchronously)};var time=new GuardianTransportTests.Time();
        var registry=new OperationRegistry(new object(),time);int released=0;var owned=registry.OwnLifetime(writer,()=>released++);
        var op=registry.Register<ReceiptStamp>(OperationKind.Evidence,registry.Use(owned),360000).Submit(async ctx=>await Sink(writer,time).AppendRegisteredAsync(Context,360000,ctx));
        try{time.Advance(360000);await op.Result.WaitAsync(TimeSpan.FromSeconds(5));Assert.False(op.Retired.IsCompleted);
            Assert.False(registry.RetireAsync().IsCompleted);Assert.Equal(0,released);}
        finally{writer.Pending.TrySetResult();await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.Equal(1,released);Assert.False((await op.Retired).WithinObservationCap);
    }
    [Fact] public async Task AppendAcknowledgesOnlyValidatedFlushedRows()
    {
        var w=new Writer(); var t=new GuardianTransportTests.Time(); var sink=Sink(w,t);
        Assert.Equal(500,(await sink.AppendAsync(Context,300000,default)).Value!.CompletedMs);
        var claim=Context with {Sequence=2,Event="CLAIM",Evidence=new(GuardianPeerIdentityTests.App,null,null,null,CloseReason.Deadline,null,null,null,null,false)};
        Assert.NotNull((await sink.AppendAsync(claim,300000,default)).Value); Assert.Equal(2,w.Appends);
        Assert.Null((await sink.AppendAsync(claim,300000,default)).Value); Assert.Equal(2,w.Appends);
    }
    [Theory][InlineData("event")][InlineData("owner")][InlineData("context")][InlineData("secret-field")][InlineData("reason")]
    public async Task InvalidReceiptNeverReachesWriter(string fault)
    {
        var w=new Writer(); var row=Context;
        if(fault=="event")row=row with {Event="private exception text"};
        if(fault=="owner")w.Owner=w.Owner with {NoReparse=false};
        if(fault=="context")row=row with {Evidence=row.Evidence with {ArtifactManifestDigest=null}};
        if(fault=="secret-field")row=row with {Outcome="secret"};
        if(fault=="reason")row=row with {Evidence=row.Evidence with {RequestReason=CloseReason.Deadline}};
        Assert.Null((await Sink(w,new()).AppendAsync(row,300000,default)).Value); Assert.Equal(0,w.Appends);
    }
    [Fact] public async Task BlockedFlushCannotAuthorizeSendOrLateContinuation()
    {
        var w=new Writer {Pending=new(TaskCreationOptions.RunContinuationsAsynchronously)}; var t=new GuardianTransportTests.Time();
        var sink=Sink(w,t); int sends=0;
        async Task Attempt() { if((await sink.AppendAsync(Context,300000,default)).Status==AdapterStatus.Success)sends++; }
        var pending=Attempt(); Assert.False(pending.IsCompleted); Assert.Equal(1,w.Appends);
        t.Advance(360000); await pending; Assert.Equal(0,sends);
        w.Pending.SetResult(); Assert.Null((await sink.AppendAsync(Context,300000,default)).Value);
        Assert.Equal(0,sends); Assert.Equal(1,w.Appends);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task WrongProducerCannotReportExitOrUiInvocation(bool invoked)
    {
        var w=new Writer(); var sink=Sink(w,new()); await sink.AppendAsync(Context,300000,default);
        var row=Context with {Sequence=2,Event=invoked?"INVOKED":"EXIT",Evidence=invoked?
            new(GuardianPeerIdentityTests.App,null,null,null,CloseReason.Deadline,null,null,null,1,false):
            new(GuardianPeerIdentityTests.App,GuardianHandshakeTests.Evidence(GuardianPeerIdentityTests.App),null,null,null,0,true,null,null,false)};
        Assert.Null((await sink.AppendAsync(row,300000,default)).Value); Assert.Equal(1,w.Appends);
    }
    [Theory][InlineData(false,"COMPLETED",true)][InlineData(true,"COMPLETED",false)]
    [InlineData(true,"UNKNOWN",true)][InlineData(false,"FAILED",true)]
    public async Task CoordinatorExitDistinguishesDeadEvidenceFromUnknown(bool alive,string outcome,bool accepted)
    {
        var w=new Writer(); w.Owner=w.Owner with {Producer=PeerRole.Coordinator}; var sink=Sink(w,new());
        await sink.AppendAsync(Context with {Producer=PeerRole.Coordinator},300000,default);
        var row=Context with {Producer=PeerRole.Coordinator,Sequence=2,Event="EXIT",Outcome=outcome,
            Evidence=new(GuardianPeerIdentityTests.App,GuardianHandshakeTests.Evidence(GuardianPeerIdentityTests.App) with {Alive=alive},
                null,null,null,outcome=="COMPLETED"?0:null,outcome=="COMPLETED"?true:null,null,null,false)};
        Assert.Equal(accepted,(await sink.AppendAsync(row,300000,default)).Status==AdapterStatus.Success);
    }
    [Fact] public async Task LateFlushSettlementIsVisibleButNeverAcknowledgesReceipt()
    {
        var w=new Writer{Pending=new(TaskCreationOptions.RunContinuationsAsynchronously)}; var time=new GuardianTransportTests.Time();
        var sink=Sink(w,time); var pending=sink.AppendAsync(Context,300000,default).AsTask(); time.Advance(360000);
        var result=await pending; Assert.Equal(AdapterStatus.Unknown,result.Status); Assert.Null(result.Value);
        Assert.NotNull(result.Settlement); Assert.False(result.Settlement.IsCompleted);
        w.Pending.SetResult(); var settled=await result.Settlement; Assert.True(settled.AllSettled);
        Assert.Equal(AdapterStatus.Unknown,result.Status); Assert.Null(result.Value); Assert.Equal(1,w.Appends);
    }
}
