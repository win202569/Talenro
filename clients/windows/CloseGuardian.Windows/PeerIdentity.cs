namespace Talenro.Observation.CloseGuardian;

// Gateways are supplied explicitly. This layer has no P/Invoke, default factory or finalizer.
public sealed record ProcessFacts(IdentityEvidence Identity,string UserSid,int SessionId,bool Elevated,
    bool TokenSucceeded,bool PolicyPinsVerified,uint AccessMask,bool IsProcess,bool Inheritable);
public sealed record PeerPolicy(string UserSid,int SessionId);
public sealed record TransferOptions(uint DesiredAccess,bool Inherit,bool SameAccess,bool CloseSource);
public interface IProcessResource : IDisposable
{
    ProcessFacts Inspect();
    AdapterResult<AdapterValue<ulong>> DuplicateTo(IProcessResource recipient,TransferOptions options);
}
public sealed class ProcessLease : IDisposable
{
    private int users;
    private readonly TaskCompletionSource settled=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal ProcessLease(IProcessResource resource,ProcessIdentity identity)
    { Resource=resource??throw new ArgumentNullException(nameof(resource)); Identity=identity; }
    internal IProcessResource Resource { get; }
    internal object Gate { get; }=new();
    internal bool Closed { get; private set; }
    public ProcessIdentity Identity { get; }
    public Task Settled=>settled.Task;
    internal IDisposable Hold()
    { lock(Gate) { ObjectDisposedException.ThrowIf(Closed,this); users++; return new HoldToken(this); } }
    private sealed class HoldToken(ProcessLease lease):IDisposable
    { private ProcessLease? owner=lease; public void Dispose()=>Interlocked.Exchange(ref owner,null)?.Drop(); }
    private void Drop() { lock(Gate) { users--; if(Closed && users==0)Release(); } }
    private void Release() { try { Resource.Dispose(); settled.TrySetResult(); } catch { settled.TrySetException(new InvalidOperationException("ProcessReleaseFailed")); } }
    public void Dispose() { lock(Gate) { if(Closed) return; Closed=true; if(users==0)Release(); } }
    public override string ToString()=>"ProcessLease [owned resource]";
}
public sealed class VerifiedPeer
{
    private readonly PipeLease? connected;private readonly ProcessLease? retained;
    internal VerifiedPeer(ProcessIdentity identity,IdentityEvidence evidence,PeerRole role,PipeLease? connected=null,ProcessLease? retained=null)
    { Identity=identity; Evidence=evidence; Role=role;this.connected=connected;this.retained=retained; }
    internal bool Connects(PipeLease pipe,ProcessLease process)=>ReferenceEquals(connected,pipe)&&ReferenceEquals(retained,process)&&!process.Closed&&!pipe.IsClosed;
    public ProcessIdentity Identity { get; }
    public IdentityEvidence Evidence { get; }
    public PeerRole Role { get; }
}
public interface IPeerProbe
{
    // Query connected instance and retained native object; never reopen a pipe by name.
    ValueTask<ProcessFacts> QueryAsync(IPipeResource connected,IProcessResource retained,CancellationToken ct);
}
public interface IPeerIdentity
{
    ValueTask<AdapterResult<VerifiedPeer>> VerifyAsync(PipeLease connected,ProcessLease retained,
        ProcessIdentity expected,PeerRole role,long deadlineMs,CancellationToken ct);
}
public sealed class PeerIdentity(PeerPolicy policy,IPeerProbe? probe=null,IGuardianClock? clock=null,IDeadlineWaiter? waiter=null):IPeerIdentity,IRegisteredPeerIdentity
{
    private int queried;
    public ValueTask<AdapterResult<VerifiedPeer>> VerifyAsync(PipeLease connected,ProcessLease retained,
        ProcessIdentity expected,PeerRole role,long deadlineMs,CancellationToken ct)=>VerifyCore(connected,retained,expected,role,deadlineMs,ct,null);
    public ValueTask<AdapterResult<VerifiedPeer>> VerifyRegisteredAsync(PipeLease connected,ProcessLease retained,
        ProcessIdentity expected,PeerRole role,long deadlineMs,OperationContext owner)
    {owner.RequireResources(connected,retained);return VerifyCore(connected,retained,expected,role,Math.Min(deadlineMs,owner.DeadlineMs),owner.CancellationToken,owner);}
    private async ValueTask<AdapterResult<VerifiedPeer>> VerifyCore(PipeLease connected,ProcessLease retained,
        ProcessIdentity expected,PeerRole role,long deadlineMs,CancellationToken ct,OperationContext? owner)
    {
        if(Interlocked.Exchange(ref queried,1)!=0 || probe is null || clock is null || waiter is null ||
            !Enum.IsDefined(role) || !GuardianValidation.SameIdentity(retained.Identity,expected))
            return new(AdapterStatus.Rejected,null,"PeerRejected");
        return await BoundedPort.Run(async token=>{
            using var pipeHold=connected.Hold(); using var processHold=retained.Hold();
            var facts=await probe.QueryAsync(connected.Resource,retained.Resource,token).ConfigureAwait(false);
            if(!Valid(policy,facts,expected))throw new InvalidOperationException();
            return new VerifiedPeer(expected,facts.Identity,role,connected,retained);
        },clock,waiter,deadlineMs,ct,owner:owner);
    }
    internal static bool RetainedIdentity(ProcessIdentity expected,IdentityEvidence? e)=>
        GuardianValidation.Identity(expected) && e is not null && e.NativeSucceeded && e.CimSucceeded &&
        e.RetainedPid==expected.Pid && e.RetainedCreation==expected.CreationFileTimeUtc && e.CimPid==expected.Pid &&
        e.CimCreationUtcTicks==(expected.CreationFileTimeUtc+504911232000000000L)/10*10 &&
        string.Equals(expected.Path,e.CimPath,StringComparison.OrdinalIgnoreCase) &&
        string.Equals(expected.CommandLine,e.CimCommandLine,StringComparison.Ordinal);
    internal static bool Valid(PeerPolicy policy,ProcessFacts f,ProcessIdentity expected,bool connected=true)=>
        !string.IsNullOrWhiteSpace(policy.UserSid) && policy.SessionId>=0 && f is not null &&
        f.TokenSucceeded && f.PolicyPinsVerified && f.IsProcess && !f.Inheritable && !f.Elevated &&
        string.Equals(f.UserSid,policy.UserSid,StringComparison.Ordinal) && f.SessionId==policy.SessionId &&
        (connected?GuardianIdentity.Verify(expected,f.Identity):RetainedIdentity(expected,f.Identity) && f.Identity.Alive);
}
public interface IAdoptionGateway
{
    // Must atomically retain only this assignment's original handle. Failure never owns/closes
    // an unverified numeric value. An OS implementation needs its own ownership proof.
    AdapterResult<ProcessLease> AdoptOriginal(ulong value,object assignment,ProcessIdentity expected);
}
public interface IHandleTransfer
{ AdapterResult<AdapterValue<ulong>> DuplicateOriginal(ProcessLease app,ProcessLease guardian); }
public sealed class HandleTransfer(PeerPolicy policy,ProcessIdentity expectedApp,ProcessIdentity expectedGuardian):IHandleTransfer
{
    private readonly object gate=new();
    private bool attempted;
    public const uint QuerySynchronize=0x00101000;
    public const uint GuardianRecipient=0x00101040;
    public AdapterResult<AdapterValue<ulong>> DuplicateOriginal(ProcessLease app,ProcessLease guardian)
    {
        lock(gate)
        {
            if(attempted) return new(AdapterStatus.Rejected,null,"TransferRejected");
            attempted=true;
            lock(app.Gate) lock(guardian.Gate)
            {
                if(app.Closed || guardian.Closed || ReferenceEquals(app,guardian) ||
                    !GuardianValidation.Identity(expectedApp) || !GuardianValidation.Identity(expectedGuardian) ||
                    !GuardianValidation.SameIdentity(app.Identity,expectedApp) || !GuardianValidation.SameIdentity(guardian.Identity,expectedGuardian))
                    return new(AdapterStatus.Rejected,null,"TransferRejected");
                try
                {
                    var a=app.Resource.Inspect(); var g=guardian.Resource.Inspect();
                    if(!PeerIdentity.Valid(policy,a,expectedApp,false) || !PeerIdentity.Valid(policy,g,expectedGuardian,false) ||
                        a.AccessMask!=QuerySynchronize || g.AccessMask!=GuardianRecipient)
                        return new(AdapterStatus.Rejected,null,"TransferRejected");
                    var result=app.Resource.DuplicateTo(guardian.Resource,new(QuerySynchronize,false,false,false));
                    if(result.Status==AdapterStatus.Success && result.Value?.Value is >0 and <=long.MaxValue)
                        return new(AdapterStatus.Success,result.Value,"");
                    return new(result.Status is AdapterStatus.Success or AdapterStatus.Unknown?AdapterStatus.Unknown:AdapterStatus.Failed,null,"TransferFailed");
                }
                catch { return new(AdapterStatus.Unknown,null,"TransferUnknown"); }
            }
        }
    }
}
public sealed class HandleAdoption(IAdoptionGateway gateway,PeerPolicy policy,object assignment,ProcessIdentity expected)
{
    private int attempted;
    public AdapterResult<ProcessLease> AdoptOnce(ulong value)
    {
        if(Interlocked.Exchange(ref attempted,1)!=0 || value is 0 or >long.MaxValue)
            return new(AdapterStatus.Rejected,null,"AdoptionRejected");
        ProcessLease? owned=null;
        try
        {
            var result=gateway.AdoptOriginal(value,assignment,expected);
            if(result.Status!=AdapterStatus.Success || result.Value is null)
                return new(AdapterStatus.Rejected,null,"AdoptionRejected");
            owned=result.Value;
            lock(owned.Gate)
            {
                var facts=owned.Resource.Inspect();
                if(owned.Closed || !GuardianValidation.SameIdentity(owned.Identity,expected) ||
                    !PeerIdentity.Valid(policy,facts,expected,false) || facts.AccessMask!=HandleTransfer.QuerySynchronize)
                { owned.Dispose(); return new(AdapterStatus.Rejected,null,"AdoptionRejected"); }
                return new(AdapterStatus.Success,owned,"");
            }
        }
        catch { owned?.Dispose(); return new(AdapterStatus.Failed,null,"AdoptionFailed"); }
    }
}
