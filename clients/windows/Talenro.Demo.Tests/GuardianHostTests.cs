using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianHostTests
{
    [Fact] public async Task MissingProductionCompositionFailsClosed()
    {Assert.Equal(AdapterStatus.Rejected,await new GuardianHost(null).RunAsync(default));}
    [Fact] public async Task HostDelegatesOnceWithoutLaunchPort()
    {
        var f=new GuardianEffectRunnerTests.Fixture();var host=new GuardianHost(f.Runner);
        var run=host.RunAsync(default);Assert.Equal(AdapterStatus.Rejected,await host.RunAsync(default));
        await f.Finish(run);
    }
}
