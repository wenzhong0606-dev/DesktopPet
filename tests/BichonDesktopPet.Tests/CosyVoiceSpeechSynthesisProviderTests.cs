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
    [TestMethod]
    public async Task StreamsPcmFromBeijingEndpointWithoutTemporaryUrl()
    {
        using var handler = new Stub();
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        using var clip = await provider.SynthesizeAsync("你好");
        Assert.AreEqual(1, handler.Calls);
        Assert.AreEqual(2, clip.Pcm.Length);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, clip.Pcm.ToArray());
    }

    [TestMethod]
    public async Task RejectsMissingStopFrameAndOversizedSseEvent()
    {
        using var handler = new Stub(incomplete: true);
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        await Assert.ThrowsExceptionAsync<System.IO.InvalidDataException>(() => provider.SynthesizeAsync("你好"));
    }

    [DataTestMethod]
    [DataRow("evil.com")]
    [DataRow("https://example.com")]
    public void RejectsInvalidWorkspace(string workspace) =>
        Assert.ThrowsException<ArgumentException>(() => new CosyVoiceSpeechSynthesisProvider(workspace, "key"));

    private sealed class Stub(bool incomplete = false) : HttpMessageHandler
    {
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.AreEqual("workspace.cn-beijing.maas.aliyuncs.com", request.RequestUri!.Host);
            Assert.AreEqual("test-key", request.Headers.Authorization!.Parameter);
            Assert.IsTrue(request.Headers.Contains("X-DashScope-SSE"));
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            using var json = System.Text.Json.JsonDocument.Parse(body);
            Assert.AreEqual("cosyvoice-v3-flash", json.RootElement.GetProperty("model").GetString());
            Assert.AreEqual("pcm", json.RootElement.GetProperty("input").GetProperty("format").GetString());
            var payload = new
            {
                output = new
                {
                    finish_reason = incomplete ? (string?)null : "stop",
                    audio = new { data = Convert.ToBase64String(new byte[] { 1, 2 }) }
                }
            };
            var jsonEvent = System.Text.Json.JsonSerializer.Serialize(payload);
            var data = $"data: {jsonEvent}\\n\\n";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(data, System.Text.Encoding.UTF8, "text/event-stream")
            };
        }
    }
}
