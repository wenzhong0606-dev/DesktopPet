using System;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class SpeechSynthesisServiceTests
{
    [TestMethod]
    public async Task AuthorizationBindsExactTextAndOwnerAndIsSingleUse()
    {
        var provider = new FakeProvider();
        var service = new SpeechSynthesisService(provider);
        var authorization = new SpeechSynthesisAuthorization("你好", "role:session");
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            service.SynthesizeAsync("你好", "role:session", null));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            service.SynthesizeAsync("其他", "role:session", authorization));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            service.SynthesizeAsync("你好", "other:session", authorization));
        Assert.AreEqual(0, provider.Calls);
        using var clip = await service.SynthesizeAsync("你好", "role:session", authorization);
        Assert.AreEqual(2, clip.Pcm.Length);
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            service.SynthesizeAsync("你好", "role:session", authorization));
        Assert.AreEqual(1, provider.Calls);
    }

    [TestMethod]
    public async Task OversizedTextAndUnconfiguredProviderNeverInvokeSynthesis()
    {
        var provider = new FakeProvider { IsConfigured = false };
        var service = new SpeechSynthesisService(provider);
        var text = new string('a', SpeechSynthesisService.MaxTextLength + 1);
        await Assert.ThrowsExceptionAsync<ArgumentException>(() =>
            service.SynthesizeAsync(text, "owner", new SpeechSynthesisAuthorization(text, "owner")));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            service.SynthesizeAsync("你好", "owner", new SpeechSynthesisAuthorization("你好", "owner")));
        Assert.AreEqual(0, provider.Calls);
    }

    [TestMethod]
    public async Task LateAudioAfterCancellationIsDisposed()
    {
        using var cts = new CancellationTokenSource();
        var provider = new FakeProvider { OnCall = cts.Cancel };
        var service = new SpeechSynthesisService(provider);
        try
        {
            using var clip = await service.SynthesizeAsync("你好", "owner",
                new SpeechSynthesisAuthorization("你好", "owner"), cts.Token);
            Assert.Fail("Expected cancellation.");
        }
        catch (OperationCanceledException) { }
        Assert.IsNotNull(provider.LastClip);
        Assert.ThrowsException<ObjectDisposedException>(() => { _ = provider.LastClip!.Pcm; });
    }

    private sealed class FakeProvider : ISpeechSynthesisProvider
    {
        public bool IsConfigured { get; init; } = true;
        public int Calls;
        public Action? OnCall;
        public AudioClip? LastClip;
        public Task<AudioClip> SynthesizeAsync(string text, CancellationToken cancellationToken = default)
        {
            Calls++;
            var clip = new AudioClip(new byte[] { 1, 2 });
            LastClip = clip;
            OnCall?.Invoke();
            return Task.FromResult(clip);
        }
    }
}
