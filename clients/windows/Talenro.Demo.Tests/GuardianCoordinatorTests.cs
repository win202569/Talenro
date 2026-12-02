using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianCoordinatorTests
{
    [Theory][InlineData(false)][InlineData(true)]
    public async Task OriginalExitRequiresSameRetainedResourceAndCompleteAgreement(bool bad)
    {
        var f=GuardianProtocolTests.Frame();var resource=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(f.App));
        var lease=new ProcessLease(resource,f.App);var time=new GuardianTransportTests.Time{Now=359999};
        var reader=new ExitReader(resource,f.App,bad);var observer=new CoordinatorOriginalExit(f.Policy,lease,time,reader);
        var result=await observer.ObserveAsync(default);
        Assert.Equal(!bad,result.Value is not null);
        if(result.Value is not null){Assert.True(observer.Owns(result.Value));Assert.False(new CoordinatorOriginalExit(f.Policy,lease,time,reader).Owns(result.Value));}
        if(result.Value is not null)Assert.Null(observer.FinalizeEvidence(result.Value,Array.Empty<ReceiptRow>(),f.Policy.Digest).Value);
        time.Now=360000;Assert.Null((await observer.ObserveAsync(default)).Value);
    }
    private sealed class ExitReader(IProcessResource original,ProcessIdentity app,bool bad):IOriginalExitReader
    {
        public ValueTask<OriginalExitFacts> ReadAsync(IProcessResource retained,CancellationToken ct)
        {Assert.Same(original,retained);return ValueTask.FromResult(new OriginalExitFacts(app.Pid,app.CreationFileTimeUtc,bad?258U:0U,true,0,app.CreationFileTimeUtc+100,true,true,0,app.CreationFileTimeUtc+100));}
    }
}
