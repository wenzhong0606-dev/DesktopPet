using System;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class SpeechRecognitionServiceTests
{
    [TestMethod]
    public async Task MissingOrMismatchedConsentNeverCallsProvider()
    {
        using var clip = new AudioClip(new byte[2]);
        using var other = new AudioClip(new byte[2]);
        var provider = new FakeProvider();
        var service = new SpeechRecognitionService(provider);
        var authorization = new SpeechUploadAuthorization(clip, "a");
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.RecognizeAsync(clip, "a", null));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.RecognizeAsync(clip, "b", authorization));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.RecognizeAsync(other, "a", authorization));
        Assert.AreEqual(0, provider.Calls);
        Assert.AreEqual("你好", await service.RecognizeAsync(clip, "a", authorization));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.RecognizeAsync(clip, "a", authorization));
        Assert.AreEqual(1, provider.Calls);
    }

    [TestMethod]
    public async Task EmptyAudioNeverCallsProvider()
    {
        using var clip = new AudioClip(Array.Empty<byte>());
        var provider = new FakeProvider();
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => new SpeechRecognitionService(provider)
            .RecognizeAsync(clip, "a", new SpeechUploadAuthorization(clip, "a")));
        Assert.AreEqual(0, provider.Calls);
    }

    [TestMethod]
    public async Task PreCancelledRequestNeverCallsProvider()
    {
        using var clip = new AudioClip(new byte[2]);
        var provider = new FakeProvider();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        try
        {
            await new SpeechRecognitionService(provider).RecognizeAsync(clip, "a",
                new SpeechUploadAuthorization(clip, "a"), cts.Token);
            Assert.Fail("Expected cancellation.");
        }
        catch (OperationCanceledException) { }
        Assert.AreEqual(0, provider.Calls);
    }

    [TestMethod]
    public async Task AuthorizationCanBeConsumedOnlyOnceUnderConcurrency()
    {
        using var clip = new AudioClip(new byte[2]);
        var provider = new BlockingProvider();
        var service = new SpeechRecognitionService(provider);
        var authorization = new SpeechUploadAuthorization(clip, "owner");
        var first = service.RecognizeAsync(clip, "owner", authorization);
        await provider.Started.Task;
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            service.RecognizeAsync(clip, "owner", authorization));
        provider.Release.TrySetResult();
        Assert.AreEqual("ok", await first);
        Assert.AreEqual(1, provider.Calls);
    }

    [TestMethod]
    public async Task CancellationDuringProviderCallIsPropagated()
    {
        using var clip = new AudioClip(new byte[2]);
        var provider = new CancellationProvider();
        using var cts = new CancellationTokenSource();
        var task = new SpeechRecognitionService(provider).RecognizeAsync(
            clip, "owner", new SpeechUploadAuthorization(clip, "owner"), cts.Token);
        await provider.Started.Task;
        cts.Cancel();
        try
        {
            await task;
            Assert.Fail("Expected cancellation.");
        }
        catch (OperationCanceledException) { }
        Assert.IsTrue(task.IsCanceled);
    }

    [TestMethod]
    public async Task UnconfiguredProviderRejectsWithoutCallingIt()
    {
        using var clip = new AudioClip(new byte[2]);
        var provider = new FakeProvider { Configured = false };
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            new SpeechRecognitionService(provider).RecognizeAsync(
                clip, "owner", new SpeechUploadAuthorization(clip, "owner")));
        Assert.AreEqual(0, provider.Calls);
    }

    private sealed class BlockingProvider : ISpeechRecognitionProvider
    {
        public bool IsConfigured => true;
        public int Calls;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return "ok";
        }
    }

    private sealed class CancellationProvider : ISpeechRecognitionProvider
    {
        public bool IsConfigured => true;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return "";
        }
    }

    private sealed class FakeProvider : ISpeechRecognitionProvider
    {
        public bool Configured { get; init; } = true;
        public bool IsConfigured => Configured;
        public int Calls;
        public Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(" 你好 ");
        }
    }
}
