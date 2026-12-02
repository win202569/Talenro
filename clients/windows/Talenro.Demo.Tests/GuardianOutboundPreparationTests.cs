using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianOutboundPreparationTests
{
    [Fact] public void HandshakePreparesOnlyCurrentOutboundOnceAndAdvancesOnCompletion()
    {
        using var g=GuardianHandshakeTests.Guardian();
        Assert.Null(g.PrepareNextOutbound(1).Value);
        using var good=GuardianHandshakeTests.Guardian();
        good.Receive(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[0]),1);
        var prepared=good.PrepareNextOutbound(2);
        Assert.Equal(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[1]),prepared.Value);
        Assert.Equal(AdapterStatus.Pending,good.Sent(prepared.Value!,3).Status);
        good.Receive(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[2]),4);
        var bound=good.PrepareNextOutbound(5);
        Assert.Equal(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[3]),bound.Value);
        Assert.Equal(AdapterStatus.Pending,good.Sent(bound.Value!,6).Status);
        Assert.NotNull(good.Receive(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[4]),7).Value);
    }
    [Fact] public void DuplicatePreparationOrLatePreparationIsTerminal()
    {
        foreach(var late in new[]{false,true})
        {
            using var g=GuardianHandshakeTests.Guardian();
            g.Receive(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[0]),1);
            if(!late)Assert.NotNull(g.PrepareNextOutbound(2).Value);
            Assert.Null(g.PrepareNextOutbound(late?10001:3).Value);
            Assert.Equal(AdapterStatus.Rejected,g.Sent(GuardianHandshakeTests.Wire(GuardianHandshakeTests.Transcript[1]),4).Status);
        }
    }
    [Fact] public void ControlAcknowledgementBuilderCannotArmOrSkipAdoption()
    {
        using var g=GuardianHandshakeTests.Control(PeerRole.Guardian);
        GuardianHandshakeTests.Send(g,GuardianControlProtocolTests.Ready,1);
        g.Receive(GuardianHandshakeTests.CW(GuardianControlProtocolTests.Assigned),500);
        Assert.Null(g.PrepareAcknowledgement(501).Value);
    }
}
