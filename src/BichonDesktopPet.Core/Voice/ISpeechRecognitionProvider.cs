using System;
using System.Threading;
using System.Threading.Tasks;

namespace BichonDesktopPet.Core.Voice;

public interface ISpeechRecognitionProvider
{
    bool IsConfigured { get; }
    Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default);
}

/// <summary>Issue only after explicit user confirmation for this recording and owner.</summary>
public sealed class SpeechUploadAuthorization
{
    private readonly AudioClip _clip;
    private readonly string _owner;
    private int _used;

    public SpeechUploadAuthorization(AudioClip clip, string owner)
    {
        _clip = clip ?? throw new ArgumentNullException(nameof(clip));
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        _owner = owner;
    }

    internal bool TryConsume(AudioClip clip, string owner) =>
        ReferenceEquals(clip, _clip) && string.Equals(owner, _owner, StringComparison.Ordinal)
        && Interlocked.Exchange(ref _used, 1) == 0;
}

public sealed class SpeechRecognitionService(ISpeechRecognitionProvider provider)
{
    public async Task<string> RecognizeAsync(AudioClip clip, string owner,
        SpeechUploadAuthorization? authorization, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clip);
        cancellationToken.ThrowIfCancellationRequested();
        if (authorization is null || !authorization.TryConsume(clip, owner))
            throw new InvalidOperationException("Explicit recording upload authorization required.");
        if (!provider.IsConfigured) throw new InvalidOperationException("Speech recognition unavailable.");
        if (clip.Pcm.IsEmpty) throw new ArgumentException("Empty recording.", nameof(clip));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var result = await provider.RecognizeAsync(clip, deadline.Token).ConfigureAwait(false);
        deadline.Token.ThrowIfCancellationRequested();
        return result.Trim();
    }
}
