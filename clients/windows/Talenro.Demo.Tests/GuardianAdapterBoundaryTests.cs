using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianAdapterBoundaryTests
{
    [Fact] public void ControlProgressDoesNotLeakNumericHandleThroughNestedResult()
    {
        var result=new AdapterResult<ControlProgress>(AdapterStatus.Success,new(ControlIntent.AdoptHandle,987654321),"");
        Assert.DoesNotContain("987654321",result.ToString());
    }
}
