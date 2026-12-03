using System.Security.Cryptography;
namespace Talenro.Observation.CloseGuardian;

public enum OperationKind { Effect, Evidence }
public enum RetirementPart { Operation, Waiter, Cancellation, Cleanup }
public sealed class RetirementProof
{
    internal RetirementProof(OperationContext context,bool quiescent,bool cleanup,long? at){Context=context;Quiescent=quiescent;CleanupSucceeded=cleanup;CompletedMs=at;}
    internal OperationContext Context{get;} public bool Quiescent{get;} public bool CleanupSucceeded{get;} public long? CompletedMs{get;}
    public bool WithinObservationCap=>Quiescent&&CleanupSucceeded&&CompletedMs is >=0 and <360000;
}
public sealed record RetirementSummary(bool Quiescent,bool CleanupSucceeded,long? CompletedMs)
{public bool WithinObservationCap=>Quiescent&&CleanupSucceeded&&CompletedMs is >=0 and <360000;}
public sealed class OwnedResource
{
    internal OwnedResource(OperationRegistry registry,object identity,Func<Task> release){Registry=registry;Identity=identity;Release=release;}
    internal OperationRegistry Registry{get;} internal object Identity{get;} internal Func<Task> Release{get;}
}
public sealed class ResourceUseSet
{
    internal ResourceUseSet(OperationRegistry registry,OwnedResource[] resources){Registry=registry;Resources=resources.ToArray();}
    internal OperationRegistry Registry{get;} internal OwnedResource[] Resources{get;}
}

