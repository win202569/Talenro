namespace Talenro.Observation.CloseGuardian;

public enum AdapterStatus { Pending, Success, Rejected, TimedOut, Unknown, Failed }
public sealed record AdapterResult<T>(AdapterStatus Status, T? Value, string ErrorCode) where T : class
{
    // Per-operation settlement evidence, never authorization to retry or perform an effect.
    public Task<PortSettlement>? Settlement { get; init; }
}
public sealed record PortSettlement(bool Submitted,bool OperationEnded,bool WaiterEnded,bool CancellationEnded,bool CleanupSucceeded,string ErrorCode,long? CompletedMs=null)
{
    public bool AllSettled=>OperationEnded && WaiterEnded && CancellationEnded && CleanupSucceeded;
    public bool WithinObservationCap=>AllSettled && CompletedMs is >=0 and <360000;
}
public enum PeerRole { Coordinator, Guardian, Application }
// A reference box distinguishes absent evidence from a valid scalar zero.
public sealed record AdapterValue<T>(T Value) where T : struct
{
    public override string ToString() => "AdapterValue [private scalar data]";
}

// Pure authenticated data, not a native handle or permission to act on a process.
public sealed record ControlEnvelopeV2(FrameDirection Direction, FrameKind Kind, GuardianPolicy Policy,
    ulong Sequence, ProcessIdentity Coordinator, ProcessIdentity Guardian, ProcessIdentity App,
    ulong RecipientAppHandle, long DeadlineMs, CloseReason Reason)
{
    public override string ToString() => "ControlEnvelopeV2 [private authenticated data]";
}

public sealed class BoundSession
{
    internal BoundSession(GuardianPolicy policy, ProcessIdentity guardian, ProcessIdentity app,
        string guardianChallenge, string appChallenge, ulong nextSend, ulong nextReceive, long completedMs)
    { Policy=policy; Guardian=guardian; App=app; GuardianChallenge=guardianChallenge;
      AppChallenge=appChallenge; NextSend=nextSend; NextReceive=nextReceive; CompletedMs=completedMs; }
    public long CompletedMs { get; }
    public GuardianPolicy Policy { get; }
    public ProcessIdentity Guardian { get; }
    public ProcessIdentity App { get; }
    public string GuardianChallenge { get; }
    public string AppChallenge { get; }
    public ulong NextSend { get; }
    public ulong NextReceive { get; }
    public override string ToString() => "BoundSession [private authenticated data]";
}
