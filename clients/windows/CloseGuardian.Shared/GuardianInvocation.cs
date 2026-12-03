using System.Security.Cryptography;
namespace Talenro.Observation.CloseGuardian;

public sealed record LaunchOrigin(long Ticks,long Frequency);
public sealed record LaunchResult(ProcessLease Original,IdentityEvidence Identity,long AcquiredMs);
public sealed class ReadyBinding
{
    internal ReadyBinding(InvocationScope issuer,ProcessLease guardian,PipeLease pipe,GuardianControlSession control,long age)
    {Issuer=issuer;Guardian=guardian;Pipe=pipe;Control=control;ReadyAgeMs=age;}
    internal InvocationScope Issuer{get;} internal ProcessLease Guardian{get;} internal PipeLease Pipe{get;}
    internal GuardianControlSession Control{get;} public long ReadyAgeMs{get;}
    public override string ToString()=>"ReadyBinding [private invocation]";
}
public sealed class AssignedBinding
{
    internal AssignedBinding(InvocationScope issuer,ReadyBinding ready,LaunchOrigin origin,LaunchResult launch,GuardianPolicy policy)
    {Issuer=issuer;Ready=ready;Origin=origin;Original=launch.Original;AcquiredMs=launch.AcquiredMs;Session=new(policy,ready.Guardian.Identity,Original.Identity);}
    internal InvocationScope Issuer{get;} internal ReadyBinding Ready{get;} internal LaunchOrigin Origin{get;}
    public ProcessLease Original{get;} public long AcquiredMs{get;} public GuardianPolicy Policy=>Session.Policy;
    public GuardianSessionBinding Session{get;}
    public override string ToString()=>"AssignedBinding [private invocation]";
}

