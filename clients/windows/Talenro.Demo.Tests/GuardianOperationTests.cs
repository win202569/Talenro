using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianOperationTests
{
    internal sealed class Clock:IGuardianClock {public long Now;public AdapterResult<AdapterValue<long>> ElapsedMs()=>new(AdapterStatus.Success,new(Now),"");}
    private static TaskCompletionSource Signal()=>new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static Task<AdapterResult<string>> Good()=>Task.FromResult(new AdapterResult<string>(AdapterStatus.Success,"value",""));
    [Fact] public async Task PublicFaultDoesNotRetireCancellationCallback()
    {
        var clock=new Clock();var registry=new OperationRegistry(new object(),clock);
        var resource=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(GuardianPeerIdentityTests.App));
        var lease=new ProcessLease(resource,GuardianPeerIdentityTests.App);var owned=registry.Own(lease);
        using var release=new ManualResetEventSlim();var entered=Signal();
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(owned),300000).Submit(ctx=>{
            ctx.CancellationToken.Register(()=>{entered.TrySetResult();if(!release.Wait(TimeSpan.FromSeconds(5)))throw new TimeoutException();});
            return Task.FromException<AdapterResult<string>>(new InvalidOperationException("fake public failure"));
        });
        try{
            await Assert.ThrowsAsync<InvalidOperationException>(()=>op.Result);await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            clock.Now=360000;registry.Revoke();var retiring=registry.RetireAsync();
            Assert.False(op.Retired.IsCompleted);Assert.False(retiring.IsCompleted);Assert.Equal(0,resource.Disposals);
        }finally{release.Set();await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.Equal(1,resource.Disposals);Assert.False((await op.Retired).WithinObservationCap);
    }
    [Fact] public async Task InUseKeyNotZeroedBeforeRetirement()
    {
        var clock=new Clock();var registry=new OperationRegistry(new object(),clock);var key=Enumerable.Repeat((byte)7,32).ToArray();
        var owned=registry.OwnSecret(key);var release=Signal();
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(owned),300000).Submit(ctx=>{ctx.Track(release.Task,RetirementPart.Operation);return Good();});
        await op.Result;var retirement=registry.RetireAsync();
        try{Assert.False(retirement.IsCompleted);Assert.All(key,b=>Assert.Equal(7,b));}
        finally{release.TrySetResult();await retirement.WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.All(key,b=>Assert.Equal(0,b));
    }
    [Fact] public async Task DuplicateCancelJoinsSameTask()
    {
        var registry=new OperationRegistry(new object(),new Clock());using var release=new ManualResetEventSlim();var entered=Signal();
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(ctx=>{
            ctx.CancellationToken.Register(()=>{entered.TrySetResult();if(!release.Wait(TimeSpan.FromSeconds(5)))throw new TimeoutException();});return Good();});
        try{await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));Assert.Same(op.RequestCancellation(),op.RequestCancellation());Assert.False(op.Retired.IsCompleted);}
        finally{release.Set();await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
    }
    [Fact] public async Task ForeignRetirementAndResourceTicketsRejected()
    {
        var first=new OperationRegistry(new object(),new Clock());var second=new OperationRegistry(new object(),new Clock());
        var secret=first.OwnSecret(new byte[32]);
        Assert.Throws<InvalidOperationException>(()=>second.Register<string>(OperationKind.Effect,first.Use(secret),300000));
        var op=first.Register<string>(OperationKind.Effect,first.Use(secret),300000).Submit(_=>Good());
        var proof=await op.Retired.WaitAsync(TimeSpan.FromSeconds(5));Assert.True(first.Owns(proof));Assert.False(second.Owns(proof));
        await first.RetireAsync();await second.RetireAsync();
    }
    [Fact] public async Task NoDefaultCompletedResourcesAndPhasesCannotReopen()
    {
        var registry=new OperationRegistry(new object(),new Clock());registry.OwnSecret(new byte[32]);
        Assert.False(registry.ResourcesSettled.IsCompleted);registry.FreezeEffects();
        Assert.Throws<InvalidOperationException>(()=>registry.Register<string>(OperationKind.Effect,registry.Use(),300000));
        // Rejected registration fails closed; a fresh registry demonstrates evidence phase.
        await registry.RetireAsync();var evidence=new OperationRegistry(new object(),new Clock());evidence.FreezeEffects();
        var op=evidence.Register<string>(OperationKind.Evidence,evidence.Use(),360000).Submit(_=>Good());await op.Result;
        await evidence.RetireAsync();Assert.Throws<InvalidOperationException>(()=>evidence.Register<string>(OperationKind.Evidence,evidence.Use(),360000));
    }
    [Fact] public async Task OutstandingCapacityFailsClosedWithoutDroppingCleanup()
    {
        var registry=new OperationRegistry(new object(),new Clock());var pending=new TaskCompletionSource<AdapterResult<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ops=Enumerable.Range(0,64).Select(_=>registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(_=>pending.Task)).ToArray();
        try{Assert.Throws<InvalidOperationException>(()=>registry.Register<string>(OperationKind.Effect,registry.Use(),300000));Assert.False(registry.EffectsAllowed);}
        finally{pending.TrySetResult(new(AdapterStatus.Success,"done",""));await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.All(ops,op=>Assert.True(op.Retired.IsCompleted));
    }
    [Fact] public async Task CompletionQueueOverflowRevokesAuthority()
    {
        var registry=new OperationRegistry(new object(),new Clock());
        for(int i=0;i<65;i++){var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(_=>Good());await op.Retired;}
        Assert.False(registry.EffectsAllowed);int count=0;while(registry.TryTakeCompletion(out _))count++;Assert.Equal(64,count);
        Assert.False((await registry.RetireAsync()).CleanupSucceeded);
    }
    [Fact] public async Task DeadlineBeforeSubmitNeverInvokesDelegate()
    {
        var clock=new Clock();var registry=new OperationRegistry(new object(),clock);var registered=registry.Register<string>(OperationKind.Effect,registry.Use(),300000);clock.Now=300000;int calls=0;
        var op=registered.Submit(_=>{calls++;return Good();});Assert.NotEqual(AdapterStatus.Success,(await op.Result).Status);Assert.Equal(0,calls);
        Assert.Throws<InvalidOperationException>(()=>registered.Submit(_=>Good()));await registry.RetireAsync();
    }
    [Fact] public async Task CancellationFailureNeverCertifiesSuccessfulCleanup()
    {
        var registry=new OperationRegistry(new object(),new Clock());
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(ctx=>{ctx.CancellationToken.Register(()=>throw new InvalidOperationException());return Good();});
        Assert.False((await op.Retired).CleanupSucceeded);Assert.False((await registry.RetireAsync()).CleanupSucceeded);
    }
    [Fact] public async Task LateRegistrationCannotCertifyRetirement()
    {
        var registry=new OperationRegistry(new object(),new Clock());OperationContext? context=null;
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(ctx=>{context=ctx;return Good();});await op.Retired;
        Assert.Throws<InvalidOperationException>(()=>context!.Track(Task.CompletedTask,RetirementPart.Operation));
        Assert.False(registry.Owns(await op.Retired));Assert.False((await registry.RetireAsync()).CleanupSucceeded);
    }
    private sealed class Waiter:IDeadlineWaiter
    {
        public readonly TaskCompletionSource Wake=Signal();
        public async Task WaitUntilAsync(long deadline,CancellationToken ct)=>await Wake.Task.WaitAsync(ct);
    }
    [Fact] public async Task RegisteredPortTracksInnerTaskWithoutPublicSettlement()
    {
        var clock=new Clock();var registry=new OperationRegistry(new object(),clock);var waiter=new Waiter();
        var child=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);int released=0;
        var key=registry.OwnLifetime(new object(),()=>released++);
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(key),300000).Submit(async ctx=>{
            var result=await BoundedPort.Run(_=>child.Task,clock,waiter,300000,ctx.CancellationToken,owner:ctx);
            return result with {Settlement=null}; // public metadata is deliberately removed
        });
        try{
            waiter.Wake.TrySetResult();await op.Result.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(op.Retired.IsCompleted);clock.Now=360000;Assert.False(registry.RetireAsync().IsCompleted);Assert.Equal(0,released);
        }finally{child.TrySetResult("late");await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.Equal(1,released);Assert.False((await op.Retired).WithinObservationCap);
    }
    [Fact] public async Task RegisteredPortFailedDiscardIsNotClean()
    {
        var clock=new Clock();var registry=new OperationRegistry(new object(),clock);var waiter=new Waiter();
        var child=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(async ctx=>
            await BoundedPort.Run(_=>child.Task,clock,waiter,300000,ctx.CancellationToken,_=>throw new InvalidOperationException("discard"),owner:ctx));
        try{waiter.Wake.TrySetResult();await op.Result.WaitAsync(TimeSpan.FromSeconds(5));}
        finally{child.TrySetResult("discard me");}
        Assert.False((await op.Retired.WaitAsync(TimeSpan.FromSeconds(5))).CleanupSucceeded);
        Assert.False((await registry.RetireAsync()).CleanupSucceeded);
    }
    [Fact] public async Task MissingLifetimeRegistrationQuarantinesResources()
    {
        var registry=new OperationRegistry(new object(),new Clock());int released=0;registry.OwnLifetime(new object(),()=>released++);
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(ctx=>{
            ctx.ReportUnregisteredChild();return Good();});
        Assert.False((await op.Retired).Quiescent);Assert.False((await registry.RetireAsync()).Quiescent);Assert.Equal(0,released);
    }
    [Fact] public async Task ResourceReleaseFailureIsNotClean()
    {
        var registry=new OperationRegistry(new object(),new Clock());registry.OwnLifetime(new object(),()=>throw new InvalidOperationException());
        Assert.False((await registry.RetireAsync()).CleanupSucceeded);
    }
    [Fact] public async Task EffectCannotUseEvidenceDeadline()
    {
        var registry=new OperationRegistry(new object(),new Clock());
        Assert.Throws<InvalidOperationException>(()=>registry.Register<string>(OperationKind.Effect,registry.Use(),360000));await registry.RetireAsync();
    }
    [Fact] public async Task ScopeDisposalRevokesImmediatelyButDefersKeyRelease()
    {
        using var fixture=new GuardianInvocationTests.Fixture();var binding=fixture.Assign();
        var registry=fixture.Scope.CreateOperations(new Clock());var pending=Signal();
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(ctx=>{ctx.Track(pending.Task,RetirementPart.Operation);return Good();});
        await op.Result;fixture.Scope.Dispose();
        try{Assert.False(binding.Session.Active);Assert.False(fixture.Scope.ResourcesReleased);Assert.False(registry.ResourcesSettled.IsCompleted);}
        finally{pending.TrySetResult();await registry.ResourcesSettled.WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.True(fixture.Scope.ResourcesReleased);
    }
    [Fact] public async Task RegisteredSendRetainsOwnedPipeUntilInnerWriteEnds()
    {
        var time=new GuardianTransportTests.Time();var registry=new OperationRegistry(new object(),time);
        var pipe=new GuardianTransportTests.Pipe{PendingWrite=new(TaskCreationOptions.RunContinuationsAsynchronously)};
        var lease=new PipeLease(pipe);var owned=registry.Own(lease);var port=GuardianTransportTests.Port(pipe,time);
        var op=registry.Register<SendReceipt>(OperationKind.Effect,registry.Use(owned),300000).Submit(async ctx=>
            await port.SendRegisteredAsync(lease,GuardianTransportTests.Frame(20),300000,ctx));
        try{time.Advance(300000);Assert.NotEqual(AdapterStatus.Success,(await op.Result.WaitAsync(TimeSpan.FromSeconds(5))).Status);
            Assert.False(registry.RetireAsync().IsCompleted);Assert.Equal(0,pipe.Disposals);}
        finally{pipe.PendingWrite.TrySetResult(20);await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.Equal(1,pipe.Disposals);Assert.Equal(1,pipe.Writes);
    }
    [Fact] public async Task RegisteredReadRejectsResourceOutsideUseSet()
    {
        var time=new GuardianTransportTests.Time();var registry=new OperationRegistry(new object(),time);
        var pipe=new GuardianTransportTests.Pipe();using var lease=new PipeLease(pipe);registry.Own(lease);
        var op=registry.Register<byte[]>(OperationKind.Effect,registry.Use(),300000).Submit(async ctx=>
            await GuardianTransportTests.Port(pipe,time).ReadRegisteredAsync(lease,300000,ctx));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>op.Result);Assert.Equal(0,pipe.Reads);await registry.RetireAsync();
    }
    [Fact] public async Task RegisteredAcceptAndReadUseRealOwnershipHook()
    {
        var time=new GuardianTransportTests.Time();var registry=new OperationRegistry(new object(),time);
        var pipe=new GuardianTransportTests.Pipe();var port=GuardianTransportTests.Port(pipe,time);
        var accept=registry.Register<PipeLease>(OperationKind.Effect,registry.Use(),10000).Submit(async ctx=>await port.AcceptRegisteredAsync(10000,ctx));
        var lease=(await accept.Result).Value!;Assert.NotNull(lease);var held=registry.Own(lease);
        var read=registry.Register<byte[]>(OperationKind.Effect,registry.Use(held),300000).Submit(async ctx=>await port.ReadRegisteredAsync(lease,300000,ctx));
        Assert.Equal(pipe.Input,(await read.Result).Value);Assert.True((await read.Retired).Quiescent);
        Assert.True((await registry.RetireAsync()).CleanupSucceeded);Assert.Equal(1,pipe.Disposals);
    }
    private sealed class PendingProbe:IPeerProbe
    {
        internal readonly TaskCompletionSource<ProcessFacts> Pending=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ValueTask<ProcessFacts> QueryAsync(IPipeResource p,IProcessResource r,CancellationToken ct)=>new(Pending.Task);
    }
    [Fact] public async Task RegisteredPeerQueryRemainsOwnedAfterDeadline()
    {
        var time=new GuardianTransportTests.Time();var registry=new OperationRegistry(new object(),time);var probe=new PendingProbe();
        var pipe=new GuardianTransportTests.Pipe();var lease=new PipeLease(pipe);var resource=new GuardianPeerIdentityTests.Resource(GuardianPeerIdentityTests.Facts(GuardianPeerIdentityTests.App));
        var process=new ProcessLease(resource,GuardianPeerIdentityTests.App);var p=registry.Own(lease);var r=registry.Own(process);
        var peer=new PeerIdentity(GuardianPeerIdentityTests.Policy,probe,time,time);
        var op=registry.Register<VerifiedPeer>(OperationKind.Effect,registry.Use(p,r),10000).Submit(async ctx=>
            await peer.VerifyRegisteredAsync(lease,process,process.Identity,PeerRole.Application,10000,ctx));
        try{time.Advance(10001);await op.Result.WaitAsync(TimeSpan.FromSeconds(5));Assert.False(op.Retired.IsCompleted);
            Assert.False(registry.RetireAsync().IsCompleted);Assert.Equal(0,resource.Disposals);}
        finally{probe.Pending.TrySetResult(GuardianPeerIdentityTests.Facts(GuardianPeerIdentityTests.App));await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.Equal(1,resource.Disposals);Assert.Equal(1,pipe.Disposals);
    }
    [Fact] public async Task LegacySettlementCannotSubstituteForRegisteredLifetime()
    {
        var registry=new OperationRegistry(new object(),new Clock());int released=0;registry.OwnLifetime(new object(),()=>released++);
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(_=>Task.FromResult(
            new AdapterResult<string>(AdapterStatus.Success,"unowned",""){Settlement=Task.FromResult(new PortSettlement(true,true,true,true,true,"",1))}));
        Assert.NotEqual(AdapterStatus.Success,(await op.Result).Status);
        Assert.False((await op.Retired).Quiescent);Assert.False((await registry.RetireAsync()).Quiescent);Assert.Equal(0,released);
    }
    [Fact] public async Task PendingPublicResultCannotBeReleasedByCancellationAlone()
    {
        var registry=new OperationRegistry(new object(),new Clock());var child=new TaskCompletionSource<AdapterResult<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        int released=0;registry.OwnLifetime(new object(),()=>released++);
        var op=registry.Register<string>(OperationKind.Effect,registry.Use(),300000).Submit(_=>child.Task);
        try{registry.Revoke();Assert.False(registry.RetireAsync().IsCompleted);Assert.False(op.Retired.IsCompleted);Assert.Equal(0,released);}
        finally{child.TrySetResult(new(AdapterStatus.Success,"late",""));await registry.RetireAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        Assert.Equal(AdapterStatus.Unknown,(await op.Result).Status);Assert.Equal(1,released);
    }
    [Fact] public async Task RegistryRetirementAlsoClosesItsScopeAuthority()
    {
        using var fixture=new GuardianInvocationTests.Fixture();var binding=fixture.Assign();
        var registry=fixture.Scope.CreateOperations(new Clock());await registry.RetireAsync();
        Assert.False(binding.Session.Active);
        Assert.Null(fixture.Scope.CreateHandshake(binding,new string('a',64),GuardianHandshakeTests.Evidence(fixture.App.Identity)).Value);
    }
}
