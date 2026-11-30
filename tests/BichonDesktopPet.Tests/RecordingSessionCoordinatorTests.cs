using System;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class RecordingSessionCoordinatorTests
{
    [TestMethod]
    public async Task OnlyOwningRoleCanTakeClipOnce()
    {
        var device = new FakeCapture();
        await using var session = new RecordingSessionCoordinator(device);
        await session.StartAsync("a");
        await session.StopAsync();
        Assert.AreEqual(RecordingState.Ready, session.State);
        Assert.IsNull(await session.TakeClipAsync("b"));
        using var clip = await session.TakeClipAsync("a");
        Assert.IsNotNull(clip);
        Assert.IsNull(await session.TakeClipAsync("a"));
        Assert.AreEqual(RecordingState.Idle, session.State);
    }

    [TestMethod]
    public async Task CancelClearsReadyClipBeforeRoleChange()
    {
        var device = new FakeCapture();
        await using var session = new RecordingSessionCoordinator(device);
        await session.StartAsync("a");
        await session.StopAsync();
        var retained = device.LastClip!.Pcm;
        await session.CancelAsync();
        Assert.AreEqual((byte)0, retained.Span[0]);
        await session.StartAsync("b");
        await session.StopAsync();
        Assert.IsNull(await session.TakeClipAsync("a"));
        using var clip = await session.TakeClipAsync("b");
        Assert.IsNotNull(clip);
    }

    [TestMethod]
    public async Task DeadlineStopsAndPublishesClip()
    {
        var device = new FakeCapture();
        await using var session = new RecordingSessionCoordinator(device, TimeSpan.FromMilliseconds(20));
        await session.StartAsync("a");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (session.State == RecordingState.Recording)
            await Task.Delay(10, timeout.Token);
        Assert.AreEqual(RecordingState.Ready, session.State);
        Assert.AreEqual(1, device.Stops);
    }

    [TestMethod]
    public async Task StopFailureAllowsRecovery()
    {
        var device = new FakeCapture { FailStop = true };
        await using var session = new RecordingSessionCoordinator(device);
        await session.StartAsync("a");
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => session.StopAsync());
        Assert.AreEqual(RecordingState.Failed, session.State);
        device.FailStop = false;
        await session.StartAsync("b");
        await session.StopAsync();
        Assert.AreEqual(RecordingState.Ready, session.State);
    }

    [TestMethod]
    public async Task DisposeCancelsActiveRecording()
    {
        var device = new FakeCapture();
        var session = new RecordingSessionCoordinator(device);
        await session.StartAsync("a");
        await session.DisposeAsync();
        Assert.IsTrue(device.Disposed);
        Assert.IsFalse(device.Active);
        Assert.AreEqual(RecordingState.Disposed, session.State);
        await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => session.StartAsync("a"));
    }

    [TestMethod]
    public async Task ConcurrentStopAndCancelLeaveNoReadyAudio()
    {
        var device = new FakeCapture();
        await using var session = new RecordingSessionCoordinator(device);
        await session.StartAsync("a");
        await Task.WhenAll(Task.Run(() => session.StopAsync()), Task.Run(() => session.CancelAsync()));
        Assert.AreEqual(RecordingState.Idle, session.State);
        Assert.IsFalse(device.Active);
        Assert.IsNull(await session.TakeClipAsync("a"));
        if (device.LastClip is not null)
            Assert.ThrowsException<ObjectDisposedException>(() => { _ = device.LastClip.Pcm; });
    }

    [TestMethod]
    public async Task ConcurrentStartsPermitOnlyOneRecording()
    {
        var device = new FakeCapture();
        await using var session = new RecordingSessionCoordinator(device);
        async Task<bool> Attempt(string role)
        {
            try { await session.StartAsync(role); return true; }
            catch (InvalidOperationException) { return false; }
        }
        var results = await Task.WhenAll(Task.Run(() => Attempt("a")), Task.Run(() => Attempt("b")));
        Assert.AreNotEqual(results[0], results[1]);
        await session.CancelAsync();
        Assert.IsFalse(device.Active);
    }

    [TestMethod]
    public async Task DisposeRacingStopNeverLeavesOwnedClip()
    {
        var device = new FakeCapture();
        var session = new RecordingSessionCoordinator(device);
        await session.StartAsync("a");
        await Task.WhenAll(Task.Run(() => session.StopAsync()), Task.Run(async () => await session.DisposeAsync()));
        Assert.AreEqual(RecordingState.Disposed, session.State);
        Assert.IsNull(await session.TakeClipAsync("a"));
        Assert.IsFalse(device.Active);
    }

    private sealed class FakeCapture : IAudioCapture
    {
        public bool Active, Disposed, FailStop;
        public int Stops;
        public AudioClip? LastClip;
        public Task StartAsync(string? deviceId = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Active = true;
            return Task.CompletedTask;
        }
        public Task<AudioClip> StopAsync(CancellationToken cancellationToken = default)
        {
            if (FailStop) throw new InvalidOperationException();
            Active = false;
            Stops++;
            LastClip = new AudioClip(new byte[] { 1, 2 });
            return Task.FromResult(LastClip);
        }
        public Task CancelAsync() { Active = false; return Task.CompletedTask; }
        public ValueTask DisposeAsync() { Active = false; Disposed = true; return ValueTask.CompletedTask; }
    }
}