// Coordinator-only typed authority. No process launcher or default native composition.
public sealed class InvocationScope:IDisposable
{
    private readonly object gate=new();private readonly ProcessIdentity coordinator;
    private bool entered,preflight,failed,launchConsumed,recorded;
    private GuardianControlSession? control;private ProcessLease? guardian;private PipeLease? pipe;private VerifiedPeer? peer;
    private long frequency;private byte[]? appKey;private ReadyBinding? ready;private LaunchOrigin? origin;private LaunchResult? launch;private AssignedBinding? assigned;
    private readonly List<GuardianHandshake> handshakes=[];
    private OperationRegistry? operations;private bool resourcesReleased;
    internal bool ResourcesReleased{get{lock(gate)return resourcesReleased;}}
    internal OperationRegistry CreateOperations(IGuardianClock clock)
    {
        lock(gate){if(failed||!entered||operations is not null)throw new InvalidOperationException("InvocationRegistryRejected");
            operations=new(Identity,clock);operations.OwnLifetime(Identity,ReleaseSessions);return operations;}
    }
    public Guid RunId {get;} public ReviewedManifest Manifest{get;}
    internal object Identity{get;}=new();
    private InvocationScope(ReviewedManifest manifest,Guid runId,ProcessIdentity coordinator){Manifest=manifest;RunId=runId;this.coordinator=coordinator;}
    public static AdapterResult<InvocationScope> Create(ReviewedManifest manifest,Guid runId,ProcessIdentity coordinator)=>
        manifest is not null&&runId!=Guid.Empty&&GuardianValidation.Identity(coordinator)?new(AdapterStatus.Success,new(manifest,runId,coordinator),""):new(AdapterStatus.Rejected,null,"InvocationRejected");
    private AdapterResult<T> Deny<T>() where T:class {failed=true;assigned?.Session.Revoke();return new(AdapterStatus.Rejected,null,"InvocationRejected");}
    public bool TryEnter(){lock(gate){if(failed||entered){failed=true;return false;}entered=true;return true;}}
    public bool VerifyPreflight(ManifestObservation readings){lock(gate){if(failed||!entered||preflight||!Manifest.VerifyObservation(readings)){failed=true;return false;}return preflight=true;}}
    public AdapterResult<GuardianControlSession> PrepareGuardian(ProcessLease retained,PipeLease connected,VerifiedPeer verified,long counterFrequency,ReadOnlySpan<byte> controlKey,ReadOnlySpan<byte> applicationKey)
    {
        lock(gate){try{
            if(failed||!preflight||control is not null||retained.Closed||verified.Role!=PeerRole.Guardian||!verified.Connects(connected,retained)||
                !GuardianValidation.SameIdentity(verified.Identity,retained.Identity)||!GuardianIdentity.Verify(retained.Identity,verified.Evidence)||
                !string.Equals(retained.Identity.Path,Manifest.HelperPath,StringComparison.OrdinalIgnoreCase)||retained.Identity.CommandLine!=Manifest.HelperCommand||
                counterFrequency<=0||controlKey.Length!=32||applicationKey.Length!=32||CryptographicOperations.FixedTimeEquals(controlKey,applicationKey))return Deny<GuardianControlSession>();
            using var held=retained.Hold();
            if(!PeerIdentity.Valid(new(Manifest.UserSid,Manifest.SessionId),retained.Resource.Inspect(),retained.Identity,false))return Deny<GuardianControlSession>();
            guardian=retained;pipe=connected;peer=verified;frequency=counterFrequency;appKey=applicationKey.ToArray();
            control=new(PeerRole.Coordinator,new(RunId,Manifest.Digest,0,frequency),coordinator,retained.Identity,verified.Evidence,controlKey);
            return new(AdapterStatus.Success,control,"");
        }catch{return Deny<GuardianControlSession>();}}
    }
    public AdapterResult<ReadyBinding> RegisterReady(ProcessLease retained,PipeLease connected,GuardianControlSession session,VerifiedPeer verified,ReadOnlyMemory<byte> frame,long readyAgeMs)
    {
        lock(gate){
            if(failed||ready is not null||control is null||!ReferenceEquals(retained,guardian)||!ReferenceEquals(connected,pipe)||
                !ReferenceEquals(session,control)||!ReferenceEquals(verified,peer)||!verified.Connects(connected,retained)||retained.Closed||readyAgeMs is <0 or >10000||
                control.Receive(frame.ToArray(),readyAgeMs).Status!=AdapterStatus.Success||!control.LaunchAllowed)return Deny<ReadyBinding>();
            ready=new(this,retained,connected,control,readyAgeMs);return new(AdapterStatus.Success,ready,"");
        }
    }
    public bool TryConsumeLaunch(){lock(gate){if(failed||ready is null||launchConsumed||!control!.ClaimLaunch()){failed=true;return false;}launchConsumed=true;return true;}}
    public AdapterResult<LaunchOrigin> CaptureOrigin(ReadyBinding binding,ICounterSource counter)
    {
        lock(gate){try{
            if(failed||!launchConsumed||origin is not null||!ReferenceEquals(binding,ready))return Deny<LaunchOrigin>();
            var sample=counter.Read();if(sample.Ticks<=0||sample.Frequency!=frequency)return Deny<LaunchOrigin>();
            origin=new(sample.Ticks,sample.Frequency);return new(AdapterStatus.Success,origin,"");
        }catch{return Deny<LaunchOrigin>();}}
    }
    // The registered trusted launch adapter records its result before binding; R5
    // will call this only after its R2 operation identity is checked. Not a public proof issuer.
    internal bool RecordLaunchResult(LaunchOrigin captured,LaunchResult result)
    {lock(gate){if(failed||!launchConsumed||origin is null||!ReferenceEquals(captured,origin)||recorded||result is null){failed=true;return false;}recorded=true;launch=result;return true;}}
    public AdapterResult<AssignedBinding> BindLaunch(ReadyBinding binding,LaunchOrigin captured,LaunchResult result)
    {
        lock(gate){try{
            if(failed||assigned is not null||!recorded||!ReferenceEquals(binding,ready)||!ReferenceEquals(captured,origin)||!ReferenceEquals(result,launch)||
                result.Original.Closed||result.AcquiredMs is <0 or >10000||!GuardianIdentity.Verify(result.Original.Identity,result.Identity)||
                !string.Equals(result.Original.Identity.Path,Manifest.AppPath,StringComparison.OrdinalIgnoreCase)||result.Original.Identity.CommandLine!=Manifest.AppCommand)return Deny<AssignedBinding>();
            using var held=result.Original.Hold();
            if(!PeerIdentity.Valid(new(Manifest.UserSid,Manifest.SessionId),result.Original.Resource.Inspect(),result.Original.Identity,false))return Deny<AssignedBinding>();
            assigned=new(this,binding,captured,result,new(RunId,Manifest.Digest,captured.Ticks,captured.Frequency));
            if(!control!.AttachBinding(assigned.Session))return Deny<AssignedBinding>();
            return new(AdapterStatus.Success,assigned,"");
        }catch{return Deny<AssignedBinding>();}}
    }
    public AdapterResult<GuardianHandshake> CreateHandshake(AssignedBinding binding,string challenge,IdentityEvidence appEvidence)
    {
        lock(gate){try{
            if(failed||!ReferenceEquals(binding,assigned)||appKey is null||handshakes.Count!=0)return Deny<GuardianHandshake>();
            var h=new GuardianHandshake(PeerRole.Guardian,binding.Policy,binding.Session.Guardian,binding.Session.App,challenge,appEvidence,appKey);
            h.AttachBinding(binding.Session);handshakes.Add(h);return new(AdapterStatus.Success,h,"");
        }catch{return Deny<GuardianHandshake>();}}
    }
    private void ReleaseSessions(){lock(gate){failed=true;assigned?.Session.Revoke();if(resourcesReleased)return;control?.Dispose();foreach(var h in handshakes)h.Dispose();if(appKey is not null)CryptographicOperations.ZeroMemory(appKey);resourcesReleased=true;}}
    public void Dispose()
    {
        OperationRegistry? owner;lock(gate){failed=true;assigned?.Session.Revoke();owner=operations;}
        // Deny authority immediately; cleanup joins independently of a caller awaiting it.
        if(owner is null)ReleaseSessions();else{owner.Revoke();_=owner.RetireAsync();}
    }
    public override string ToString()=>"InvocationScope [private authority]";
}
