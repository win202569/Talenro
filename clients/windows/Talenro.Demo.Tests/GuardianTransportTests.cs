using System.Buffers.Binary;
using Talenro.Observation.CloseGuardian;
using Xunit;
namespace Talenro.Demo.Tests;
public class GuardianTransportTests
{
    internal sealed class Time:IGuardianClock,IDeadlineWaiter
    {
        public long Now=500;
        public Action? OnWait;
        public Action? OnRead;
        public Queue<long>? Samples;
        private readonly List<(long,TaskCompletionSource)> waits=[];
        public AdapterResult<AdapterValue<long>> ElapsedMs() { OnRead?.Invoke(); return new(AdapterStatus.Success,new(Samples is {Count: >0}?Samples.Dequeue():Now),""); }
        public Task WaitUntilAsync(long deadline,CancellationToken ct)
        { OnWait?.Invoke(); var t=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); waits.Add((deadline,t));
          ct.Register(()=>t.TrySetCanceled()); if(Now>=deadline)t.TrySetResult(); return t.Task; }
        public void Advance(long now) { Now=now; foreach(var (d,t) in waits.ToArray()) if(now>=d)t.TrySetResult(); }
    }
    internal sealed class Pipe:IPipeResource,IPipeAcceptor
    {
        public byte[] Input=Frame(20); public int Position,Disposals,Accepts,Writes,Reads;
        public int Chunk=2; public Time? Clock; public long Completion=299999;
        public TaskCompletionSource<int>? PendingWrite;
        public bool NullAccept;
        public bool ThrowOnDispose;
        public ReadOnlyMemory<byte> PendingBuffer;
        public ValueTask<IPipeResource> AcceptAsync(PipeConfiguration config,CancellationToken ct)
        { Accepts++; return ValueTask.FromResult<IPipeResource>(NullAccept?null!:this); }
        public ValueTask<int> ReadAsync(Memory<byte> dst,CancellationToken ct)
        { Reads++; int n=Math.Min(Math.Min(Chunk,dst.Length),Input.Length-Position); Input.AsMemory(Position,n).CopyTo(dst);Position+=n;return ValueTask.FromResult(n); }
        public ValueTask<int> WriteAsync(ReadOnlyMemory<byte> src,CancellationToken ct)
        { Writes++; PendingBuffer=src; if(PendingWrite is not null)return new(PendingWrite.Task);
          if(Clock is not null)Clock.Now=Completion; return ValueTask.FromResult(src.Length); }
        public void Dispose() { Disposals++; if(ThrowOnDispose)throw new InvalidOperationException("private-gateway-payload"); }
    }
    internal static byte[] Frame(int length) { var b=new byte[length]; BinaryPrimitives.WriteUInt32LittleEndian(b,(uint)(length-4));return b; }
    internal static PipeConfiguration Config=>new("S-1-5-21-test",true,true,true,1,true,true);
    internal static LocalPipe Port(Pipe p,Time time,PipeConfiguration? config=null)=>new(p,config??Config,GuardianPeerIdentityTests.Policy,time,time);
    [Theory][InlineData(4096,true)][InlineData(4097,false)]
    public async Task BoundedAssemblyPreservesPartialPrefixAndBody(int length,bool pass)
    {
        var p=new Pipe{Input=Frame(length)}; var port=Port(p,new Time()); using var lease=new PipeLease(p);
        var result=await port.ReadOneAsync(lease,300000,default);
        Assert.Equal(pass,result.Status==AdapterStatus.Success);
        if(pass) Assert.Equal(p.Input,result.Value); else Assert.Null(result.Value);
    }
    [Fact] public async Task EofIsTerminalWithoutReadRetry()
    {
        var p=new Pipe{Input=Frame(20)[..9]}; var port=Port(p,new Time()); using var lease=new PipeLease(p);
        Assert.Null((await port.ReadOneAsync(lease,300000,default)).Value); var count=p.Reads;
        Assert.Null((await port.ReadOneAsync(lease,300000,default)).Value); Assert.Equal(count,p.Reads);
    }
    [Fact] public async Task AcceptOnlyOnceAndRejectBadConfigurationBeforeGateway()
    {
        var p=new Pipe(); var port=Port(p,new Time());
        using var first=(await port.AcceptOnceAsync(10000,default)).Value; Assert.NotNull(first);
        Assert.Null((await port.AcceptOnceAsync(10000,default)).Value); Assert.Equal(1,p.Accepts);
        var bad=new Pipe(); Assert.Null((await Port(bad,new Time(),Config with {RejectRemote=false}).AcceptOnceAsync(10000,default)).Value);
        Assert.Equal(0,bad.Accepts);
    }
    [Theory][InlineData(299999,true)][InlineData(300000,false)]
    public async Task SendCompletionMustPrecedeDeadline(long completed,bool timely)
    {
        var time=new Time(); var p=new Pipe{Clock=time,Completion=completed}; using var lease=new PipeLease(p);
        var result=await Port(p,time).SendOnceAsync(lease,Frame(20),300000,default);
        Assert.Equal(timely,result.Status==AdapterStatus.Success); Assert.Equal(1,p.Writes);
        if(timely) Assert.Equal(299999,result.Value!.CompletedMs); else Assert.Null(result.Value);
    }
    [Fact] public async Task CancelRaceKeepsBufferAndLeaseUntilRealCompletion()
    {
        var time=new Time(); var p=new Pipe{PendingWrite=new(TaskCreationOptions.RunContinuationsAsynchronously)};
        var lease=new PipeLease(p); var port=Port(p,time); var frame=Frame(20);
        var pending=port.SendOnceAsync(lease,frame,300000,default).AsTask();
        Assert.Equal(1,p.Writes); frame[5]=123; time.Advance(360000);
        Assert.Null((await pending).Value); lease.Dispose(); Assert.Equal(0,p.Disposals);
        Assert.Equal(0,p.PendingBuffer.Span[5]);
        Assert.Null((await port.SendOnceAsync(lease,Frame(20),300000,default)).Value); Assert.Equal(1,p.Writes);
        p.PendingWrite.SetResult(20);
        // Wait for resource settlement, not a wall-clock sleep or a new send.
        await lease.Settled; Assert.Equal(1,p.Disposals);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task CancellationOrDeadlineDuringWaitRegistrationSubmitsNothing(bool deadline)
    {
        using var cancel=new CancellationTokenSource(); var time=new Time();
        time.OnWait=()=>{if(deadline)time.Now=300000;else cancel.Cancel();};
        var p=new Pipe(); using var lease=new PipeLease(p);
        Assert.Null((await Port(p,time).SendOnceAsync(lease,Frame(20),300000,cancel.Token)).Value);
        Assert.Equal(0,p.Writes);
    }
    [Fact] public async Task EffectiveDeadlineAlsoGatesPhysicalWrite()
    {
        var time=new Time{Now=300000,Samples=new([299999])}; var p=new Pipe(); using var lease=new PipeLease(p);
        Assert.Null((await Port(p,time).SendOnceAsync(lease,Frame(20),360000,default)).Value);
        Assert.Equal(0,p.Writes);
    }
    [Fact] public async Task TerminalFailureRevokesPendingSendReceipt()
    {
        var p=new Pipe{PendingWrite=new(TaskCreationOptions.RunContinuationsAsynchronously)}; using var lease=new PipeLease(p);
        var port=Port(p,new Time()); var first=port.SendOnceAsync(lease,Frame(20),300000,default).AsTask();
        Assert.Null((await port.SendOnceAsync(lease,Frame(20),300000,default)).Value);
        p.PendingWrite.SetResult(20); Assert.Null((await first).Value); Assert.Equal(1,p.Writes);
    }
    [Fact] public async Task OversizedFrameIsRejectedBeforeCopyingItsPayload()
    {
        var p=new Pipe(); using var lease=new PipeLease(p); var port=Port(p,new Time()); var huge=Frame(1_000_000);
        var start=GC.GetAllocatedBytesForCurrentThread();
        var result=port.SendOnceAsync(lease,huge,300000,default);
        var allocated=GC.GetAllocatedBytesForCurrentThread()-start;
        Assert.True(allocated<65536,$"Unexpected payload allocation: {allocated}");
        Assert.Null((await result).Value); Assert.Equal(0,p.Writes);
    }
    [Fact] public async Task NullAcceptConsumesAttemptWithoutProducingLease()
    {
        var p=new Pipe{NullAccept=true}; var port=Port(p,new Time());
        Assert.Null((await port.AcceptOnceAsync(10000,default)).Value);
        Assert.Null((await port.AcceptOnceAsync(10000,default)).Value); Assert.Equal(1,p.Accepts);
    }
    [Fact] public async Task ReleaseFailureNeverExposesGatewayExceptionPayload()
    {
        var lease=new PipeLease(new Pipe{ThrowOnDispose=true}); lease.Dispose();
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>lease.Settled);
        Assert.DoesNotContain("private-gateway-payload",error.ToString()); Assert.Null(error.InnerException);
    }
    [Fact] public async Task CancellationInsideLastClockReadPreventsAcceptSubmission()
    {
        using var cancel=new CancellationTokenSource(); var time=new Time(); int reads=0;
        time.OnRead=()=>{if(++reads==2)cancel.Cancel();}; var p=new Pipe();
        Assert.Null((await Port(p,time).AcceptOnceAsync(10000,cancel.Token)).Value);
        Assert.Equal(0,p.Accepts);
    }
}
