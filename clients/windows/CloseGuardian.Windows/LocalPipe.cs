using System.Buffers.Binary;
namespace Talenro.Observation.CloseGuardian;

public sealed record PipeConfiguration(string UserSid,bool Duplex,bool Overlapped,bool FirstInstance,
    int MaxInstances,bool RejectRemote,bool ExplicitUserAcl);
public interface IPipeResource:IDisposable
{
    ValueTask<int> ReadAsync(Memory<byte> destination,CancellationToken ct);
    ValueTask<int> WriteAsync(ReadOnlyMemory<byte> source,CancellationToken ct);
}
public interface IPipeAcceptor
{ ValueTask<IPipeResource> AcceptAsync(PipeConfiguration configuration,CancellationToken ct); }
public sealed class PipeLease:IDisposable
{
    private readonly object gate=new();
    private readonly TaskCompletionSource settled=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int users;
    private bool closed;
    internal PipeLease(IPipeResource resource) { Resource=resource??throw new ArgumentNullException(nameof(resource)); }
    internal IPipeResource Resource { get; }
    public Task Settled=>settled.Task;
    internal IDisposable Hold()
    { lock(gate) { ObjectDisposedException.ThrowIf(closed,this); users++; return new HoldToken(this); } }
    private sealed class HoldToken(PipeLease lease):IDisposable
    { private PipeLease? owner=lease; public void Dispose()=>Interlocked.Exchange(ref owner,null)?.Drop(); }
    private void Drop() { lock(gate) { users--; if(closed && users==0) Release(); } }
    private void Release() { try { Resource.Dispose(); settled.TrySetResult(); } catch { settled.TrySetException(new InvalidOperationException("PipeReleaseFailed")); } }
    public void Dispose() { lock(gate) { if(closed)return; closed=true; if(users==0)Release(); } }
}
// Deadline waiting is injected; no background timer/native gateway is constructed here.
internal static class BoundedPort
{
    internal static long? Now(IGuardianClock clock,long deadline)
    {
        var r=clock.ElapsedMs();
        return deadline is >0 and <=360000 && r.Status==AdapterStatus.Success && r.Value?.Value is >=0 &&
            r.Value.Value<deadline ? r.Value.Value : null;
    }
    internal static async ValueTask<AdapterResult<T>> Run<T>(Func<CancellationToken,Task<T>> action,
        IGuardianClock clock,IDeadlineWaiter waiter,long deadline,CancellationToken ct,Action<T>? discard=null) where T:class
    {
        if(ct.IsCancellationRequested || Now(clock,deadline) is null) return new(AdapterStatus.TimedOut,null,"PortDeadline");
        var operationCancel=CancellationTokenSource.CreateLinkedTokenSource(ct); var waitCancel=new CancellationTokenSource();
        Task<T>? operation=null;
        try
        {
            var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration=ct.Register(()=>cancelled.TrySetResult());
            var timeout=waiter.WaitUntilAsync(deadline,waitCancel.Token);
            // No submission after a cancellation/deadline observed while arming the waiter.
            if(ct.IsCancellationRequested || timeout.IsCompleted || Now(clock,deadline) is null)
                return new(AdapterStatus.TimedOut,null,"PortStartBlocked");
            operationCancel.Token.ThrowIfCancellationRequested();
            operation=action(operationCancel.Token);
            var winner=await Task.WhenAny(operation,timeout,cancelled.Task).ConfigureAwait(false);
            if(winner==operation && !ct.IsCancellationRequested && Now(clock,deadline) is not null)
            {
                var value=await operation.ConfigureAwait(false);
                operationCancel.Dispose(); operationCancel=null!;
                return value is null?new(AdapterStatus.Failed,null,"MissingPortValue"):new(AdapterStatus.Success,value,"");
            }
            return new(AdapterStatus.Unknown,null,"PortUnsettled");
        }
        catch { return new(AdapterStatus.Failed,null,"PortFailed"); }
        finally
        {
            _=CancelWait(waitCancel);
            if(operationCancel is not null) _=Retire(operationCancel,operation,discard);
        }
    }
    private static async Task CancelWait(CancellationTokenSource cancel)
    { try { await cancel.CancelAsync().ConfigureAwait(false); } catch { } finally { cancel.Dispose(); } }
    private static async Task Retire<T>(CancellationTokenSource cancel,Task<T>? pending,Action<T>? discard)
    {
        try { await cancel.CancelAsync().ConfigureAwait(false); } catch { }
        try { if(pending is not null) { var value=await pending.ConfigureAwait(false); discard?.Invoke(value); } } catch { }
        finally { cancel.Dispose(); }
    }
}
public sealed record SendReceipt(long StartedMs,long CompletedMs,int BytesWritten,bool FullFrame);
public interface ILocalPipe
{ ValueTask<AdapterResult<PipeLease>> AcceptOnceAsync(long deadlineMs,CancellationToken ct); }
public interface IFrameTransport
{
    ValueTask<AdapterResult<byte[]>> ReadOneAsync(PipeLease pipe,long deadlineMs,CancellationToken ct);
    ValueTask<AdapterResult<SendReceipt>> SendOnceAsync(PipeLease pipe,ReadOnlyMemory<byte> frame,long deadlineMs,CancellationToken ct);
}
public sealed class LocalPipe(IPipeAcceptor acceptor,PipeConfiguration config,PeerPolicy policy,
    IGuardianClock clock,IDeadlineWaiter waiter):ILocalPipe,IFrameTransport
{
    private readonly object sessionGate=new();
    private int acceptClaim,reading,sending,failed;
    private bool Begin(ref int slot)
    { lock(sessionGate) { if(failed!=0 || slot!=0) { failed=1; return false; } slot=1; return true; } }
    private AdapterResult<T> Publish<T>(ref int slot,AdapterResult<T> result) where T:class
    {
        lock(sessionGate)
        {
            slot=0;
            if(result.Status!=AdapterStatus.Success)failed=1;
            return failed!=0 && result.Status==AdapterStatus.Success?new(AdapterStatus.Unknown,null,"PipeSessionFailed"):result;
        }
    }
    private void Fail() { lock(sessionGate)failed=1; }
    public async ValueTask<AdapterResult<PipeLease>> AcceptOnceAsync(long deadlineMs,CancellationToken ct)
    {
        if(Interlocked.Exchange(ref acceptClaim,1)!=0 || !config.Duplex || !config.Overlapped || !config.FirstInstance ||
            config.MaxInstances!=1 || !config.RejectRemote || !config.ExplicitUserAcl ||
            string.IsNullOrWhiteSpace(policy.UserSid) || config.UserSid!=policy.UserSid)
            return new(AdapterStatus.Rejected,null,"PipeConfigurationRejected");
        return await BoundedPort.Run(async token=>new PipeLease(await acceptor.AcceptAsync(config,token).ConfigureAwait(false)),
            clock,waiter,Math.Min(deadlineMs,10000),ct,lease=>lease.Dispose());
    }
    public async ValueTask<AdapterResult<byte[]>> ReadOneAsync(PipeLease pipe,long deadlineMs,CancellationToken ct)
    {
        if(!Begin(ref reading))return new(AdapterStatus.Rejected,null,"PipeReadRejected");
        var result=await BoundedPort.Run(async token=>{
            using var hold=pipe.Hold();
            var prefix=new byte[4]; await Fill(prefix,token);
            var length=BinaryPrimitives.ReadUInt32LittleEndian(prefix);
            if(length is 0 or >4092)throw new InvalidOperationException();
            var bytes=new byte[length+4]; prefix.CopyTo(bytes,0); await Fill(bytes.AsMemory(4),token); return bytes;
            async Task Fill(Memory<byte> target,CancellationToken cancel)
            {
                int offset=0;
                while(offset<target.Length)
                {
                    cancel.ThrowIfCancellationRequested(); if(BoundedPort.Now(clock,deadlineMs) is null)throw new TimeoutException();
                    int count=await pipe.Resource.ReadAsync(target[offset..],cancel).ConfigureAwait(false);
                    if(count<=0 || count>target.Length-offset)throw new InvalidOperationException(); offset+=count;
                }
            }
        },clock,waiter,deadlineMs,ct);
        return Publish(ref reading,result);
    }
    public async ValueTask<AdapterResult<SendReceipt>> SendOnceAsync(PipeLease pipe,ReadOnlyMemory<byte> frame,long deadlineMs,CancellationToken ct)
    {
        if(!Begin(ref sending))return new(AdapterStatus.Rejected,null,"PipeSendRejected");
        deadlineMs=Math.Min(deadlineMs,300000);
        if(frame.Length is <5 or >4096)
        { Fail(); return new(AdapterStatus.Rejected,null,"FrameLengthRejected"); }
        // Own an immutable buffer until actual completion, even after the public waiter returns.
        var bytes=frame.ToArray();
        if(bytes.Length is <5 or >4096 || BinaryPrimitives.ReadUInt32LittleEndian(bytes)!=(uint)(bytes.Length-4))
        { Fail(); return new(AdapterStatus.Rejected,null,"FrameLengthRejected"); }
        var result=await BoundedPort.Run(async token=>{
            using var hold=pipe.Hold();
            var start=BoundedPort.Now(clock,deadlineMs)??throw new TimeoutException();
            token.ThrowIfCancellationRequested();
            var count=await pipe.Resource.WriteAsync(bytes,token).ConfigureAwait(false);
            var end=BoundedPort.Now(clock,deadlineMs)??throw new TimeoutException();
            if(count!=bytes.Length)throw new InvalidOperationException();
            return new SendReceipt(start,end,count,true);
        },clock,waiter,deadlineMs,ct);
        return Publish(ref sending,result);
    }
}
