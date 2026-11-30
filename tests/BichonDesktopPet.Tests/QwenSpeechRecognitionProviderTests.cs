using System;
using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.App.Services;
using BichonDesktopPet.Core.Voice;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class QwenSpeechRecognitionProviderTests
{
    [TestMethod]
    public void WavHeaderMatchesPcm()
    {
        using var clip = new AudioClip(new byte[] { 1, 2, 3, 4 });
        var wav = WavAudioEncoder.Encode(clip);
        Assert.AreEqual(48, wav.Length);
        Assert.AreEqual(40, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)));
        Assert.AreEqual(16000, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)));
        Assert.AreEqual(4, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, wav[44..]);
    }

    [TestMethod]
    public async Task AuthorizedRequestContainsOnlyAudioAndModel()
    {
        using var clip = new AudioClip(new byte[] { 1, 2 });
        using var provider = new QwenSpeechRecognitionProvider("ws-test", "test-key", new Stub(async request =>
        {
            Assert.AreEqual("ws-test.cn-beijing.maas.aliyuncs.com", request.RequestUri!.Host);
            Assert.AreEqual("/compatible-mode/v1/chat/completions", request.RequestUri.AbsolutePath);
            Assert.AreEqual("test-key", request.Headers.Authorization!.Parameter);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var root = json.RootElement;
            Assert.AreEqual("qwen3-asr-flash", root.GetProperty("model").GetString());
            Assert.IsFalse(root.GetProperty("stream").GetBoolean());
            var data = root.GetProperty("messages")[0].GetProperty("content")[0].GetProperty("input_audio").GetProperty("data").GetString()!;
            Assert.IsTrue(data.StartsWith("data:audio/wav;base64,", StringComparison.Ordinal));
            CollectionAssert.AreEqual(WavAudioEncoder.Encode(clip), Convert.FromBase64String(data.Split(',')[1]));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"你好\"}}]}") };
        }));
        var result = await new SpeechRecognitionService(provider).RecognizeAsync(clip, "owner", new SpeechUploadAuthorization(clip, "owner"));
        Assert.AreEqual("你好", result);
    }

    [DataTestMethod]
    [DataRow(302)]
    [DataRow(401)]
    [DataRow(429)]
    [DataRow(503)]
    public async Task HttpFailureDoesNotRetry(int status)
    {
        using var clip = new AudioClip(new byte[2]);
        var calls = 0;
        using var provider = new QwenSpeechRecognitionProvider("ws-test", "test-key", new Stub(_ =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status));
        }));
        await Assert.ThrowsExceptionAsync<HttpRequestException>(() => provider.RecognizeAsync(clip));
        Assert.AreEqual(1, calls);
    }

    [DataTestMethod]
    [DataRow("evil.com")]
    [DataRow("https://example.com")]
    [DataRow("x/y")]
    public void RejectsNonWorkspaceValues(string input) =>
        Assert.ThrowsException<ArgumentException>(() => new QwenSpeechRecognitionProvider(input, "test"));

    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
