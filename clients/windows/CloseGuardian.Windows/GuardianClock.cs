namespace Talenro.Observation.CloseGuardian;

public interface ICounterSource { (long Ticks,long Frequency) Read(); }
public interface IGuardianClock { AdapterResult<AdapterValue<long>> ElapsedMs(); }
public interface IDeadlineWaiter { Task WaitUntilAsync(long deadlineMs,CancellationToken ct); }
public sealed class GuardianClock(long origin,long frequency,ICounterSource source):IGuardianClock
{
    private readonly object gate=new();
    private long lastTicks=-1;
    private bool failed;
    public AdapterResult<AdapterValue<long>> ElapsedMs()
    {
        lock(gate)
        {
            try
            {
                var sample=source.Read();
                if(failed || origin<=0 || frequency<=0 || sample.Frequency!=frequency ||
                    sample.Ticks<origin || sample.Ticks<lastTicks) throw new InvalidOperationException();
                var elapsed=((Int128)sample.Ticks-origin)*1000/frequency;
                if(elapsed>long.MaxValue) throw new OverflowException();
                lastTicks=sample.Ticks;
                return new(AdapterStatus.Success,new((long)elapsed),"");
            }
            catch { failed=true; return new(AdapterStatus.Failed,null,"ClockInvalid"); }
        }
    }
}
