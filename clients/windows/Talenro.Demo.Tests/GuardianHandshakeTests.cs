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
    internal static AdapterResult<ControlProgress> Send(GuardianControlSession session,ControlEnvelopeV2 frame,long now)
    {
        var prepared=session.PrepareSend(frame,now);
        Assert.Equal(AdapterStatus.Success,prepared.Status);
        return session.Sent(prepared.Value!,now);
    }
    internal static ControlEnvelopeV2 Ack(ulong sequence)=>GuardianControlProtocolTests.Assigned with {
        Direction=FrameDirection.GuardianToCoordinator,Kind=FrameKind.Ack,Sequence=sequence,RecipientAppHandle=0};
    [Fact] public void AssignHandleOnceAndLostBoundAckRemainArmedWithoutPrompts()
    {
        using var c=Control(PeerRole.Coordinator); using var g=Control(PeerRole.Guardian);
        Assert.False(c.ClaimLaunch());
        Send(g,GuardianControlProtocolTests.Ready,1); c.Receive(CW(GuardianControlProtocolTests.Ready),1);
        Assert.True(c.LaunchAllowed); Assert.True(c.ClaimLaunch()); Assert.False(c.ClaimLaunch());
        Send(c,GuardianControlProtocolTests.Assigned,500);
        var assigned=g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Equal(ControlIntent.AdoptHandle,assigned.Value!.Intent); Assert.Equal(0x100UL,assigned.Value.Handle);
        Assert.True(g.RecordAdoption(Evidence(Full.App))); Assert.False(g.RecordAdoption(Evidence(Full.App)));
        Send(g,Ack(2),501); c.Receive(CW(Ack(2)),501);
        Assert.True(g.RecordAppBound(BindGuardian(),1000)); Assert.True(g.AppArmed);
        g.TransportFailed(); c.TransportFailed();
        Assert.True(g.AppArmed); Assert.False(c.PromptsAllowed); Assert.False(c.ClaimLaunch());
        Assert.Equal(AdapterStatus.Rejected,g.Receive(CW(GuardianControlProtocolTests.Assigned),502).Status);
    }
    [Fact] public void PromptAuthorityRequiresFinalBoundAck()
    {
        using var c=Control(PeerRole.Coordinator);
        c.Receive(CW(GuardianControlProtocolTests.Ready),1); c.ClaimLaunch();
        Send(c,GuardianControlProtocolTests.Assigned,500); c.Receive(CW(Ack(2)),501);
        Assert.False(c.PromptsAllowed); Assert.Equal(AdapterStatus.Success,c.Receive(CW(Ack(3)),10000).Status);
        Assert.True(c.PromptsAllowed);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void AbortTerminatesBeforeOrAfterAssignmentWithoutSequenceReset(bool after)
    {
        using var g=Control(PeerRole.Guardian); Send(g,GuardianControlProtocolTests.Ready,1);
        if(after) g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        var abort=(after?GuardianControlProtocolTests.Assigned:GuardianControlProtocolTests.Ready) with {
            Direction=FrameDirection.CoordinatorToGuardian,Kind=FrameKind.Abort,Sequence=after?2UL:1UL,RecipientAppHandle=0};
        Assert.Equal(ControlIntent.Abort,g.Receive(CW(abort),501).Value!.Intent);
        Assert.Equal(AdapterStatus.Rejected,g.Receive(CW(GuardianControlProtocolTests.Assigned),502).Status);
    }
    [Fact] public void ControlRejectsWrongCoordinatorReplayAndAdoptionWithoutEvidence()
    {
        using var wrong=Control(PeerRole.Guardian); Send(wrong,GuardianControlProtocolTests.Ready,1);
        Assert.Equal(AdapterStatus.Rejected,wrong.Receive(CW(GuardianControlProtocolTests.Assigned with {
            Coordinator=GuardianControlProtocolTests.Coordinator with {CreationFileTimeUtc=1}}),500).Status);
        using var duplicate=Control(PeerRole.Guardian); Send(duplicate,GuardianControlProtocolTests.Ready,1);
        duplicate.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Equal(AdapterStatus.Rejected,duplicate.Receive(CW(GuardianControlProtocolTests.Assigned),501).Status);
        using var noEvidence=Control(PeerRole.Guardian); Send(noEvidence,GuardianControlProtocolTests.Ready,1);
        noEvidence.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Equal(AdapterStatus.Rejected,noEvidence.PrepareSend(Ack(2),501).Status);
    }
    [Fact] public void InvalidPeerEvidenceCannotCreateHandshakeAndDisposedCannotResume()
    {
        Assert.Throws<GuardianProtocolException>(()=>new GuardianHandshake(PeerRole.Guardian,Full.Policy,Full.Guardian,
            Full.App,Full.GuardianChallenge,Evidence(Full.App) with {NativeSucceeded=false},GuardianProtocolTests.Key));
        var a=App(); a.Dispose(); Assert.Equal(AdapterStatus.Rejected,a.Sent(Wire(Transcript[0]),1).Status);
        var c=Control(PeerRole.Coordinator); c.Dispose(); Assert.False(c.ClaimLaunch());
    }
    [Fact] public void ApplicationHandshakeCannotUsePrelaunchClockSentinel()
    {
        Assert.Throws<GuardianProtocolException>(()=>new GuardianHandshake(PeerRole.Guardian,Full.Policy with {T0Ticks=0},
            Full.Guardian,Full.App,Full.GuardianChallenge,Evidence(Full.App),GuardianProtocolTests.Key));
    }
    [Theory][InlineData(10000,true)][InlineData(10001,false)][InlineData(360000,false)]
    [InlineData(500,false)][InlineData(999,false)]
    public void BoundHandoffRechecksCurrentTimeAndCompletionTime(long now,bool expected)
    {
        using var g=Control(PeerRole.Guardian); Send(g,GuardianControlProtocolTests.Ready,1);
        g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.True(g.RecordAdoption(Evidence(Full.App))); Send(g,Ack(2),501);
        Assert.Equal(expected,g.RecordAppBound(BindGuardian(),now));
        Assert.Equal(expected,g.AppArmed);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void ControlAckPreparationWithholdsBytesUntilEvidenceExists(bool finalAck)
    {
        using var g=Control(PeerRole.Guardian);
        Send(g,GuardianControlProtocolTests.Ready,1);
        g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        if(finalAck) { Assert.True(g.RecordAdoption(Evidence(Full.App))); Send(g,Ack(2),501); }
        var prepared=g.PrepareSend(Ack(finalAck?3UL:2UL),1000);
        Assert.Equal(AdapterStatus.Rejected,prepared.Status); Assert.Null(prepared.Value);
        Assert.False(g.AppArmed);
    }
    [Fact] public void ControlCompletionRequiresOneExactPreparedSend()
    {
        using var unprepared=Control(PeerRole.Guardian);
        Assert.Equal(AdapterStatus.Rejected,unprepared.Sent(CW(GuardianControlProtocolTests.Ready),1).Status);
        using var duplicate=Control(PeerRole.Guardian);
        Assert.Equal(AdapterStatus.Success,duplicate.PrepareSend(GuardianControlProtocolTests.Ready,1).Status);
        Assert.Equal(AdapterStatus.Rejected,duplicate.PrepareSend(GuardianControlProtocolTests.Ready,1).Status);
        using var changed=Control(PeerRole.Guardian);
        var bytes=changed.PrepareSend(GuardianControlProtocolTests.Ready,1).Value!; bytes[^1]^=1;
        Assert.Equal(AdapterStatus.Rejected,changed.Sent(bytes,1).Status);
        using var backwards=Control(PeerRole.Guardian);
        var ready=backwards.PrepareSend(GuardianControlProtocolTests.Ready,2).Value!;
        Assert.Equal(AdapterStatus.Rejected,backwards.Sent(ready,1).Status);
    }
    [Fact] public void PreparedAckIsReleasedOnlyAfterAdoptionAndBinding()
    {
        using var g=Control(PeerRole.Guardian); using var c=Control(PeerRole.Coordinator);
        Send(g,GuardianControlProtocolTests.Ready,1); c.Receive(CW(GuardianControlProtocolTests.Ready),1);
        Assert.True(c.ClaimLaunch()); Send(c,GuardianControlProtocolTests.Assigned,500);
        g.Receive(CW(GuardianControlProtocolTests.Assigned),500);
        Assert.True(g.RecordAdoption(Evidence(Full.App)));
        var adopted=g.PrepareSend(Ack(2),501).Value!;
        Assert.Equal(AdapterStatus.Success,c.Receive(adopted,501).Status); Assert.False(c.PromptsAllowed);
        Assert.Equal(AdapterStatus.Success,g.Sent(adopted,501).Status);
        Assert.True(g.RecordAppBound(BindGuardian(),1000));
        var bound=g.PrepareSend(Ack(3),1000).Value!;
        Assert.Equal(AdapterStatus.Success,c.Receive(bound,1000).Status); Assert.True(c.PromptsAllowed);
        Assert.Equal(AdapterStatus.Success,g.Sent(bound,1000).Status);
        Assert.True(g.AppArmed);
    }
    [Fact] public void ControlPreparationRejectsLateOrWrongIdentityBeforeReturningBytes()
    {
        using var late=Control(PeerRole.Guardian);
        var timedOut=late.PrepareSend(GuardianControlProtocolTests.Ready,10001);
        Assert.Equal(AdapterStatus.TimedOut,timedOut.Status); Assert.Null(timedOut.Value);
        using var wrong=Control(PeerRole.Guardian);
        var rejected=wrong.PrepareSend(GuardianControlProtocolTests.Ready with {
            Coordinator=GuardianControlProtocolTests.Coordinator with {CommandLine="different"}},1);
        Assert.Equal(AdapterStatus.Rejected,rejected.Status); Assert.Null(rejected.Value);
    }
}
