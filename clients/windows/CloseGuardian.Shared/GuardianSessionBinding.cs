namespace Talenro.Observation.CloseGuardian;

// Role-local capability identity. No coordinator launch or exit-proof API.
public sealed class GuardianSessionBinding
{
    private int revoked;
    internal GuardianSessionBinding(GuardianPolicy policy,ProcessIdentity guardian,ProcessIdentity app)
    {Policy=policy;Guardian=guardian;App=app;}
    public GuardianPolicy Policy {get;}
    public ProcessIdentity Guardian {get;}
    public ProcessIdentity App {get;}
    internal bool Active=>Volatile.Read(ref revoked)==0;
    internal void Revoke()=>Interlocked.Exchange(ref revoked,1);
    public override string ToString()=>"GuardianSessionBinding [private session]";
}
