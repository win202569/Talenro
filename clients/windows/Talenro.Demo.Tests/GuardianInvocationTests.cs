using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianInvocationTests
{
    internal sealed class Counter:ICounterSource {public long Ticks=1000;public long Frequency=10000000;public (long,long) Read()=>(Ticks,Frequency);}
    internal sealed class Probe(ProcessFacts facts):IPeerProbe {public ValueTask<ProcessFacts> QueryAsync(IPipeResource p,IProcessResource r,CancellationToken c)=>ValueTask.FromResult(facts);}
    internal sealed class Fixture:IDisposable
    {
        public readonly ReviewedManifest Manifest=GuardianManifestTests.Manifest();
        public readonly Counter Counter=new();
        public readonly ProcessIdentity Coordinator=new(12,133000000000000020,@"C:\c.exe","\"C:\\c.exe\" ");
        public readonly byte[] ControlKey=Enumerable.Repeat((byte)0x55,32).ToArray(),AppKey=Enumerable.Repeat((byte)0x66,32).ToArray();
        public InvocationScope Scope;public ProcessLease Guardian,App;public PipeLease Pipe;
        public VerifiedPeer Peer;public GuardianControlSession Control;public ControlEnvelopeV2 Ready;
        public Fixture()
        {
            var g=new ProcessIdentity(123,133000000000000000,Manifest.HelperPath,Manifest.HelperCommand);
            var a=new ProcessIdentity(456,133000000000000010,Manifest.AppPath,Manifest.AppCommand);
            ProcessFacts Facts(ProcessIdentity i)=>new(GuardianHandshakeTests.Evidence(i),Manifest.UserSid,1,false,true,true,HandleTransfer.QuerySynchronize,true,false);
            Guardian=new(new GuardianPeerIdentityTests.Resource(Facts(g)),g);App=new(new GuardianPeerIdentityTests.Resource(Facts(a)),a);Pipe=new(new GuardianTransportTests.Pipe());
            var time=new GuardianTransportTests.Time();
            Peer=new PeerIdentity(new(Manifest.UserSid,1),new Probe(Facts(g)),time,time).VerifyAsync(Pipe,Guardian,g,PeerRole.Guardian,10000,default).AsTask().GetAwaiter().GetResult().Value!;
            Scope=InvocationScope.Create(Manifest,Guid.Parse("11111111-1111-1111-1111-111111111111"),Coordinator).Value!;
            Assert.True(Scope.TryEnter());Assert.True(Scope.VerifyPreflight(GuardianManifestTests.Observation(Manifest)));
            Control=Scope.PrepareGuardian(Guardian,Pipe,Peer,10000000,ControlKey,AppKey).Value!;
            Ready=new(FrameDirection.GuardianToCoordinator,FrameKind.Ready,new(Scope.RunId,Manifest.Digest,0,10000000),1,Coordinator,g,ProcessIdentity.Unassigned,0,300000,CloseReason.None);
        }
        public ReadyBinding BindReady()=>Scope.RegisterReady(Guardian,Pipe,Control,Peer,ControlProtocol.Encode(Ready,ControlKey),10000).Value!;
        public (ReadyBinding Ready,LaunchOrigin Origin,LaunchResult Launch) Launch()
        {
            var ready=BindReady();Assert.NotNull(ready);Assert.True(Scope.TryConsumeLaunch());
            var origin=Scope.CaptureOrigin(ready,Counter).Value!;
            var launch=new LaunchResult(App,GuardianHandshakeTests.Evidence(App.Identity),500);
            Assert.True(Scope.RecordLaunchResult(origin,launch));return(ready,origin,launch);
        }
        public AssignedBinding Assign(){var x=Launch();return Scope.BindLaunch(x.Ready,x.Origin,x.Launch).Value!;}
        public void Dispose(){Scope.Dispose();Pipe.Dispose();App.Dispose();Guardian.Dispose();}
    }
    [Fact] public void DelayedLaunchPreservesOriginAndBoundKeyOwnership()
    {
        using var f=new Fixture();var b=f.Assign();Assert.NotNull(b);Assert.Equal(500,b.AcquiredMs);Assert.Equal(1000,b.Policy.T0Ticks);
        Assert.Same(f.App,b.Original);Assert.True(f.Control.MatchesBinding(b.Session));
        using var h=f.Scope.CreateHandshake(b,""+new string('a',64),GuardianHandshakeTests.Evidence(f.App.Identity)).Value!;
        Assert.True(h.MatchesBinding(b.Session));
        using var other=new Fixture();var otherBinding=other.Assign();Assert.False(h.MatchesBinding(otherBinding.Session));
    }
    [Fact] public void ForeignGenuineControlWithIdenticalMetadataRejects()
    {
        using var f=new Fixture();using var other=new Fixture();
        Assert.Null(f.Scope.RegisterReady(f.Guardian,f.Pipe,other.Control,f.Peer,ControlProtocol.Encode(f.Ready,f.ControlKey),1).Value);
        Assert.False(f.Scope.TryConsumeLaunch());
    }
    [Theory][InlineData("lease")][InlineData("pipe")][InlineData("peer")]
    public void ForeignRetainedInstancesReject(string change)
    {
        using var f=new Fixture();using var other=new Fixture();
        Assert.Null(f.Scope.RegisterReady(change=="lease"?other.Guardian:f.Guardian,change=="pipe"?other.Pipe:f.Pipe,
            f.Control,change=="peer"?other.Peer:f.Peer,ControlProtocol.Encode(f.Ready,f.ControlKey),1).Value);
    }
    [Theory][InlineData("origin")][InlineData("frequency")][InlineData("result")][InlineData("original")][InlineData("ready")]
    public void ChangedCapturedOriginOrLaunchCannotBind(string change)
    {
        using var f=new Fixture();using var other=new Fixture();var x=f.Launch();var y=other.Launch();
        var origin=change=="origin"?new LaunchOrigin(1001,10000000):change=="frequency"?new LaunchOrigin(1000,1):x.Origin;
        var launch=change=="result"?new LaunchResult(f.App,x.Launch.Identity,500):change=="original"?y.Launch:x.Launch;
        Assert.Null(f.Scope.BindLaunch(change=="ready"?y.Ready:x.Ready,origin,launch).Value);
    }
    [Fact] public void TryEnterTwiceAndLaunchLatchConsumedBeforeThrow()
    {
        using var f=new Fixture();Assert.False(f.Scope.TryEnter());Assert.False(f.Scope.TryConsumeLaunch());
        using var g=new Fixture();g.BindReady();int calls=0;
        Action submit=()=>{if(g.Scope.TryConsumeLaunch()){calls++;throw new InvalidOperationException("synthetic launch fault");}};
        Assert.Throws<InvalidOperationException>(submit);submit();Assert.Equal(1,calls);
    }
    [Fact] public void PreflightFailureAndLateReadyCannotLaunch()
    {
        using var f=new Fixture();Assert.Null(f.Scope.RegisterReady(f.Guardian,f.Pipe,f.Control,f.Peer,ControlProtocol.Encode(f.Ready,f.ControlKey),10001).Value);
        Assert.False(f.Scope.TryConsumeLaunch());
        using var scope=InvocationScope.Create(f.Manifest,Guid.NewGuid(),f.Coordinator).Value!;Assert.True(scope.TryEnter());
        Assert.False(scope.VerifyPreflight(GuardianManifestTests.Observation(f.Manifest) with {Elevated=true}));
        Assert.Null(scope.PrepareGuardian(f.Guardian,f.Pipe,f.Peer,10000000,f.ControlKey,f.AppKey).Value);
    }
    [Fact] public void NewHandshakeWithSameBytesButDifferentKeyOwnerDoesNotMatch()
    {
        using var f=new Fixture();var b=f.Assign();
        using var unowned=new GuardianHandshake(PeerRole.Guardian,b.Policy,f.Guardian.Identity,f.App.Identity,new string('a',64),GuardianHandshakeTests.Evidence(f.App.Identity),f.AppKey);
        Assert.False(unowned.MatchesBinding(b.Session));f.Scope.Dispose();Assert.False(f.Control.MatchesBinding(b.Session));
    }
    [Fact] public void ClosedConnectionCannotBecomeReady()
    {
        using var f=new Fixture();f.Pipe.Dispose();
        Assert.Null(f.Scope.RegisterReady(f.Guardian,f.Pipe,f.Control,f.Peer,ControlProtocol.Encode(f.Ready,f.ControlKey),1).Value);
    }
    [Fact] public void HandshakeFactoryCannotIssueSecondSession()
    {
        using var f=new Fixture();var b=f.Assign();
        Assert.NotNull(f.Scope.CreateHandshake(b,new string('a',64),GuardianHandshakeTests.Evidence(f.App.Identity)).Value);
        Assert.Null(f.Scope.CreateHandshake(b,new string('b',64),GuardianHandshakeTests.Evidence(f.App.Identity)).Value);
    }
}
