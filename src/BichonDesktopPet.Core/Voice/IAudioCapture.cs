using System;
using System.Threading;
using System.Threading.Tasks;

namespace BichonDesktopPet.Core.Voice;

public interface IAudioCapture : IAsyncDisposable
{
    Task StartAsync(string? deviceId = null, CancellationToken cancellationToken = default);
    Task<AudioClip> StopAsync(CancellationToken cancellationToken = default);
    Task CancelAsync();
}

/// <summary>Owned, in-memory PCM; dispose after consumption. No file persistence.</summary>
public sealed class AudioClip : IDisposable
{
    public const int SampleRate = 16000;
    public const int Channels = 1;
    public const int BitsPerSample = 16;
    public const int MaxSeconds = 30;
    public const int MaxBytes = SampleRate * Channels * (BitsPerSample / 8) * MaxSeconds;
    private byte[]? _pcm;
    public AudioClip(ReadOnlySpan<byte> pcm)
    {
        if (pcm.Length > MaxBytes || pcm.Length % 2 != 0)
            throw new ArgumentException("Invalid PCM length.", nameof(pcm));
        _pcm = pcm.ToArray();
    }
    public ReadOnlyMemory<byte> Pcm => _pcm ?? throw new ObjectDisposedException(nameof(AudioClip));
    public TimeSpan Duration => TimeSpan.FromSeconds(Pcm.Length / (double)(SampleRate * 2));
    public void Dispose()
    {
        var pcm = Interlocked.Exchange(ref _pcm, null);
        if (pcm is not null) Array.Clear(pcm);
    }
}
