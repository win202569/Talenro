namespace Talenro.Observation.CloseGuardian;

public sealed record ReceiptEvidence(ProcessIdentity? Subject,IdentityEvidence? Identity,long? T0Ticks,
    long? Frequency,CloseReason? RequestReason,int? ExitCode,bool? OriginalExitVerified,
    string? ArtifactManifestDigest,long? WindowGeneration,bool Finalized);
public sealed record ReceiptRow(Guid RunId,string PolicyDigest,PeerRole Producer,ulong Sequence,
    string Event,long ElapsedMs,string Outcome,ReceiptEvidence Evidence);
public sealed record ReceiptStamp(long CompletedMs);
public sealed record ReceiptOwner(Guid RunId,PeerRole Producer,bool ExclusiveCreate,bool AppendOnly,bool ValidatedRoot,bool NoReparse);
public interface IReceiptWriter
{
    ReceiptOwner Owner { get; }
    ValueTask AppendAndFlushAsync(ReceiptRow row,CancellationToken ct);
}
public interface IReceiptSink
{ ValueTask<AdapterResult<ReceiptStamp>> AppendAsync(ReceiptRow row,long deadlineMs,CancellationToken ct); }
public sealed class GuardianReceipts(GuardianPolicy policy,ProcessIdentity subject,PeerRole producer,
    string manifest,IReceiptWriter writer,IGuardianClock clock,IDeadlineWaiter waiter):IReceiptSink,IRegisteredReceiptSink
{
    private int busy,failed;
    private ulong next=1;
    private long last=-1;
    private bool finalized;
    public ValueTask<AdapterResult<ReceiptStamp>> AppendAsync(ReceiptRow row,long deadlineMs,CancellationToken ct)=>AppendCore(row,deadlineMs,ct,null);
    public ValueTask<AdapterResult<ReceiptStamp>> AppendRegisteredAsync(ReceiptRow row,long deadlineMs,OperationContext owner)
    {owner.RequireResources(writer);return AppendCore(row,Math.Min(deadlineMs,owner.DeadlineMs),owner.CancellationToken,owner);}
    private async ValueTask<AdapterResult<ReceiptStamp>> AppendCore(ReceiptRow row,long deadlineMs,CancellationToken ct,OperationContext? owner)
    {
        if(Volatile.Read(ref failed)!=0 || Interlocked.Exchange(ref busy,1)!=0)
        { Interlocked.Exchange(ref failed,1); return new(AdapterStatus.Rejected,null,"ReceiptBusyOrFailed"); }
        try
        {
            var now=BoundedPort.Now(clock,deadlineMs);
            if(now is null || row is null || row.ElapsedMs>now || row.ElapsedMs<last || !Valid(row))
            { Interlocked.Exchange(ref failed,1); return new(AdapterStatus.Rejected,null,"ReceiptRejected"); }
            var result=await BoundedPort.Run(async token=>{
                await writer.AppendAndFlushAsync(row,token).ConfigureAwait(false);
                return new ReceiptStamp(BoundedPort.Now(clock,deadlineMs)??throw new TimeoutException());
            },clock,waiter,deadlineMs,ct,owner:owner);
            if(result.Status!=AdapterStatus.Success || Volatile.Read(ref failed)!=0)
            { Interlocked.Exchange(ref failed,1); return result with {Status=result.Status==AdapterStatus.Success?AdapterStatus.Rejected:result.Status,Value=null,ErrorCode="ReceiptNotCommitted"}; }
            last=row.ElapsedMs; next++; finalized=row.Evidence.Finalized;
            return result;
        }
        catch { Interlocked.Exchange(ref failed,1); return new(AdapterStatus.Failed,null,"ReceiptFailed"); }
        finally { Interlocked.Exchange(ref busy,0); }
    }
    private bool Valid(ReceiptRow row)
        =>ValidateSchema(policy,subject,producer,manifest,writer.Owner,row,next,finalized);
    internal static bool ValidateSchema(GuardianPolicy policy,ProcessIdentity subject,PeerRole producer,string manifest,
        ReceiptOwner owner,ReceiptRow row,ulong next,bool finalized)
    {
        var e=row.Evidence;
        if(finalized || !GuardianValidation.Policy(policy) || !GuardianValidation.Identity(subject) ||
            !GuardianValidation.Hex(manifest,64) || !Enum.IsDefined(producer) ||
            owner.RunId!=policy.RunId || owner.Producer!=producer || !owner.ExclusiveCreate || !owner.AppendOnly ||
            !owner.ValidatedRoot || !owner.NoReparse || row.RunId!=policy.RunId || row.PolicyDigest!=policy.Digest ||
            row.Producer!=producer || row.Sequence!=next || row.ElapsedMs<0 || row.ElapsedMs>=360000 ||
            row.Outcome is not ("COMPLETED" or "FAILED" or "UNKNOWN" or "NOT_EXERCISED") || e is null ||
            e.Subject is null || !GuardianValidation.SameIdentity(e.Subject,subject))return false;
        if(next==1 && row.Event!="CONTEXT")return false;
        var context=row.Event=="CONTEXT";
        var identity=context || row.Event is "READY" or "BOUND";
        var request=row.Event is "CLAIM" or "SEND_STARTED" or "SEND_COMPLETE" or "ACCEPTED" or "ENQUEUED" or "INVOKED";
        var exit=row.Event=="EXIT"; var final=row.Event=="FINAL"; var window=row.Event=="INVOKED";
        if(!context && !identity && !request && !final && !exit && row.Event!="REJECTED")return false;
        var authorized=row.Event switch {
            "CONTEXT" or "BOUND" or "REJECTED" or "FINAL"=>true,
            "READY"=>producer is PeerRole.Coordinator or PeerRole.Guardian,
            "CLAIM" or "SEND_STARTED" or "SEND_COMPLETE"=>producer==PeerRole.Guardian,
            "ACCEPTED" or "ENQUEUED" or "INVOKED"=>producer==PeerRole.Application,
            "EXIT"=>producer==PeerRole.Coordinator,
            _=>false
        };
        if(!authorized)return false;
        if(context && next!=1)return false;
        if(!exit && (identity ? !GuardianIdentity.Verify(subject,e.Identity!) : e.Identity is not null))return false;
        if(context ? e.T0Ticks!=policy.T0Ticks || e.Frequency!=policy.Frequency : e.T0Ticks is not null || e.Frequency is not null)return false;
        if(context || final ? e.ArtifactManifestDigest!=manifest : e.ArtifactManifestDigest is not null)return false;
        if(request ? e.RequestReason is not (CloseReason.Deadline or CloseReason.Early or CloseReason.ParentLost) : e.RequestReason is not null)return false;
        if(exit)
        {
            // Schema consistency only. The coordinator must separately obtain original-handle
            // signal/exit evidence; a schema-valid row is never proof by itself.
            if(row.Outcome=="COMPLETED")
            { if(!PeerIdentity.RetainedIdentity(subject,e.Identity) || e.Identity!.Alive || e.ExitCode is null || e.OriginalExitVerified!=true)return false; }
            else if(row.Outcome is "UNKNOWN" or "FAILED")
            { if(e.ExitCode is not null || e.OriginalExitVerified==true || (e.Identity is not null && !PeerIdentity.RetainedIdentity(subject,e.Identity)))return false; }
            else return false;
        }
        else if(e.ExitCode is not null || e.OriginalExitVerified is not null)return false;
        if(window ? e.WindowGeneration is not >0 : e.WindowGeneration is not null)return false;
        return e.Finalized==final;
    }
}