public sealed class OperationContext
{
    private readonly object gate=new();private readonly CancellationTokenSource cancellation=new();
    private readonly List<(Task Task,RetirementPart Part)> tracked=[];
    private bool sealedRegistration;private Task? cancellationTask;private int registeredPorts;
    internal bool HasRegisteredPort{get{lock(gate)return registeredPorts>0;}}
    private readonly ResourceUseSet uses;
    internal OperationContext(OperationRegistry registry,long id,long deadline,ResourceUseSet uses){Registry=registry;Id=id;DeadlineMs=deadline;this.uses=uses;}
    internal OperationRegistry Registry{get;} public long Id{get;} public long DeadlineMs{get;}
    public CancellationToken CancellationToken=>cancellation.Token;
    public IGuardianClock Clock=>Registry.Clock;
    public void ReportUnregisteredChild()=>Registry.Fail(true);
    internal void RequireResources(params object[] values)
    {
        if(values.Any(value=>!uses.Resources.Any(r=>ReferenceEquals(r.Identity,value))))
        {Registry.Fail();throw new InvalidOperationException("UnregisteredResourceUse");}
    }
    internal TaskCompletionSource RegisterPort(IGuardianClock clock,long deadline,CancellationToken token)
    {
        if(!ReferenceEquals(clock,Clock)||deadline>DeadlineMs||token!=CancellationToken||token.IsCancellationRequested)
        { Registry.Fail();throw new InvalidOperationException("PortOwnerRejected"); }
        var joined=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock(gate){Track(joined.Task,RetirementPart.Cleanup);registeredPorts++;}return joined;
    }
    public void Track(Task task,RetirementPart part)
    {
        lock(gate){if(sealedRegistration||task is null||!Enum.IsDefined(part)||tracked.Count>=64){Registry.Fail(true);throw new InvalidOperationException("OperationRegistrationRejected");}tracked.Add((task,part));}
    }
    // Registers a join BEFORE invoking a child. A faulted public result cannot erase it.
    internal Task StartChild(Func<Task> action,RetirementPart part)
    {
        var joined=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);Track(joined.Task,part);
        async Task Run(){try{await action().ConfigureAwait(false);joined.TrySetResult();}catch(Exception e){joined.TrySetException(e);}}
        _=Run();return joined.Task;
    }
    internal void Seal(){lock(gate)sealedRegistration=true;}
    internal Task RequestCancellation(){lock(gate)return cancellationTask??=cancellation.CancelAsync();}
    internal async Task<RetirementProof> Retire()
    {
        bool cleanup=true;var cancel=RequestCancellation();(Task Task,RetirementPart Part)[] tasks;lock(gate)tasks=tracked.ToArray();
        foreach(var item in tasks){try{await item.Task.ConfigureAwait(false);}catch{if(item.Part!=RetirementPart.Operation)cleanup=false;}}
        try{await cancel.ConfigureAwait(false);}catch{cleanup=false;}
        cancellation.Dispose();return new(this,!Registry.Unproved,cleanup,Registry.Sample());
    }
}
internal interface IRegisteredOperation {Task<RetirementProof> Retirement{get;} void Stop();}
public sealed class OwnedOperation<T>:IRegisteredOperation where T:class
{
    private readonly OperationContext context;private readonly OperationKind kind;
    private readonly TaskCompletionSource<AdapterResult<T>> result=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<RetirementProof> retired=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int submitted;
    internal OwnedOperation(OperationContext context,OperationKind kind){this.context=context;this.kind=kind;}
    public Task<AdapterResult<T>> Result=>result.Task;public Task<RetirementProof> Retired=>retired.Task;
    Task<RetirementProof> IRegisteredOperation.Retirement=>Retired;
    public Task RequestCancellation()=>context.RequestCancellation();
    internal void Start(Func<OperationContext,Task<AdapterResult<T>>> submit)
    {
        if(Interlocked.Exchange(ref submitted,1)!=0){context.Registry.Fail();throw new InvalidOperationException("OperationAlreadySubmitted");}
        Task<AdapterResult<T>> raw;
        try{raw=context.Registry.CanSubmit(kind,context.DeadlineMs)?submit(context):Task.FromResult(new AdapterResult<T>(AdapterStatus.Rejected,null,"OperationStartBlocked"));
            if(raw is null)throw new InvalidOperationException("MissingOperationTask");}
        catch(Exception e){raw=Task.FromException<AdapterResult<T>>(e);}
        _=Observe(raw);
    }
    private async Task Observe(Task<AdapterResult<T>> raw)
    {
        AdapterResult<T>? value=null;Exception? error=null;
        try{value=await raw.ConfigureAwait(false);if(value is null)throw new InvalidOperationException("MissingOperationResult");}catch(Exception e){error=e;}
        if(value?.Settlement is not null&&!context.HasRegisteredPort)context.ReportUnregisteredChild();
        context.Seal();context.Registry.Completed(context.Id);
        if(error is not null)result.TrySetException(error);
        else result.TrySetResult(context.Registry.CanPublish(kind,context.DeadlineMs)&&!context.CancellationToken.IsCancellationRequested?value!:new(AdapterStatus.Unknown,null,"OperationAuthorityExpired"));
        var proof=await context.Retire().ConfigureAwait(false);context.Registry.Retired(this,proof);retired.TrySetResult(proof);
    }
    void IRegisteredOperation.Stop()
    {
        _=RequestCancellation();
        if(Interlocked.CompareExchange(ref submitted,1,0)==0)_=Observe(Task.FromResult(new AdapterResult<T>(AdapterStatus.Rejected,null,"OperationNeverSubmitted")));
    }
}
public sealed class OperationRegistration<T> where T:class
{
    private readonly OwnedOperation<T> operation;
    internal OperationRegistration(OwnedOperation<T> operation){this.operation=operation;}
    public OwnedOperation<T> Submit(Func<OperationContext,Task<AdapterResult<T>>> submit){operation.Start(submit);return operation;}
}

