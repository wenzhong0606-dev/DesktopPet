using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;

namespace BichonDesktopPet.App.Services;

public sealed class QwenSpeechRecognitionProvider : ISpeechRecognitionProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    private readonly string _key;
    public bool IsConfigured => true;

    public QwenSpeechRecognitionProvider(string workspaceId, string apiKey, HttpMessageHandler? testHandler = null)
    {
        if (!Regex.IsMatch(workspaceId ?? "", @"\A[a-zA-Z0-9-]{1,63}\z"))
            throw new ArgumentException("Invalid ASR workspace.", nameof(workspaceId));
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _endpoint = new Uri($"https://{workspaceId}.cn-beijing.maas.aliyuncs.com/compatible-mode/v1/chat/completions");
        _key = apiKey;
        _http = new HttpClient(testHandler ?? new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public static QwenSpeechRecognitionProvider? FromEnvironment()
    {
        var workspace = Environment.GetEnvironmentVariable("QWEN_ASR_WORKSPACE_ID")?.Trim();
        var key = Environment.GetEnvironmentVariable("QWEN_ASR_API_KEY")?.Trim();
        return string.IsNullOrEmpty(workspace) || string.IsNullOrEmpty(key) ? null : new(workspace, key);
    }

    public async Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        cancellationToken = deadline.Token;
        cancellationToken.ThrowIfCancellationRequested();
        if (clip.Pcm.IsEmpty) throw new ArgumentException("Empty audio.", nameof(clip));
        var wav = WavAudioEncoder.Encode(clip);
        byte[]? payload = null;
        try
        {
            payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                model = "qwen3-asr-flash",
                stream = false,
                messages = new[] { new { role = "user", content = new[] {
                    new { type = "input_audio", input_audio = new { data = "data:audio/wav;base64," + Convert.ToBase64String(wav) } }
                } } }
            });
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
            request.Content = new ByteArrayContent(payload);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            cancellationToken.ThrowIfCancellationRequested();
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException("ASR request failed.", null, response.StatusCode);
            const int maxResponseBytes = 65536;
            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var buffer = new byte[maxResponseBytes + 1];
            var length = 0;
            while (length < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken).ConfigureAwait(false);
                if (read == 0) break;
                length += read;
            }
            if (length > maxResponseBytes) throw new InvalidDataException("ASR response too large.");
            cancellationToken.ThrowIfCancellationRequested();
            using var json = JsonDocument.Parse(buffer.AsMemory(0, length));
            var text = json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            if (text is null || text.Length > 2000) throw new InvalidDataException("Invalid ASR transcript.");
            return text.Trim();
        }
        finally
        {
            Array.Clear(wav);
            if (payload is not null) Array.Clear(payload);
        }
    }

    public void Dispose() => _http.Dispose();
}
