using Talenro.Observation.CloseGuardian;
namespace Talenro.Demo.Tests;

// Portable synthetic backend for the PowerShell tests. Never linked to helper/App.
public sealed class GuardianCoordinatorHarness
{
    public GuardianControlSession Control {get;}=GuardianHandshakeTests.Control(PeerRole.Coordinator);
    public GuardianFrame Frame=>GuardianProtocolTests.Frame();
    private GuardianTransportTests.Time ClockInternal {get;}=new(){Now=500};
    public CoordinatorOriginalExit ExitObserver {get;}
    public ProcessLease Original {get;}
    public long Now {get=>ClockInternal.Now;set=>ClockInternal.Now=value;}
    public GuardianCoordinatorHarness()
    {
        Original=new(new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(Frame.App)),Frame.App);
        ExitObserver=new(Frame.Policy,Original,ClockInternal,new Reader(Frame.App));
    }
    private sealed class Reader(ProcessIdentity app):IOriginalExitReader
    {public ValueTask<OriginalExitFacts> ReadAsync(IProcessResource original,CancellationToken ct)=>ValueTask.FromResult(new OriginalExitFacts(app.Pid,app.CreationFileTimeUtc,0,true,0,app.CreationFileTimeUtc+100,true,true,0,app.CreationFileTimeUtc+100));}
    public Task<byte[]> Ready()=>Task.FromResult(GuardianHandshakeTests.CW(GuardianControlProtocolTests.Ready));
    public sealed record Assignment(byte[] Frame,long CompletedMs,bool FullFrame);
    public Task<Assignment> Assign()
    {var result=Control.PrepareSend(GuardianControlProtocolTests.Assigned,Now);return Task.FromResult(new Assignment(result.Value!,Now,true));}
    public Task<byte[]> Bound(int sequence)=>Task.FromResult(GuardianHandshakeTests.CW(GuardianHandshakeTests.Ack((ulong)sequence)));
    public Task<AdapterResult<OriginalExitProof>> Exit()=>ExitObserver.ObserveAsync(default).AsTask();
    public CoordinatorFinalProof? Finish(OriginalExitProof exit)
    {
        var rows=new List<ReceiptRow>();
        foreach(var producer in Enum.GetValues<PeerRole>())
        {
            rows.Add(new(Frame.Policy.RunId,Frame.Policy.Digest,producer,1,"CONTEXT",500,"COMPLETED",new(Frame.App,GuardianHandshakeTests.Evidence(Frame.App),Frame.Policy.T0Ticks,Frame.Policy.Frequency,null,null,null,Frame.Policy.Digest,null,false)));
            ulong sequence=2;
            if(producer==PeerRole.Coordinator)rows.Add(new(Frame.Policy.RunId,Frame.Policy.Digest,producer,sequence++,"EXIT",exit.ElapsedMs,"COMPLETED",new(Frame.App,GuardianHandshakeTests.Evidence(Frame.App) with {Alive=false},null,null,null,0,true,null,null,false)));
            rows.Add(new(Frame.Policy.RunId,Frame.Policy.Digest,producer,sequence,"FINAL",exit.ElapsedMs,"COMPLETED",new(Frame.App,null,null,null,null,null,null,Frame.Policy.Digest,null,true)));
        }
        return ExitObserver.FinalizeEvidence(exit,rows,Frame.Policy.Digest).Value;
    }
}