public sealed class OperationRegistry
{
    private readonly object gate=new(),invocation;private readonly HashSet<object> owned=new(ReferenceEqualityComparer.Instance);
    private readonly List<OwnedResource> resources=[];private readonly HashSet<IRegisteredOperation> active=[];
    private readonly Queue<long> completions=[];private long next,last=-1;private bool revoked,frozen,sealedAll,failed,unproved,cleanup=true;
    private readonly TaskCompletionSource<RetirementSummary> resourcesSettled=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task<RetirementSummary>? retirement;
    internal OperationRegistry(object invocation,IGuardianClock clock){this.invocation=invocation??throw new ArgumentNullException(nameof(invocation));Clock=clock??throw new ArgumentNullException(nameof(clock));}
    internal IGuardianClock Clock{get;} internal bool Unproved{get{lock(gate)return unproved;}}
    public Task<RetirementSummary> ResourcesSettled=>resourcesSettled.Task;
    public bool EffectsAllowed{get{lock(gate)return !revoked&&!frozen&&!sealedAll&&!failed&&Sample() is >=0 and <300000;}}
    internal long? Sample()
    {
        lock(gate){try{var r=Clock.ElapsedMs();if(r.Status!=AdapterStatus.Success||r.Value is null||r.Value.Value<0||r.Value.Value<last)throw new InvalidOperationException();return last=r.Value.Value;}catch{failed=true;revoked=true;return null;}}
    }
    internal void Fail(bool missingProof=false){lock(gate){failed=true;revoked=true;unproved|=missingProof;}}
    internal bool CanSubmit(OperationKind kind,long deadline){lock(gate)return !failed&&!revoked&&!sealedAll&&!(kind==OperationKind.Effect&&frozen)&&Sample() is long n&&n<deadline;}
    internal bool CanPublish(OperationKind kind,long deadline){lock(gate)return !failed&&!revoked&&Sample() is long n&&n<deadline;}
    public void FreezeEffects(){lock(gate)frozen=true;}
    public void Revoke(){IRegisteredOperation[] list;lock(gate){revoked=true;list=active.ToArray();}foreach(var op in list)op.Stop();}
    private OwnedResource Add(object value,Func<Func<Task>> acquire)
    {
        lock(gate){if(sealedAll||failed||revoked||!owned.Add(value)){Fail();throw new InvalidOperationException("ResourceRejected");}
            try{var r=new OwnedResource(this,value,acquire());resources.Add(r);return r;}catch{Fail(true);throw;}}
    }
    public OwnedResource Own(ProcessLease lease)=>Add(lease,()=>{var hold=lease.Hold();return async()=>{lease.Dispose();hold.Dispose();await lease.Settled.ConfigureAwait(false);};});
    public OwnedResource Own(PipeLease lease)=>Add(lease,()=>{var hold=lease.Hold();return async()=>{lease.Dispose();hold.Dispose();await lease.Settled.ConfigureAwait(false);};});
    public OwnedResource OwnSecret(byte[] bytes)=>Add(bytes,()=>()=>{CryptographicOperations.ZeroMemory(bytes);return Task.CompletedTask;});
    internal OwnedResource OwnLifetime(object identity,Action release)=>Add(identity,()=>()=>{release();return Task.CompletedTask;});
    public ResourceUseSet Use(params OwnedResource[] values)=>new(this,values);
    public OperationRegistration<T> Register<T>(OperationKind kind,ResourceUseSet uses,long deadlineMs) where T:class
    {
        lock(gate){
            if(!Enum.IsDefined(kind)||deadlineMs is <=0 or >360000||(kind==OperationKind.Effect&&deadlineMs>300000)||!CanSubmit(kind,deadlineMs)||active.Count>=64||uses is null||
                !ReferenceEquals(uses.Registry,this)||uses.Resources.Distinct().Count()!=uses.Resources.Length||
                uses.Resources.Any(r=>r is null||!ReferenceEquals(r.Registry,this)||!resources.Contains(r))){Fail();throw new InvalidOperationException("OperationRegistrationRejected");}
            var op=new OwnedOperation<T>(new(this,++next,deadlineMs,uses),kind);active.Add(op);return new(op);
        }
    }
    internal void Completed(long id){lock(gate){if(completions.Count>=64){Fail();return;}completions.Enqueue(id);}}
    internal void Retired(IRegisteredOperation op,RetirementProof proof){lock(gate){cleanup&=proof.CleanupSucceeded;unproved|=!proof.Quiescent;active.Remove(op);}}
    public bool TryTakeCompletion(out long id){lock(gate){if(completions.Count==0){id=0;return false;}id=completions.Dequeue();return true;}}
    public bool Owns(RetirementProof proof){lock(gate)return proof is not null&&!failed&&!unproved&&ReferenceEquals(proof.Context.Registry,this);}
    public Task<RetirementSummary> RetireAsync()
    {
        lock(gate){if(retirement is not null)return retirement;sealedAll=true;revoked=true;retirement=resourcesSettled.Task;_ = RetireCore(active.ToArray());return retirement;}
    }
    private async Task RetireCore(IRegisteredOperation[] operations)
    {
        foreach(var op in operations)op.Stop();
        foreach(var op in operations){try{await op.Retirement.ConfigureAwait(false);}catch{Fail(true);}}
        bool safe;lock(gate)safe=!unproved;
        if(safe)foreach(var r in resources){try{await r.Release().ConfigureAwait(false);}catch{lock(gate)cleanup=false;}}
        var at=Sample();bool clean;lock(gate)clean=cleanup&&!failed&&safe;
        resourcesSettled.TrySetResult(new(safe,clean,at));
    }
}
