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

    private sealed class FakeProvider : ISpeechRecognitionProvider
    {
        public bool IsConfigured => true;
        public int Calls;
        public Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(" 你好 ");
        }
    }
}
