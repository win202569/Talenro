using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianHandshakeTests
{
    internal static GuardianFrame Full=>GuardianProtocolTests.Frame();
    internal static IdentityEvidence Evidence(ProcessIdentity p)=>new(true,true,p.Pid,p.Pid,p.CreationFileTimeUtc,
        p.Pid,(p.CreationFileTimeUtc+504911232000000000L)/10*10,p.Path,p.CommandLine,true);
    internal static GuardianHandshake App()=>new(PeerRole.Application,Full.Policy,Full.Guardian,Full.App,
        Full.AppChallenge,Evidence(Full.Guardian),GuardianProtocolTests.Key);
    internal static GuardianHandshake Guardian()=>new(PeerRole.Guardian,Full.Policy,Full.Guardian,Full.App,
        Full.GuardianChallenge,Evidence(Full.App),GuardianProtocolTests.Key);
    internal static GuardianFrame[] Transcript => [
        Full with {Direction=FrameDirection.AppToGuardian,Kind=FrameKind.Hello,Sequence=1,GuardianChallenge=new string('0',64),Reason=CloseReason.None},
        Full with {Kind=FrameKind.Challenge,Sequence=1,Reason=CloseReason.None},
        Full with {Direction=FrameDirection.AppToGuardian,Kind=FrameKind.Proof,Sequence=2,Reason=CloseReason.None},
        Full with {Kind=FrameKind.Bound,Sequence=2,Reason=CloseReason.None},
        Full with {Direction=FrameDirection.AppToGuardian,Kind=FrameKind.Bound,Sequence=3,Reason=CloseReason.None}];
    internal static byte[] Wire(GuardianFrame f)=>GuardianProtocol.Encode(f,GuardianProtocolTests.Key);
    internal static BoundSession BindGuardian()
    {
        using var g=Guardian(); AdapterResult<BoundSession>? result=null;
        foreach(var f in Transcript) result=f.Direction==FrameDirection.AppToGuardian ? g.Receive(Wire(f),1000) : g.Sent(Wire(f),1000);
        Assert.Equal(AdapterStatus.Success,result!.Status); return result.Value!;
    }
    [Fact] public void FullDuplexHandshakePinsBothChallengesAndDirectionalCounters()
    {
        using var a=App(); using var g=Guardian();
        for(var i=0;i<Transcript.Length;i++)
        {
            var f=Transcript[i]; var bytes=Wire(f);
            var ar=f.Direction==FrameDirection.AppToGuardian?a.Sent(bytes,10000):a.Receive(bytes,10000);
            var gr=f.Direction==FrameDirection.AppToGuardian?g.Receive(bytes,10000):g.Sent(bytes,10000);
            Assert.Equal(i==4?AdapterStatus.Success:AdapterStatus.Pending,ar.Status);
            Assert.Equal(i==4?AdapterStatus.Success:AdapterStatus.Pending,gr.Status);
            if(i<4) { Assert.Null(ar.Value); Assert.Null(gr.Value); }
            else
            {
                Assert.Equal(4UL,ar.Value!.NextSend); Assert.Equal(3UL,ar.Value.NextReceive);
                Assert.Equal(3UL,gr.Value!.NextSend); Assert.Equal(4UL,gr.Value.NextReceive);
                Assert.Equal(Full.GuardianChallenge,ar.Value.GuardianChallenge);
                Assert.Equal(Full.AppChallenge,gr.Value.AppChallenge);
            }
        }
        Assert.Equal(AdapterStatus.Rejected,g.Receive(Wire(Transcript[4]),10000).Status);
    }
    [Fact] public void SequenceResetWrongKindOrLocalDirectionFailsPermanently()
    {
        using var g=Guardian(); g.Receive(Wire(Transcript[0]),1); g.Sent(Wire(Transcript[1]),2);
        Assert.Equal(AdapterStatus.Rejected,g.Receive(Wire(Transcript[2] with {Sequence=1}),3).Status);
        Assert.Equal(AdapterStatus.Rejected,g.Receive(Wire(Transcript[2]),3).Status);
        using var wrong=Guardian(); Assert.Equal(AdapterStatus.Rejected,wrong.Sent(Wire(Transcript[0]),1).Status);
        using var skip=Guardian(); Assert.Equal(AdapterStatus.Rejected,skip.Receive(Wire(Transcript[2]),1).Status);
    }
    [Fact] public void BindingChallengeMacAndDeadlineDriftReject()
    {
        GuardianFrame[] changes=[Transcript[0] with {Policy=Full.Policy with {T0Ticks=1001}},
            Transcript[0] with {App=Full.App with {CommandLine=Full.App.CommandLine.TrimEnd()}}];
        foreach(var f in changes) { using var g=Guardian(); Assert.Equal(AdapterStatus.Rejected,g.Receive(Wire(f),1).Status); }
        using var a=App(); a.Sent(Wire(Transcript[0]),1);
        Assert.Equal(AdapterStatus.Rejected,a.Receive(Wire(Transcript[1] with {AppChallenge=new string('6',64)}),2).Status);
        using var late=Guardian(); Assert.Equal(AdapterStatus.TimedOut,late.Receive(Wire(Transcript[0]),10001).Status);
        using var back=Guardian(); back.Receive(Wire(Transcript[0]),500);
        Assert.Equal(AdapterStatus.Rejected,back.Sent(Wire(Transcript[1]),499).Status);
        using var mac=Guardian(); var bytes=Wire(Transcript[0]); bytes[^1]^=1;
        Assert.Equal(AdapterStatus.Rejected,mac.Receive(bytes,1).Status);
    }
    internal static GuardianControlSession Control(PeerRole role)=>new(role,GuardianControlProtocolTests.Ready.Policy,
        GuardianControlProtocolTests.Coordinator,Full.Guardian,
        Evidence(role==PeerRole.Guardian?GuardianControlProtocolTests.Coordinator:Full.Guardian),GuardianControlProtocolTests.Key);
    internal static byte[] CW(ControlEnvelopeV2 f)=>ControlProtocol.Encode(f,GuardianControlProtocolTests.Key);
    internal static ControlEnvelopeV2 Ack(ulong sequence)=>GuardianControlProtocolTests.Assigned with {
        Direction=FrameDirection.GuardianToCoordinator,Kind=FrameKind.Ack,Sequence=sequence,RecipientAppHandle=0};
    [Fact] public void AssignHandleOnceAndLostBoundAckRemainArmedWithoutPrompts()
    {
        using var c=Control(PeerRole.Coordinator); using var g=Control(PeerRole.Guardian);
        Assert.False(c.ClaimLaunch());
        g.Sent(CW(GuardianControlProtocolTests.Ready),1); c.Receive(CW(GuardianControlProtocolTests.Ready),1);
        Assert.True(c.LaunchAllowed); Assert.True(c.ClaimLaunch()); Assert.False(c.ClaimLaunch());
        c.Sent(CW(GuardianControlProtocolTests.Assigned),500);
        var assigned=g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Equal(ControlIntent.AdoptHandle,assigned.Value!.Intent); Assert.Equal(0x100UL,assigned.Value.Handle);
        Assert.True(g.RecordAdoption(Evidence(Full.App))); Assert.False(g.RecordAdoption(Evidence(Full.App)));
        g.Sent(CW(Ack(2)),501); c.Receive(CW(Ack(2)),501);
        Assert.True(g.RecordAppBound(BindGuardian())); Assert.True(g.AppArmed);
        g.TransportFailed(); c.TransportFailed();
        Assert.True(g.AppArmed); Assert.False(c.PromptsAllowed); Assert.False(c.ClaimLaunch());
        Assert.Equal(AdapterStatus.Rejected,g.Receive(CW(GuardianControlProtocolTests.Assigned),502).Status);
    }
    [Fact] public void PromptAuthorityRequiresFinalBoundAck()
    {
        using var c=Control(PeerRole.Coordinator);
        c.Receive(CW(GuardianControlProtocolTests.Ready),1); c.ClaimLaunch();
        c.Sent(CW(GuardianControlProtocolTests.Assigned),500); c.Receive(CW(Ack(2)),501);
        Assert.False(c.PromptsAllowed); Assert.Equal(AdapterStatus.Success,c.Receive(CW(Ack(3)),10000).Status);
        Assert.True(c.PromptsAllowed);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void AbortTerminatesBeforeOrAfterAssignmentWithoutSequenceReset(bool after)
    {
        using var g=Control(PeerRole.Guardian); g.Sent(CW(GuardianControlProtocolTests.Ready),1);
        if(after) g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        var abort=(after?GuardianControlProtocolTests.Assigned:GuardianControlProtocolTests.Ready) with {
            Direction=FrameDirection.CoordinatorToGuardian,Kind=FrameKind.Abort,Sequence=after?2UL:1UL,RecipientAppHandle=0};
        Assert.Equal(ControlIntent.Abort,g.Receive(CW(abort),501).Value!.Intent);
        Assert.Equal(AdapterStatus.Rejected,g.Receive(CW(GuardianControlProtocolTests.Assigned),502).Status);
    }
    [Fact] public void ControlRejectsWrongCoordinatorReplayAndAdoptionWithoutEvidence()
    {
        using var wrong=Control(PeerRole.Guardian); wrong.Sent(CW(GuardianControlProtocolTests.Ready),1);
        Assert.Equal(AdapterStatus.Rejected,wrong.Receive(CW(GuardianControlProtocolTests.Assigned with {
            Coordinator=GuardianControlProtocolTests.Coordinator with {CreationFileTimeUtc=1}}),500).Status);
        using var duplicate=Control(PeerRole.Guardian); duplicate.Sent(CW(GuardianControlProtocolTests.Ready),1);
        duplicate.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Equal(AdapterStatus.Rejected,duplicate.Receive(CW(GuardianControlProtocolTests.Assigned),501).Status);
        using var noEvidence=Control(PeerRole.Guardian); noEvidence.Sent(CW(GuardianControlProtocolTests.Ready),1);
        noEvidence.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Equal(AdapterStatus.Rejected,noEvidence.Sent(CW(Ack(2)),501).Status);
    }
    [Fact] public void InvalidPeerEvidenceCannotCreateHandshakeAndDisposedCannotResume()
    {
        Assert.Throws<GuardianProtocolException>(()=>new GuardianHandshake(PeerRole.Guardian,Full.Policy,Full.Guardian,
            Full.App,Full.GuardianChallenge,Evidence(Full.App) with {NativeSucceeded=false},GuardianProtocolTests.Key));
        var a=App(); a.Dispose(); Assert.Equal(AdapterStatus.Rejected,a.Sent(Wire(Transcript[0]),1).Status);
        var c=Control(PeerRole.Coordinator); c.Dispose(); Assert.False(c.ClaimLaunch());
    }
}
