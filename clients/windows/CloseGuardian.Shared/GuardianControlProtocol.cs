using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
namespace Talenro.Observation.CloseGuardian;

public static class ControlProtocol
{
    private const string Label="Talenro.CloseGuardian.Control.v2";
    private static readonly UTF8Encoding Utf8=new(false,true);
    internal static void Validate(ControlEnvelopeV2 f)
    {
        if(f is null || !GuardianValidation.Policy(f.Policy) || !GuardianValidation.Identity(f.Coordinator) ||
            !GuardianValidation.Identity(f.Guardian) || f.Sequence==0 || f.DeadlineMs!=300000)
            throw new GuardianProtocolException();
        var assigned=GuardianValidation.Identity(f.App) && f.Policy.T0Ticks>0;
        var absent=f.App==ProcessIdentity.Unassigned && f.Policy.T0Ticks==0;
        var allowed=f.Direction switch
        {
            FrameDirection.CoordinatorToGuardian=>f.Kind switch
            {
                FrameKind.AssignTarget=>assigned && f.RecipientAppHandle is >0 and <=long.MaxValue && f.Reason==CloseReason.None,
                FrameKind.CloseEarly=>assigned && f.RecipientAppHandle==0 && f.Reason==CloseReason.Early,
                FrameKind.Abort=>(assigned||absent) && f.RecipientAppHandle==0 && f.Reason==CloseReason.None,
                _=>false
            },
            FrameDirection.GuardianToCoordinator=>f.RecipientAppHandle==0 && f.Reason==CloseReason.None && (f.Kind switch
            {
                FrameKind.Ready=>absent,
                FrameKind.Ack=>assigned,
                FrameKind.Reject=>assigned||absent,
                _=>false
            }),
            _=>false
        };
        if(!allowed) throw new GuardianProtocolException();
    }
    public static byte[] Encode(ControlEnvelopeV2 frame, ReadOnlySpan<byte> key)
    {
        Validate(frame); if(key.Length!=32) throw new GuardianProtocolException();
        try
        {
            using var stream=new MemoryStream(); using var writer=new BinaryWriter(stream,Utf8,true);
            void Text(string value) { var bytes=Utf8.GetBytes(value); writer.Write((uint)bytes.Length); writer.Write(bytes); }
            void Identity(ProcessIdentity p) { writer.Write(p.Pid); writer.Write(p.CreationFileTimeUtc); Text(p.Path); Text(p.CommandLine); }
            writer.Write(0U); Text(Label); writer.Write((byte)2); writer.Write((byte)frame.Direction); writer.Write((byte)frame.Kind);
            writer.Write(Encoding.ASCII.GetBytes(frame.Policy.RunId.ToString("N")));
            writer.Write(frame.Sequence); writer.Write(Convert.FromHexString(frame.Policy.Digest));
            writer.Write(frame.Policy.T0Ticks); writer.Write(frame.Policy.Frequency);
            Identity(frame.Coordinator); Identity(frame.Guardian); Identity(frame.App);
            writer.Write(frame.RecipientAppHandle); writer.Write(frame.DeadlineMs); writer.Write((byte)frame.Reason);
            var body=stream.ToArray(); if(body.Length+32>4096) throw new GuardianProtocolException();
            BinaryPrimitives.WriteUInt32LittleEndian(body,(uint)(body.Length+32-4));
            return [..body,..HMACSHA256.HashData(key,body)];
        }
        catch(EncoderFallbackException) { throw new GuardianProtocolException(); }
    }
    public static ControlEnvelopeV2 Decode(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> key)
    {
        if(key.Length!=32 || bytes.Length<36 || bytes.Length>4096 ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes)!=(uint)(bytes.Length-4)) throw new GuardianProtocolException();
        var data=bytes[..^32];
        if(!CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(key,data),bytes[^32..])) throw new GuardianProtocolException();
        try
        {
            using var stream=new MemoryStream(data[4..].ToArray(),false); using var reader=new BinaryReader(stream,Utf8);
            byte[] Exact(int n) { var value=reader.ReadBytes(n); if(value.Length!=n) throw new GuardianProtocolException(); return value; }
            string Text() { var n=reader.ReadUInt32(); if(n>4096 || n>stream.Length-stream.Position) throw new GuardianProtocolException(); return Utf8.GetString(Exact((int)n)); }
            ProcessIdentity Identity()=>new(reader.ReadInt32(),reader.ReadInt64(),Text(),Text());
            if(Text()!=Label || reader.ReadByte()!=2) throw new GuardianProtocolException();
            var direction=(FrameDirection)reader.ReadByte(); var kind=(FrameKind)reader.ReadByte();
            var run=Utf8.GetString(Exact(32));
            if(!GuardianValidation.Hex(run,32) || !Guid.TryParseExact(run,"N",out var id)) throw new GuardianProtocolException();
            var sequence=reader.ReadUInt64(); var digest=Convert.ToHexString(Exact(32)).ToLowerInvariant();
            var policy=new GuardianPolicy(id,digest,reader.ReadInt64(),reader.ReadInt64());
            var frame=new ControlEnvelopeV2(direction,kind,policy,sequence,Identity(),Identity(),Identity(),
                reader.ReadUInt64(),reader.ReadInt64(),(CloseReason)reader.ReadByte());
            if(stream.Position!=stream.Length) throw new GuardianProtocolException();
            Validate(frame); return frame;
        }
        catch(Exception error) when(error is EndOfStreamException or DecoderFallbackException or OverflowException)
        { throw new GuardianProtocolException(); }
    }
}
