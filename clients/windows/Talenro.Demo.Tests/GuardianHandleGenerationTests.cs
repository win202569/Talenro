using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;

public class GuardianHandleGenerationTests
{
    // A test-only recipient table. Numeric values can be reused; ownership cannot.
    private sealed class Table:IAdoptionGateway
    {
        private sealed record Ticket(Table Issuer,ulong Value,long Generation,ProcessIdentity Identity);
        private sealed class Entry(long generation,GuardianPeerIdentityTests.Resource resource,ProcessIdentity identity)
        { public long Generation=generation; public GuardianPeerIdentityTests.Resource Resource=resource; public ProcessIdentity Identity=identity; public bool Claimed; }
        private readonly Dictionary<ulong,Entry> entries=[];
        private long generation;
        public int Adoptions;
        public object Issue(ulong value,GuardianPeerIdentityTests.Resource resource,ProcessIdentity identity)
        { var entry=new Entry(++generation,resource,identity); entries.Add(value,entry); return new Ticket(this,value,entry.Generation,identity); }
        public void Replace(ulong value,GuardianPeerIdentityTests.Resource resource,ProcessIdentity identity)
        { entries[value].Resource.Dispose(); entries[value]=new(++generation,resource,identity); }
        public AdapterResult<ProcessLease> AdoptOriginal(ulong value,object assignment,ProcessIdentity expected)
        {
            Adoptions++;
            if(assignment is not Ticket t || !ReferenceEquals(t.Issuer,this) || t.Value!=value || !entries.TryGetValue(value,out var entry) ||
                entry.Generation!=t.Generation || entry.Claimed || t.Identity!=expected || entry.Identity!=expected)
                return new(AdapterStatus.Rejected,null,"AssignmentMismatch");
            entry.Claimed=true;
            return new(AdapterStatus.Success,new(new Owned(this,value,entry),entry.Identity),"");
        }
        private sealed class Owned(Table table,ulong value,Entry original):IProcessResource
        {
            private bool released;
            public ProcessFacts Inspect()=>original.Resource.Inspect();
            public AdapterResult<AdapterValue<ulong>> DuplicateTo(IProcessResource recipient,TransferOptions options)=>throw new InvalidOperationException();
            public void Dispose()
            {
                if(released)return; released=true;
                if(table.entries.TryGetValue(value,out var current) && ReferenceEquals(current,original))
                { table.entries.Remove(value); original.Resource.Dispose(); }
            }
        }
    }
    [Fact] public void OriginalGenerationAdoptsExactlyOnceAndOwnsItsRelease()
    {
        var table=new Table(); var original=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(GuardianPeerIdentityTests.App));
        var ticket=table.Issue(42,original,GuardianPeerIdentityTests.App);
        var adapter=new HandleAdoption(table,GuardianPeerIdentityTests.Policy,ticket,GuardianPeerIdentityTests.App);
        var result=adapter.AdoptOnce(42); Assert.Equal(AdapterStatus.Success,result.Status);
        Assert.Null(adapter.AdoptOnce(42).Value); Assert.Equal(1,table.Adoptions);
        result.Value!.Dispose(); result.Value.Dispose(); Assert.Equal(1,original.Disposals);
    }
    [Fact] public void ForeignGenuineTicketCannotAdoptCollidingRecipientEntry()
    {
        var a=new Table(); var b=new Table(); var identity=GuardianPeerIdentityTests.App;
        var ra=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(identity));
        var rb=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(identity));
        var ta=a.Issue(42,ra,identity); var tb=b.Issue(42,rb,identity);
        var foreign=new HandleAdoption(b,GuardianPeerIdentityTests.Policy,ta,identity).AdoptOnce(42);
        Assert.Null(foreign.Value); Assert.Equal(0,ra.Disposals); Assert.Equal(0,rb.Disposals);
        using var own=new HandleAdoption(b,GuardianPeerIdentityTests.Policy,tb,identity).AdoptOnce(42).Value;
        Assert.NotNull(own);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void ReusedNumberNeverDisposesReplacementGeneration(bool adoptedBeforeReuse)
    {
        var table=new Table(); var identity=GuardianPeerIdentityTests.App;
        var original=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(identity));
        var replacement=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(identity));
        var ticket=table.Issue(42,original,identity); var adapter=new HandleAdoption(table,GuardianPeerIdentityTests.Policy,ticket,identity);
        var old=adoptedBeforeReuse?adapter.AdoptOnce(42).Value:null;
        table.Replace(42,replacement,identity); // Even identical process facts do not restore ownership.
        if(adoptedBeforeReuse)old!.Dispose(); else Assert.Null(adapter.AdoptOnce(42).Value);
        Assert.Equal(1,original.Disposals); Assert.Equal(0,replacement.Disposals);
    }
    [Theory][InlineData("value")][InlineData("ticket")][InlineData("identity")]
    public void AssignmentArgumentsCannotBeSubstituted(string fault)
    {
        var table=new Table(); var identity=GuardianPeerIdentityTests.App;
        var original=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(identity));
        var ticket=table.Issue(42,original,identity);
        var adapter=new HandleAdoption(table,GuardianPeerIdentityTests.Policy,fault=="ticket"?new object():ticket,
            fault=="identity"?identity with {CreationFileTimeUtc=identity.CreationFileTimeUtc+1}:identity);
        Assert.Null(adapter.AdoptOnce(fault=="value"?43UL:42UL).Value); Assert.Equal(0,original.Disposals);
    }
}
