using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianClockTests
{
    internal sealed class Counter:ICounterSource
    { public long Ticks=5001000,Frequency=10000000; public (long,long) Read()=>(Ticks,Frequency); }
    [Fact] public void LaunchLatencyIsNotResetAndScalarZeroIsNotMissing()
    {
        var counter=new Counter(); var clock=new GuardianClock(1000,10000000,counter);
        Assert.Equal(500,clock.ElapsedMs().Value!.Value);
        var zero=new GuardianClock(5001000,10000000,counter).ElapsedMs();
        Assert.Equal(AdapterStatus.Success,zero.Status); Assert.NotNull(zero.Value); Assert.Equal(0,zero.Value.Value);
    }
    [Theory][InlineData("backward")][InlineData("frequency")][InlineData("negative")][InlineData("overflow")]
    public void ClockFailureIsSticky(string fault)
    {
        var counter=new Counter(); var clock=new GuardianClock(1000,10000000,counter);
        Assert.NotNull(clock.ElapsedMs().Value);
        if(fault=="backward") counter.Ticks--;
        if(fault=="frequency") counter.Frequency++;
        if(fault=="negative") counter.Ticks=-1;
        if(fault=="overflow") { counter=new Counter {Ticks=long.MaxValue,Frequency=1}; clock=new GuardianClock(1,1,counter); }
        Assert.Null(clock.ElapsedMs().Value); counter.Ticks=6001000; counter.Frequency=10000000;
        Assert.Null(clock.ElapsedMs().Value);
    }
}
