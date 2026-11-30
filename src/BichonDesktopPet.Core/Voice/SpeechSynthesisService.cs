using System;
using System.Threading;
using System.Threading.Tasks;

namespace BichonDesktopPet.Core.Voice;

public interface ISpeechSynthesisProvider
{
    bool IsConfigured { get; }
    Task<AudioClip> SynthesizeAsync(string text, CancellationToken cancellationToken = default);
}

public interface IVoicePlayback : IAsyncDisposable
{
    Task PlayAsync(AudioClip clip, CancellationToken cancellationToken = default);
    Task StopAsync();
}

/// <summary>One explicit authorization for a specific reply and conversation owner.</summary>
public sealed class SpeechSynthesisAuthorization
{
    private readonly string _text;
    private readonly string _owner;
    private int _used;

    public SpeechSynthesisAuthorization(string text, string owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        _text = text;
        _owner = owner;
    }

    internal bool TryConsume(string text, string owner) =>
        string.Equals(_text, text, StringComparison.Ordinal) &&
        string.Equals(_owner, owner, StringComparison.Ordinal) &&
        Interlocked.Exchange(ref _used, 1) == 0;
}

public sealed class SpeechSynthesisService(ISpeechSynthesisProvider provider)
{
    public const int MaxTextLength = 500;

    public async Task<AudioClip> SynthesizeAsync(string text, string owner,
        SpeechSynthesisAuthorization? authorization, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength)
            throw new ArgumentException("Invalid speech text.", nameof(text));
        if (authorization is null || !authorization.TryConsume(text, owner))
            throw new InvalidOperationException("Explicit speech synthesis authorization required.");
        if (!provider.IsConfigured)
            throw new InvalidOperationException("Speech synthesis unavailable.");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var clip = await provider.SynthesizeAsync(text, deadline.Token).ConfigureAwait(false);
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            if (clip.Pcm.IsEmpty) throw new InvalidOperationException("Empty synthesized audio.");
            return clip;
        }
        catch
        {
            clip.Dispose();
            throw;
        }
    }
}
