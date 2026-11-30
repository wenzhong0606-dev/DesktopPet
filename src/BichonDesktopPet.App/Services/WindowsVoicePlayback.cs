using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;
using NAudio.Wave;

namespace BichonDesktopPet.App.Services;

public sealed class WindowsVoicePlayback : IVoicePlayback
{
    private readonly object _gate = new();
    private CancellationTokenSource? _active;
    private Task? _task;
    private bool _disposed;

    public Task PlayAsync(AudioClip clip, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_active is not null) throw new InvalidOperationException("Playback already active.");
            cancellationToken.ThrowIfCancellationRequested();
            var pcm = clip.Pcm.ToArray();
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _active = cts;
            return _task = Task.Run(async () =>
            {
                try
                {
                    cts.Token.ThrowIfCancellationRequested();
                    using var stream = new MemoryStream(pcm, writable: false);
                    using var wave = new RawSourceWaveStream(stream, new WaveFormat(16000, 16, 1));
                    using var output = new WaveOutEvent();
                    var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    output.PlaybackStopped += (_, e) =>
                    {
                        if (e.Exception is not null) stopped.TrySetException(e.Exception);
                        else stopped.TrySetResult();
                    };
                    output.Init(wave);
                    cts.Token.ThrowIfCancellationRequested();
                    output.Play();
                    try { await stopped.Task.WaitAsync(TimeSpan.FromSeconds(AudioClip.MaxSeconds + 5), cts.Token).ConfigureAwait(false); }
                    finally { output.Stop(); }
                    cts.Token.ThrowIfCancellationRequested();
                }
                finally
                {
                    Array.Clear(pcm);
                    lock (_gate) { _active = null; cts.Dispose(); }
                }
            });
        }
    }

    public async Task StopAsync()
    {
        Task? task;
        lock (_gate) { _active?.Cancel(); task = _task; }
        if (task is not null)
        {
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock (_gate) { _disposed = true; }
        await StopAsync().ConfigureAwait(false);
    }
}
