using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CosyVoiceSpeechSynthesisProviderTests
{
    [DataTestMethod]
    [DataRow("https://example.com/audio.pcm")]
    [DataRow("http://dashscope-result-bj.oss-cn-beijing.aliyuncs.com/audio.pcm")]
    [DataRow("https://dashscope-result-bj.oss-cn-beijing.aliyuncs.com.example.com/audio.pcm")]
    public async Task UntrustedAudioUrlNeverFetched(string url)
    {
        using var handler = new Stub(url);
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        await Assert.ThrowsExceptionAsync<System.IO.InvalidDataException>(() => provider.SynthesizeAsync("你好"));
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    public async Task DomesticDownloadDoesNotReceiveApiKey()
    {
        using var handler = new Stub("https://dashscope-result-bj.oss-cn-beijing.aliyuncs.com/audio.pcm");
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        using var clip = await provider.SynthesizeAsync("你好");
        Assert.AreEqual(2, handler.Calls);
        Assert.AreEqual(2, clip.Pcm.Length);
    }

    private sealed class Stub(string url) : HttpMessageHandler
    {
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Calls == 1)
            {
                Assert.AreEqual("workspace.cn-beijing.maas.aliyuncs.com", request.RequestUri!.Host);
                Assert.AreEqual("test-key", request.Headers.Authorization!.Parameter);
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                using var json = System.Text.Json.JsonDocument.Parse(body);
                Assert.AreEqual("你好", json.RootElement.GetProperty("input").GetProperty("text").GetString());
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
                    System.Text.Json.JsonSerializer.Serialize(new { output = new { finish_reason = "stop", audio = new { url } } })) };
            }
            Assert.IsNull(request.Headers.Authorization);
            Assert.AreEqual("dashscope-result-bj.oss-cn-beijing.aliyuncs.com", request.RequestUri!.Host);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1, 2 }) };
        }
    }
}
