namespace Talenro.Observation.CloseGuardian;
public sealed class GuardianHost(GuardianEffectRunner? runner)
{
    private int started;
    public Task<AdapterStatus> RunAsync(CancellationToken ct)=>
        Interlocked.Exchange(ref started,1)!=0||runner is null?Task.FromResult(AdapterStatus.Rejected):runner.RunAsync(ct);
}
