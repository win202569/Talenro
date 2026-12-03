using System.Security.Cryptography;
namespace Talenro.Observation.CloseGuardian;

public sealed class GuardianHandshake : IDisposable
{
    private readonly object gate=new();
    private readonly PeerRole role;
    private readonly GuardianPolicy policy;
    private readonly ProcessIdentity guardian,app;
    private readonly byte[] key;
    private string guardianChallenge,appChallenge;
    private int step;
    private long last=-1;
    private bool failed;
    private GuardianSessionBinding? binding;
    internal void AttachBinding(GuardianSessionBinding value){lock(gate){if(binding is not null||failed||policy!=value.Policy||!GuardianValidation.SameIdentity(guardian,value.Guardian)||!GuardianValidation.SameIdentity(app,value.App))throw new GuardianProtocolException();binding=value;}}
    internal bool MatchesBinding(GuardianSessionBinding value){lock(gate)return !failed&&value.Active&&ReferenceEquals(value,binding);}
    private byte[]? prepared;
    private long preparedAt;
    private static readonly FrameKind[] Kinds=[FrameKind.Hello,FrameKind.Challenge,FrameKind.Proof,FrameKind.Bound,FrameKind.Bound];
    private static readonly ulong[] Sequences=[1,1,2,2,3];
    public GuardianHandshake(PeerRole role,GuardianPolicy policy,ProcessIdentity guardian,ProcessIdentity app,
        string localChallenge,IdentityEvidence peer,ReadOnlySpan<byte> key)
    {
        if(role is not (PeerRole.Guardian or PeerRole.Application) || !GuardianValidation.Policy(policy) || policy.T0Ticks<=0 ||
            !GuardianValidation.Identity(guardian) || !GuardianValidation.Identity(app) ||
            !GuardianValidation.Hex(localChallenge,64) || localChallenge==new string('0',64) || key.Length!=32 ||
            !GuardianIdentity.Verify(role==PeerRole.Guardian?app:guardian,peer)) throw new GuardianProtocolException();
        this.role=role; this.policy=policy; this.guardian=guardian; this.app=app; this.key=key.ToArray();
        guardianChallenge=role==PeerRole.Guardian?localChallenge:new string('0',64);
        appChallenge=role==PeerRole.Application?localChallenge:new string('0',64);
    }
    public AdapterResult<BoundSession> Receive(byte[] frame,long elapsedMs) => Advance(frame,elapsedMs,false);
    internal AdapterResult<byte[]> PrepareNextOutbound(long elapsedMs)
    {
        lock(gate)
        {
            var direction=role==PeerRole.Guardian?FrameDirection.GuardianToApp:FrameDirection.AppToGuardian;
            if(failed || prepared is not null || step>=Kinds.Length || elapsedMs<last || elapsedMs<0 || elapsedMs>10000 ||
                direction!=(step%2==0?FrameDirection.AppToGuardian:FrameDirection.GuardianToApp))
            { Reject(AdapterStatus.Rejected); return new(AdapterStatus.Rejected,null,"HandshakeSendRejected"); }
            var frame=new GuardianFrame(ChannelDomain.Application,direction,Kinds[step],policy,Sequences[step],guardian,app,
                guardianChallenge,appChallenge,300000,CloseReason.None);
            var bytes=GuardianProtocol.Encode(frame,key); prepared=bytes.ToArray(); preparedAt=elapsedMs;
            return new(AdapterStatus.Success,bytes,"");
        }
    }
    // Sent means full send completed; callers may never report intent as completion.
    public AdapterResult<BoundSession> Sent(byte[] frame,long elapsedMs) => Advance(frame,elapsedMs,true);
    private AdapterResult<BoundSession> Advance(byte[] bytes,long elapsed,bool sent)
    {
        lock(gate)
        {
            if(failed || step>=Kinds.Length) return Reject(AdapterStatus.Rejected);
            if(prepared is not null)
            {
                if(!sent || elapsed<preparedAt || bytes is null || !bytes.AsSpan().SequenceEqual(prepared))return Reject(AdapterStatus.Rejected);
                CryptographicOperations.ZeroMemory(prepared); prepared=null;
            }
            if(elapsed<0 || elapsed<last) return Reject(AdapterStatus.Rejected);
            if(elapsed>10000) return Reject(AdapterStatus.TimedOut);
            last=elapsed;
            try
            {
                var f=GuardianProtocol.Decode(bytes,key);
                var direction=step%2==0?FrameDirection.AppToGuardian:FrameDirection.GuardianToApp;
                var localDirection=role==PeerRole.Application?FrameDirection.AppToGuardian:FrameDirection.GuardianToApp;
                if(f.Domain!=ChannelDomain.Application || f.Direction!=direction || sent!=(direction==localDirection) ||
                    f.Sequence!=Sequences[step] || f.Policy!=policy ||
                    !GuardianValidation.SameIdentity(f.Guardian,guardian) || !GuardianValidation.SameIdentity(f.App,app))
                    return Reject(AdapterStatus.Rejected);
                if(f.Kind==FrameKind.Reject) return Reject(AdapterStatus.Rejected);
                if(f.Kind!=Kinds[step]) return Reject(AdapterStatus.Rejected);
                if(step==0 && role==PeerRole.Guardian) appChallenge=f.AppChallenge;
                if(step==1 && role==PeerRole.Application) guardianChallenge=f.GuardianChallenge;
                if(f.AppChallenge!=appChallenge || f.GuardianChallenge!=(step==0?new string('0',64):guardianChallenge))
                    return Reject(AdapterStatus.Rejected);
                step++;
                if(step<Kinds.Length) return new(AdapterStatus.Pending,null,"");
                var bound=new BoundSession(policy,guardian,app,guardianChallenge,appChallenge,
                    role==PeerRole.Guardian?3UL:4UL,role==PeerRole.Guardian?4UL:3UL,elapsed);
                CryptographicOperations.ZeroMemory(key);
                return new(AdapterStatus.Success,bound,"");
            }
            catch(GuardianProtocolException) { return Reject(AdapterStatus.Rejected); }
        }
    }
    private AdapterResult<BoundSession> Reject(AdapterStatus status)
    { failed=true; CryptographicOperations.ZeroMemory(key); if(prepared is not null){CryptographicOperations.ZeroMemory(prepared);prepared=null;} return new(status,null,"HandshakeRejected"); }
    public void Dispose() { lock(gate) Reject(AdapterStatus.Rejected); }
}
public enum ControlIntent { None, AdoptHandle, EarlyClose, Abort }
public sealed record ControlProgress(ControlIntent Intent,ulong Handle)
{
    public override string ToString() => "ControlProgress [private handle data]";
}
public sealed class GuardianControlSession : IDisposable
{
    private readonly object gate=new();
    private readonly PeerRole role;
    private readonly GuardianPolicy readyPolicy;
    private readonly ProcessIdentity coordinator,guardian;
    private readonly byte[] key;
    private GuardianPolicy? assignedPolicy;
    private ProcessIdentity? app;
    private int stage;
    private ulong nextCoordinator=1,nextGuardian=1;
    private long last=-1;
    private bool failed,launched,adopted,armed;
    private GuardianSessionBinding? binding;
    internal bool AttachBinding(GuardianSessionBinding value)
    {lock(gate){if(failed||binding is not null||!launched||stage!=1||value.Policy.RunId!=readyPolicy.RunId||value.Policy.Digest!=readyPolicy.Digest||value.Policy.Frequency!=readyPolicy.Frequency||!GuardianValidation.SameIdentity(value.Guardian,guardian))return false;binding=value;return true;}}
    internal bool MatchesBinding(GuardianSessionBinding value){lock(gate)return !failed&&value.Active&&ReferenceEquals(value,binding);}
    private byte[]? pendingSend;
    private long preparedAt;
    public GuardianControlSession(PeerRole role,GuardianPolicy readyPolicy,ProcessIdentity coordinator,
        ProcessIdentity guardian,IdentityEvidence peer,ReadOnlySpan<byte> key)
    {
        if(role is not (PeerRole.Coordinator or PeerRole.Guardian) || !GuardianValidation.Policy(readyPolicy) ||
            readyPolicy.T0Ticks!=0 || !GuardianValidation.Identity(coordinator) || !GuardianValidation.Identity(guardian) ||
            key.Length!=32 || !GuardianIdentity.Verify(role==PeerRole.Guardian?coordinator:guardian,peer))
            throw new GuardianProtocolException();
        this.role=role; this.readyPolicy=readyPolicy; this.coordinator=coordinator; this.guardian=guardian; this.key=key.ToArray();
    }
    public bool LaunchAllowed { get { lock(gate) return !failed && role==PeerRole.Coordinator && stage==1 && !launched; } }
    public bool PromptsAllowed { get { lock(gate) return !failed && role==PeerRole.Coordinator && stage==4; } }
    public bool AppArmed { get { lock(gate) return armed; } }
    public bool ClaimLaunch() { lock(gate) { if(!LaunchAllowed) return false; launched=true; return true; } }
    public AdapterResult<ControlProgress> Receive(byte[] frame,long elapsedMs) => Advance(frame,elapsedMs,false);
    internal AdapterResult<byte[]> PrepareAcknowledgement(long elapsedMs)
    {
        lock(gate)
        {
            if(role!=PeerRole.Guardian || assignedPolicy is null || app is null ||
                !((stage==2 && adopted) || (stage==3 && armed)))
            { Reject(); return new(AdapterStatus.Rejected,null,"ControlAckRejected"); }
            return PrepareSend(new(FrameDirection.GuardianToCoordinator,FrameKind.Ack,assignedPolicy,nextGuardian,
                coordinator,guardian,app,0,300000,CloseReason.None),elapsedMs);
        }
    }
    // The adapter may send only these bytes, once. Sent records full physical completion.
    public AdapterResult<byte[]> PrepareSend(ControlEnvelopeV2 frame,long elapsedMs)
    {
        lock(gate)
        {
            AdapterResult<byte[]> Denied(AdapterStatus status=AdapterStatus.Rejected)
            { Reject(status); return new(status,null,"ControlRejected"); }
            if(failed || pendingSend is not null) return Denied();
            try
            {
                var bytes=ControlProtocol.Encode(frame,key);
                var localDirection=role==PeerRole.Coordinator?FrameDirection.CoordinatorToGuardian:FrameDirection.GuardianToCoordinator;
                if(frame.Direction!=localDirection || !GuardianValidation.SameIdentity(frame.Coordinator,coordinator) ||
                    !GuardianValidation.SameIdentity(frame.Guardian,guardian) || frame.Policy.RunId!=readyPolicy.RunId ||
                    frame.Policy.Digest!=readyPolicy.Digest || frame.Policy.Frequency!=readyPolicy.Frequency ||
                    frame.Sequence!=(role==PeerRole.Coordinator?nextCoordinator:nextGuardian)) return Denied();
                var assignment=stage==1 && frame.Kind==FrameKind.AssignTarget;
                if(binding is not null&&(!binding.Active||frame.Policy!=binding.Policy||!GuardianValidation.SameIdentity(frame.App,binding.App)))return Denied();
                if(elapsedMs<0 || (!assignment && elapsedMs<last)) return Denied();
                if(elapsedMs>=360000 || (stage<4 && !armed && elapsedMs>10000)) return Denied(AdapterStatus.TimedOut);
                if(stage>=2 && (frame.Policy!=assignedPolicy || app is null || !GuardianValidation.SameIdentity(frame.App,app)))
                    return Denied();
                var allowed=frame.Kind switch {
                    FrameKind.Ready => stage==0 && frame.Policy==readyPolicy,
                    FrameKind.AssignTarget => stage==1 && launched,
                    FrameKind.Ack => (stage==2 && frame.Sequence==2 && adopted) || (stage==3 && frame.Sequence==3 && armed),
                    FrameKind.Abort => stage>=2 || (stage==1 && frame.App==ProcessIdentity.Unassigned && frame.Policy==readyPolicy),
                    FrameKind.CloseEarly => stage>=2 && elapsedMs<300000,
                    _ => false
                };
                if(!allowed) return Denied();
                pendingSend=bytes.ToArray(); preparedAt=elapsedMs;
                return new(AdapterStatus.Success,bytes,"");
            }
            catch(GuardianProtocolException) { return Denied(); }
        }
    }
    public AdapterResult<ControlProgress> Sent(byte[] frame,long elapsedMs) => Advance(frame,elapsedMs,true);
    private AdapterResult<ControlProgress> Advance(byte[] bytes,long elapsed,bool sent)
    {
        lock(gate)
        {
            if(failed) return Reject();
            if(sent)
            {
                if(pendingSend is null || bytes is null || elapsed<preparedAt ||
                    !bytes.AsSpan().SequenceEqual(pendingSend)) return Reject();
                CryptographicOperations.ZeroMemory(pendingSend); pendingSend=null;
            }
            try
            {
                var f=ControlProtocol.Decode(bytes,key);
                var fromCoordinator=f.Direction==FrameDirection.CoordinatorToGuardian;
                var localDirection=role==PeerRole.Coordinator?FrameDirection.CoordinatorToGuardian:FrameDirection.GuardianToCoordinator;
                if(sent!=(f.Direction==localDirection) || !GuardianValidation.SameIdentity(f.Coordinator,coordinator) ||
                    !GuardianValidation.SameIdentity(f.Guardian,guardian) || f.Policy.RunId!=readyPolicy.RunId ||
                    f.Policy.Digest!=readyPolicy.Digest || f.Policy.Frequency!=readyPolicy.Frequency ||
                    f.Sequence!=(fromCoordinator?nextCoordinator:nextGuardian)) return Reject();
                var assignment=stage==1 && f.Kind==FrameKind.AssignTarget;
                if(elapsed<0 || (!assignment && elapsed<last)) return Reject();
                if(elapsed>=360000 || (stage<4 && !armed && elapsed>10000)) return Reject(AdapterStatus.TimedOut);
                last=elapsed;
                if(stage>=2 && (f.Policy!=assignedPolicy || app is null || !GuardianValidation.SameIdentity(f.App,app))) return Reject();
                if(f.Kind==FrameKind.Reject) return Reject();
                ControlIntent intent=ControlIntent.None; ulong handle=0;
                switch(f.Kind)
                {
                    case FrameKind.Ready when stage==0:
                        if(f.Policy!=readyPolicy) return Reject();
                        stage=1; break;
                    case FrameKind.AssignTarget when stage==1:
                        if(role==PeerRole.Coordinator && !launched) return Reject();
                        app=f.App; assignedPolicy=f.Policy; stage=2;
                        if(role==PeerRole.Guardian) { intent=ControlIntent.AdoptHandle; handle=f.RecipientAppHandle; }
                        break;
                    case FrameKind.Ack when stage==2 && f.Sequence==2:
                        if(role==PeerRole.Guardian && !adopted) return Reject();
                        stage=3; break;
                    case FrameKind.Ack when stage==3 && f.Sequence==3:
                        if(role==PeerRole.Guardian && !armed) return Reject();
                        stage=4; break;
                    case FrameKind.Abort when stage>=1:
                        if(stage==1 && (f.App!=ProcessIdentity.Unassigned || f.Policy!=readyPolicy)) return Reject();
                        intent=ControlIntent.Abort; failed=true; break;
                    case FrameKind.CloseEarly when stage>=2:
                        if(elapsed>=300000) return Reject(AdapterStatus.TimedOut);
                        intent=ControlIntent.EarlyClose; failed=true; break;
                    default: return Reject();
                }
                if(fromCoordinator) nextCoordinator++; else nextGuardian++;
                if(failed) CryptographicOperations.ZeroMemory(key);
                return new(AdapterStatus.Success,new(intent,handle),"");
            }
            catch(GuardianProtocolException) { return Reject(); }
        }
    }
    public bool RecordAdoption(IdentityEvidence evidence)
    {
        lock(gate)
        {
            if(failed || role!=PeerRole.Guardian || stage!=2 || adopted || app is null) return false;
            if(!GuardianIdentity.Verify(app,evidence)) { Reject(); return false; }
            adopted=true; return true;
        }
    }
    public bool RecordAppBound(BoundSession session,long elapsedMs)
    {
        lock(gate)
        {
            if(failed || role!=PeerRole.Guardian || stage!=3 || armed || session is null || app is null) return false;
            if(elapsedMs<0 || elapsedMs<last || elapsedMs>10000 || session.CompletedMs<0 ||
                session.CompletedMs>elapsedMs || session.Policy!=assignedPolicy || !GuardianValidation.SameIdentity(session.Guardian,guardian) ||
                !GuardianValidation.SameIdentity(session.App,app) || session.NextSend!=3 || session.NextReceive!=4)
            { Reject(); return false; }
            last=elapsedMs; armed=true; return true;
        }
    }
    private AdapterResult<ControlProgress> Reject(AdapterStatus status=AdapterStatus.Rejected)
    {
        failed=true; CryptographicOperations.ZeroMemory(key);
        if(pendingSend is not null) { CryptographicOperations.ZeroMemory(pendingSend); pendingSend=null; }
        return new(status,null,"ControlRejected");
    }
    public void TransportFailed() { lock(gate) Reject(); }
    public void Dispose() { lock(gate) Reject(); }
}
