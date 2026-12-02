namespace Talenro.Observation.CloseGuardian;

public sealed record OriginalExitFacts(int Pid,long Creation,uint WaitResult,bool NativeExitSucceeded,int NativeExitCode,
    long NativeExitFileTime,bool ManagedWaitSignaled,bool ManagedHasExited,int ManagedExitCode,long ManagedExitFileTime);
public interface IOriginalExitReader
{ValueTask<OriginalExitFacts> ReadAsync(IProcessResource original,CancellationToken ct);}
public sealed class OriginalExitProof
{
    internal OriginalExitProof(object issuer,GuardianPolicy policy,ProcessLease original,long elapsed,int exitCode)
    {Issuer=issuer;Policy=policy;Original=original;ElapsedMs=elapsed;ExitCode=exitCode;}
    internal object Issuer {get;} internal GuardianPolicy Policy {get;} internal ProcessLease Original {get;}
    public long ElapsedMs {get;} public int ExitCode {get;}
}
public sealed class CoordinatorFinalProof
{
    internal CoordinatorFinalProof(object issuer,OriginalExitProof exit,CloseVerdict verdict)
    {Issuer=issuer;Exit=exit;Verdict=verdict;}
    internal object Issuer{get;} internal OriginalExitProof Exit{get;}
    public CloseVerdict Verdict{get;}
}
// Coordinator-only composition: the original launch lease, never the guardian duplicate.
// Native reader is injected; no default, reopen-by-PID or OS call is present here.
public sealed class CoordinatorOriginalExit(GuardianPolicy policy,ProcessLease original,IGuardianClock clock,IOriginalExitReader reader)
{
    private long last=-1;private int busy;
    public bool Owns(OriginalExitProof proof)=>proof is not null&&ReferenceEquals(proof.Issuer,this)&&
        ReferenceEquals(proof.Original,original)&&proof.Policy==policy&&proof.ElapsedMs is >=0 and <360000;
    public bool OwnsFinal(CoordinatorFinalProof proof)=>proof is not null&&ReferenceEquals(proof.Issuer,this)&&Owns(proof.Exit);
    public AdapterResult<CoordinatorFinalProof> FinalizeEvidence(OriginalExitProof exit,IReadOnlyList<ReceiptRow> rows,string manifest)
    {
        try
        {
            var now=clock.ElapsedMs();
            if(!Owns(exit)||now.Status!=AdapterStatus.Success||now.Value is null||now.Value.Value<exit.ElapsedMs||now.Value.Value>=360000||
                manifest!=policy.Digest||rows.Count is 0 or >64)throw new InvalidOperationException();
            foreach(var producer in Enum.GetValues<PeerRole>())
            {
                ulong sequence=1;long elapsed=-1;bool finalized=false;
                foreach(var row in rows.Where(r=>r.Producer==producer))
                {
                    if(row.ElapsedMs<elapsed||row.ElapsedMs>now.Value.Value||
                        !GuardianReceipts.ValidateSchema(policy,original.Identity,producer,manifest,new(policy.RunId,producer,true,true,true,true),row,sequence,finalized))throw new InvalidOperationException();
                    sequence++;elapsed=row.ElapsedMs;finalized=row.Evidence.Finalized;
                }
                if(!finalized)throw new InvalidOperationException();
            }
            if(rows.Any(r=>!Enum.IsDefined(r.Producer)||r.Outcome!="COMPLETED"))throw new InvalidOperationException();
            ReceiptRow? One(string evt)=>rows.SingleOrDefault(r=>r.Event==evt);
            var exitRow=One("EXIT");
            if(exitRow is null||exitRow.ElapsedMs!=exit.ElapsedMs||exitRow.Evidence.ExitCode!=exit.ExitCode)throw new InvalidOperationException();
            var claim=One("CLAIM");var start=One("SEND_STARTED");var sent=One("SEND_COMPLETE");var accepted=One("ACCEPTED");var invoked=One("INVOKED");
            var requested=rows.Where(r=>r.Evidence.RequestReason is not null).Select(r=>r.Evidence.RequestReason).Distinct().ToArray();
            if(requested.Length>1)throw new InvalidOperationException();
            var early=claim is null||requested.SingleOrDefault()!=CloseReason.Deadline;
            var evidence=new CloseEvidence(claim?.ElapsedMs,start?.ElapsedMs,sent?.ElapsedMs,accepted?.ElapsedMs,invoked?.ElapsedMs,
                exit.ElapsedMs,true,true,true,true,early);
            return new(AdapterStatus.Success,new(this,exit,GuardianVerdict.Evaluate(evidence)),"");
        }
        catch{return new(AdapterStatus.Rejected,null,"CorrelationRejected");}
    }
    public async ValueTask<AdapterResult<OriginalExitProof>> ObserveAsync(CancellationToken ct)
    {
        if(Interlocked.Exchange(ref busy,1)!=0)return new(AdapterStatus.Rejected,null,"ExitBusy");
        try
        {
            var start=clock.ElapsedMs();
            if(ct.IsCancellationRequested||start.Status!=AdapterStatus.Success||start.Value is null||start.Value.Value<last||start.Value.Value>=360000)return new(AdapterStatus.Unknown,null,"ExitDeadline");
            last=start.Value.Value;
            using var held=original.Hold();
            var facts=await reader.ReadAsync(original.Resource,ct).ConfigureAwait(false);
            var end=clock.ElapsedMs();
            if(ct.IsCancellationRequested||end.Status!=AdapterStatus.Success||end.Value is null||end.Value.Value<last||end.Value.Value>=360000||
                facts.Pid!=original.Identity.Pid||facts.Creation!=original.Identity.CreationFileTimeUtc||facts.WaitResult!=0||
                !facts.NativeExitSucceeded||facts.NativeExitCode!=0||facts.NativeExitFileTime<facts.Creation||
                !facts.ManagedWaitSignaled||!facts.ManagedHasExited||facts.ManagedExitCode!=facts.NativeExitCode||
                facts.ManagedExitFileTime!=facts.NativeExitFileTime)return new(AdapterStatus.Unknown,null,"ExitNotProved");
            last=end.Value.Value;
            return new(AdapterStatus.Success,new(this,policy,original,last,facts.NativeExitCode),"");
        }
        catch{return new(AdapterStatus.Unknown,null,"ExitObservationFailed");}
        finally{Volatile.Write(ref busy,0);}
    }
}
