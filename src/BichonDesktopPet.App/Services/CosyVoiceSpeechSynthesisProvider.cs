using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;

namespace BichonDesktopPet.App.Services;

public sealed class CosyVoiceSpeechSynthesisProvider : ISpeechSynthesisProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    private readonly string _key;
    public bool IsConfigured => true;

    public CosyVoiceSpeechSynthesisProvider(string workspace, string key, HttpMessageHandler? handler = null)
    {
        if (!Regex.IsMatch(workspace, @"\A[a-zA-Z0-9-]{1,63}\z")) throw new ArgumentException("Invalid workspace.");
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _key = key;
        _endpoint = new Uri($"https://{workspace}.cn-beijing.maas.aliyuncs.com/api/v1/services/audio/tts/SpeechSynthesizer");
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
    }

    public static CosyVoiceSpeechSynthesisProvider? FromEnvironment()
    {
        if (Environment.GetEnvironmentVariable("BICHON_TTS_ENABLE_EXPERIMENTAL") != "1") return null;
        var workspace = Environment.GetEnvironmentVariable("QWEN_TTS_WORKSPACE_ID")?.Trim();
        var key = Environment.GetEnvironmentVariable("QWEN_TTS_API_KEY")?.Trim();
        return string.IsNullOrEmpty(workspace) || string.IsNullOrEmpty(key) ? null : new(workspace, key);
    }

    public async Task<AudioClip> SynthesizeAsync(string text, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(text) || text.Length > SpeechSynthesisService.MaxTextLength)
            throw new ArgumentException("Invalid text.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var ct = deadline.Token;
        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
        request.Headers.TryAddWithoutValidation("X-DashScope-SSE", "enable");
        request.Content = new StringContent(JsonSerializer.Serialize(new {
            model = "cosyvoice-v3-flash",
            input = new { text, voice = "longanyang", format = "pcm", sample_rate = 16000 }
        }), Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType != "text/event-stream")
            throw new InvalidDataException("Expected SSE audio response.");
        using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, leaveOpen: true);
        using var audio = new MemoryStream();
        var eventData = new StringBuilder();
        var receivedStop = false;
        var totalEventChars = 0;
        while (true)
        {
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line is null || line.Length == 0)
            {
                if (eventData.Length > 0)
                {
                    using var document = JsonDocument.Parse(eventData.ToString());
                    var output = document.RootElement.GetProperty("output");
                    if (output.TryGetProperty("audio", out var audioNode) &&
                        audioNode.TryGetProperty("data", out var dataNode))
                    {
                        var encoded = dataNode.GetString();
                        if (!string.IsNullOrEmpty(encoded))
                        {
                            var bytes = Convert.FromBase64String(encoded);
                            try
                            {
                                if (audio.Length + bytes.Length > AudioClip.MaxBytes)
                                    throw new InvalidDataException("Synthesized audio too large.");
                                audio.Write(bytes);
                            }
                            finally { Array.Clear(bytes); }
                        }
                    }
                    if (output.TryGetProperty("finish_reason", out var finish) && finish.GetString() == "stop")
                        receivedStop = true;
                    eventData.Clear();
                    totalEventChars = 0;
                    if (receivedStop) break;
                }
                if (line is null) break;
                continue;
            }
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                var data = line.Substring(5).TrimStart();
                if (data == "[DONE]") continue;
                totalEventChars += data.Length;
                if (totalEventChars > 65536) throw new InvalidDataException("SSE event too large.");
                if (eventData.Length > 0) eventData.Append('\n');
                eventData.Append(data);
            }
        }
        ct.ThrowIfCancellationRequested();
        if (!receivedStop || audio.Length == 0 || (audio.Length & 1) != 0)
            throw new InvalidDataException("Incomplete or invalid PCM audio.");
        var pcm = audio.ToArray();
        try { return new AudioClip(pcm); }
        finally { Array.Clear(pcm); Array.Clear(audio.GetBuffer()); }
    }

    public void Dispose() => _http.Dispose();
}
