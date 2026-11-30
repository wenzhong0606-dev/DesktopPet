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
        request.Content = new StringContent(JsonSerializer.Serialize(new {
            model = "cosyvoice-v3-flash",
            input = new { text, voice = "longanhuan_v3", format = "pcm", sample_rate = 16000 }
        }), Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await ReadBoundedAsync(response.Content, 65536, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var output = doc.RootElement.GetProperty("output");
        if (output.GetProperty("finish_reason").GetString() != "stop") throw new InvalidDataException("Incomplete synthesis.");
        var url = output.GetProperty("audio").GetProperty("url").GetString();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "dashscope-result-bj.oss-cn-beijing.aliyuncs.com" || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException("Untrusted audio endpoint.");
        // Separate request: never attach the synthesis API key to the audio URL.
        using var audio = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        audio.EnsureSuccessStatusCode();
        var pcm = await ReadBoundedAsync(audio.Content, AudioClip.MaxBytes, ct).ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested();
            if (pcm.Length == 0) throw new InvalidDataException("Empty audio.");
            return new AudioClip(pcm);
        }
        finally { Array.Clear(pcm); }
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, int limit, CancellationToken ct)
    {
        if (content.Headers.ContentLength > limit) throw new InvalidDataException("Response too large.");
        using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        try
        {
            int count;
            while ((count = await stream.ReadAsync(chunk.AsMemory(), ct).ConfigureAwait(false)) != 0)
            {
                if (buffer.Length + count > limit) throw new InvalidDataException("Response too large.");
                buffer.Write(chunk, 0, count);
            }
            return buffer.ToArray();
        }
        finally { Array.Clear(chunk); Array.Clear(buffer.GetBuffer()); }
    }

    public void Dispose() => _http.Dispose();
}
