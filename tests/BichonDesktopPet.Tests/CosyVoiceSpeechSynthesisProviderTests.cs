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
    public async Task StreamsPcmChunksInOrderAndStopsAtFinalEvent()
    {
        using var handler = new Stub();
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        using var clip = await provider.SynthesizeAsync("你好");
        Assert.AreEqual(1, handler.Calls);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, clip.Pcm.ToArray());
    }

    [TestMethod]
    public async Task RejectsStreamWithoutStopFrame()
    {
        using var handler = new Stub(incomplete: true);
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        await Assert.ThrowsExceptionAsync<System.IO.InvalidDataException>(() => provider.SynthesizeAsync("你好"));
    }

    [TestMethod]
    public async Task RejectsOversizedSseEvent()
    {
        using var handler = new Stub(oversized: true);
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        await Assert.ThrowsExceptionAsync<System.IO.InvalidDataException>(() => provider.SynthesizeAsync("你好"));
    }

    [DataTestMethod]
    [DataRow(401)]
    [DataRow(429)]
    [DataRow(503)]
    public async Task HttpErrorsAreNotRetried(int status)
    {
        using var handler = new Stub(status: (HttpStatusCode)status);
        using var provider = new CosyVoiceSpeechSynthesisProvider("workspace", "test-key", handler);
        await Assert.ThrowsExceptionAsync<HttpRequestException>(() => provider.SynthesizeAsync("你好"));
        Assert.AreEqual(1, handler.Calls);
    }

    [DataTestMethod]
    [DataRow("evil.com")]
    [DataRow("https://example.com")]
    public void RejectsInvalidWorkspace(string workspace) =>
        Assert.ThrowsException<ArgumentException>(() => new CosyVoiceSpeechSynthesisProvider(workspace, "key"));

    private sealed class Stub(bool incomplete = false, bool oversized = false, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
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
            var input = json.RootElement.GetProperty("input");
            Assert.AreEqual("longanyang", input.GetProperty("voice").GetString());
            Assert.AreEqual("pcm", input.GetProperty("format").GetString());
            Assert.AreEqual(16000, input.GetProperty("sample_rate").GetInt32());
            if (status != HttpStatusCode.OK) return new HttpResponseMessage(status);

            string Frame(object payload) =>
                $"event:result\ndata:{System.Text.Json.JsonSerializer.Serialize(payload)}\n\n";
            string data;
            if (oversized)
            {
                data = $"data:{new string('x', 65537)}\n\n";
            }
            else if (incomplete)
            {
                data = Frame(new { output = new { finish_reason = "null", audio = new { data = Convert.ToBase64String(new byte[] { 1, 2 }) } } });
            }
            else
            {
                data =
                    Frame(new { output = new { type = "sentence-begin", finish_reason = "null", audio = new { data = "" } } }) +
                    Frame(new { output = new { type = "sentence-synthesis", finish_reason = "null", audio = new { data = Convert.ToBase64String(new byte[] { 1, 2 }) } } }) +
                    Frame(new { output = new { type = "sentence-synthesis", finish_reason = "null", audio = new { data = Convert.ToBase64String(new byte[] { 3, 4 }) } } }) +
                    Frame(new { output = new { finish_reason = "stop", audio = new { data = "" } } });
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(data, System.Text.Encoding.UTF8, "text/event-stream")
            };
        }
    }
}
