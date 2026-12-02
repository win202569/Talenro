using System.Buffers.Binary;
using System.Security.Cryptography;
using Talenro.Observation.CloseGuardian;
using Xunit;

namespace Talenro.Demo.Tests;
public class GuardianControlProtocolTests
{
    internal static byte[] Key => Enumerable.Repeat((byte)0x55,32).ToArray();
    internal static ProcessIdentity Coordinator => new(12,133000000000000020,@"C:\c.exe",@"""C:\c.exe"" ");
    internal static ControlEnvelopeV2 Assigned => new(FrameDirection.CoordinatorToGuardian,FrameKind.AssignTarget,
        GuardianProtocolTests.Frame().Policy,1,Coordinator,GuardianProtocolTests.Frame().Guardian,
        GuardianProtocolTests.Frame().App,0x100,300000,CloseReason.None);
    internal static ControlEnvelopeV2 Ready => Assigned with {Direction=FrameDirection.GuardianToCoordinator,
        Kind=FrameKind.Ready,Policy=Assigned.Policy with {T0Ticks=0},App=ProcessIdentity.Unassigned,RecipientAppHandle=0};

    [Fact] public void IndependentReadyVectorIsStable()
    {
        // Independent PowerShell BitConverter + UTF8 + HMAC construction; not Encode output.
        const string hex="120100002000000054616C656E726F2E436C6F7365477561726469616E2E436F6E74726F6C2E7632020408313131313131313131313131313131313131313131313131313131313131313101000000000000002222222222222222222222222222222222222222222222222222222222222222000000000000000080969800000000000C0000001480209BCB82D80108000000433A5C632E6578650B00000022433A5C632E65786522207B0000000080209BCB82D80108000000433A5C672E6578650B00000022433A5C672E657865222000000000000000000000000000000000000000000000000000000000E09304000000000000F5A6DD91B69B93F15E49727DC775131E383B54ED48362BB8058939AC6EBE178A";
        Assert.Equal(Convert.FromHexString(hex),ControlProtocol.Encode(Ready,Key));
        Assert.Equal(Ready,ControlProtocol.Decode(Convert.FromHexString(hex),Key));
    }

    [Fact] public void ReadyBeforeTargetExistsAndAssignmentRoundTrip()
    {
        Assert.Equal(Ready,ControlProtocol.Decode(ControlProtocol.Encode(Ready,Key),Key));
        Assert.Equal(Assigned,ControlProtocol.Decode(ControlProtocol.Encode(Assigned,Key),Key));
        Assert.EndsWith("\" ",ControlProtocol.Decode(ControlProtocol.Encode(Assigned,Key),Key).App.CommandLine);
    }
    [Fact] public void WrongMacEveryTamperTruncationAndTailReject()
    {
        var bytes=ControlProtocol.Encode(Assigned,Key);
        for(var i=0;i<bytes.Length;i++)
        {
            var changed=bytes.ToArray(); changed[i]^=1;
            Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(changed,Key));
            Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(bytes.AsSpan(0,i),Key));
        }
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(bytes,new byte[32]));
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode([..bytes,0],Key));
    }
    [Fact] public void ChannelsRejectEachOthersFramesEvenWithSameKey()
    {
        Assert.Throws<GuardianProtocolException>(()=>GuardianProtocol.Decode(ControlProtocol.Encode(Assigned,Key),Key));
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(GuardianProtocol.Encode(GuardianProtocolTests.Frame(),Key),Key));
    }
    [Fact] public void CanonicalStageFieldsAreStrict()
    {
        var f=Assigned;
        ControlEnvelopeV2[] invalid=[f with {RecipientAppHandle=0},f with {RecipientAppHandle=ulong.MaxValue},
            f with {App=ProcessIdentity.Unassigned},Ready with {App=f.App},Ready with {RecipientAppHandle=1},
            Ready with {Policy=f.Policy},f with {Sequence=0},f with {Direction=FrameDirection.GuardianToApp},
            f with {Kind=FrameKind.CloseNormal},f with {DeadlineMs=300001},f with {Reason=CloseReason.Early},
            f with {Coordinator=f.Coordinator with {Pid=0}}];
        foreach(var value in invalid) Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Encode(value,Key));
    }
    [Fact] public void AssignedTupleCannotRetainPrelaunchT0OrProduceAdoption()
    {
        var zero=Assigned with {Policy=Assigned.Policy with {T0Ticks=0}};
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Encode(zero,Key));
        var bytes=ControlProtocol.Encode(Assigned,Key);
        bytes.AsSpan(115,8).Clear(); Sign(bytes); // Independently specified T0 field offset.
        using var g=GuardianHandshakeTests.Control(PeerRole.Guardian);
        Assert.Equal(AdapterStatus.Success,GuardianHandshakeTests.Send(g,Ready,1).Status);
        var result=g.Receive(bytes,500);
        Assert.Equal(AdapterStatus.Rejected,result.Status); Assert.Null(result.Value);
    }
    [Fact] public void Maximum4096Allowed4097Rejected()
    {
        var f=Assigned;
        var fit=f with {App=f.App with {CommandLine=f.App.CommandLine+new string('x',4096-ControlProtocol.Encode(f,Key).Length)}};
        var bytes=ControlProtocol.Encode(fit,Key); Assert.Equal(4096,bytes.Length);
        Assert.Equal(fit,ControlProtocol.Decode(bytes,Key));
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Encode(fit with {App=fit.App with {CommandLine=fit.App.CommandLine+"x"}},Key));
    }
    [Fact] public void AuthenticatedBadUtf8VersionAndTrailingBodyReject()
    {
        var bytes=ControlProtocol.Encode(Assigned,Key);
        // Domain text begins after prefix and its length; version follows the 32 ASCII bytes.
        bytes[8]=0xff; Sign(bytes); Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(bytes,Key));
        bytes=ControlProtocol.Encode(Assigned,Key); bytes[40]=3; Sign(bytes);
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(bytes,Key));
        bytes=ControlProtocol.Encode(Assigned,Key);
        byte[] tail=[..bytes[..^32],0,..new byte[32]];
        BinaryPrimitives.WriteUInt32LittleEndian(tail,(uint)(tail.Length-4)); Sign(tail);
        Assert.Throws<GuardianProtocolException>(()=>ControlProtocol.Decode(tail,Key));
    }
    private static void Sign(byte[] bytes)=>HMACSHA256.HashData(Key,bytes.AsSpan(0,bytes.Length-32)).CopyTo(bytes,bytes.Length-32);
}
