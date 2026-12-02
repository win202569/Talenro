using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianPeerIdentityTests
{
    internal static readonly PeerPolicy Policy=new("S-1-5-21-test",1);
    internal static ProcessIdentity App=>GuardianHandshakeTests.Full.App;
    internal static ProcessIdentity Guardian=>GuardianHandshakeTests.Full.Guardian;
    internal static ProcessFacts Facts(ProcessIdentity p,uint access=HandleTransfer.QuerySynchronize)=>new(
        GuardianHandshakeTests.Evidence(p),Policy.UserSid,1,false,true,true,access,true,false);
    internal sealed class Resource(ProcessFacts facts):IProcessResource
    {
        public ProcessFacts Facts=facts;
        public int Disposals,Transfers;
        public TransferOptions? Options;
        public bool TransferFails;
        public ProcessFacts Inspect()=>Facts;
        public AdapterResult<AdapterValue<ulong>> DuplicateTo(IProcessResource recipient,TransferOptions options)
        { Transfers++; Options=options; return TransferFails?new(AdapterStatus.Failed,null,"Failed"):new(AdapterStatus.Success,new(42),""); }
        public void Dispose()=>Disposals++;
    }
    [Fact] public void ExactIdentityAcceptsAndTrimmedCommandRejects()
    {
        using var lease=new ProcessLease(new Resource(Facts(App)),App);
        var verifier=new PeerIdentity(Policy);
        Assert.Equal(AdapterStatus.Success,verifier.Verify(lease,App.Pid,App,PeerRole.Application).Status);
        Assert.Equal(AdapterStatus.Rejected,verifier.Verify(lease,App.Pid,App with {CommandLine=App.CommandLine.TrimEnd()},PeerRole.Application).Status);
    }
    [Theory][InlineData("connected")][InlineData("creation")][InlineData("cim")][InlineData("elevated")]
    [InlineData("user")][InlineData("session")][InlineData("token")][InlineData("pins")][InlineData("dead")]
    public void WrongPeerEvidenceRejects(string change)
    {
        var f=Facts(App);
        f=change switch {
            "creation"=>f with {Identity=f.Identity with {RetainedCreation=f.Identity.RetainedCreation+1}},
            "cim"=>f with {Identity=f.Identity with {CimCreationUtcTicks=f.Identity.CimCreationUtcTicks+10}},
            "elevated"=>f with {Elevated=true}, "user"=>f with {UserSid="other"},
            "session"=>f with {SessionId=2}, "token"=>f with {TokenSucceeded=false},
            "pins"=>f with {PolicyPinsVerified=false}, "dead"=>f with {Identity=f.Identity with {Alive=false}}, _=>f};
        using var lease=new ProcessLease(new Resource(f),App);
        Assert.Null(new PeerIdentity(Policy).Verify(lease,change=="connected"?999:App.Pid,App,PeerRole.Application).Value);
    }
    [Fact] public void TransferUsesNarrowRightsAndNeverClosesRemoteValue()
    {
        var a=new Resource(Facts(App)); var g=new Resource(Facts(Guardian,HandleTransfer.GuardianRecipient));
        using var al=new ProcessLease(a,App); using var gl=new ProcessLease(g,Guardian);
        var result=new HandleTransfer(Policy).DuplicateOriginal(al,gl);
        Assert.Equal(42UL,result.Value!.Value); Assert.Equal(1,a.Transfers);
        Assert.Equal(new TransferOptions(0x00101000,false,false,false),a.Options);
        Assert.Equal(0,a.Disposals); Assert.Equal(0,g.Disposals);
    }
    [Fact] public void TransferFailureKeepsOriginalAndRecipientReuseBlocksTransfer()
    {
        var a=new Resource(Facts(App)){TransferFails=true}; var g=new Resource(Facts(Guardian,HandleTransfer.GuardianRecipient));
        using var al=new ProcessLease(a,App); using var gl=new ProcessLease(g,Guardian);
        Assert.Equal(AdapterStatus.Failed,new HandleTransfer(Policy).DuplicateOriginal(al,gl).Status);
        Assert.Equal(0,a.Disposals);
        g.Facts=g.Facts with {Identity=g.Facts.Identity with {RetainedCreation=Guardian.CreationFileTimeUtc+1}};
        Assert.Null(new HandleTransfer(Policy).DuplicateOriginal(al,gl).Value); Assert.Equal(1,a.Transfers);
    }
    internal sealed class Adoption(ProcessLease lease):IAdoptionGateway
    {
        public int Calls; public bool Reused;
        public AdapterResult<ProcessLease> AdoptOriginal(ulong value,object assignment,ProcessIdentity expected)
        { Calls++; return Reused?new(AdapterStatus.Rejected,null,"Reused"):new(AdapterStatus.Success,lease,""); }
    }
    private sealed class Probe:IPeerProbe
    {
        public TaskCompletionSource<ProcessFacts>? Pending;
        public ValueTask<ProcessFacts> QueryAsync(IPipeResource connected,IProcessResource retained,CancellationToken ct)
            => Pending is null?ValueTask.FromResult(Facts(App)):new(Pending.Task);
    }
    [Fact] public async Task PeerVerificationIsBoundedAndRetainsOriginalUntilQuerySettles()
    {
        var time=new GuardianTransportTests.Time(); var probe=new Probe();
        var resource=new Resource(Facts(App)); var process=new ProcessLease(resource,App);
        var pipe=new PipeLease(new GuardianTransportTests.Pipe());
        var verifier=new PeerIdentity(Policy,probe,time,time);
        Assert.Equal(AdapterStatus.Success,(await verifier.VerifyAsync(pipe,process,App,PeerRole.Application,10000,default)).Status);
        probe.Pending=new(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending=new PeerIdentity(Policy,probe,time,time).VerifyAsync(pipe,process,App,PeerRole.Application,10000,default).AsTask();
        time.Advance(360000); Assert.Null((await pending).Value); process.Dispose(); pipe.Dispose();
        Assert.Equal(0,resource.Disposals); probe.Pending.SetResult(Facts(App));
        await process.Settled; await pipe.Settled; Assert.Equal(1,resource.Disposals);
    }
    [Fact] public void AdoptOnceOwnsOneLeaseAndLateReuseNeverClosesForeignHandle()
    {
        var r=new Resource(Facts(App)); var lease=new ProcessLease(r,App); var gateway=new Adoption(lease);
        var adoption=new HandleAdoption(gateway,Policy,new object(),App);
        var result=adoption.AdoptOnce(42); Assert.Same(lease,result.Value);
        Assert.Null(adoption.AdoptOnce(42).Value); Assert.Equal(1,gateway.Calls);
        result.Value!.Dispose(); result.Value.Dispose(); Assert.Equal(1,r.Disposals);
        var foreign=new Resource(Facts(App)); var other=new Adoption(new ProcessLease(foreign,App)){Reused=true};
        Assert.Null(new HandleAdoption(other,Policy,new object(),App).AdoptOnce(42).Value);
        Assert.Equal(1,other.Calls); Assert.Equal(0,foreign.Disposals);
    }
}
