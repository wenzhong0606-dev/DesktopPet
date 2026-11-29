using System;
using System.Threading;
using System.Threading.Tasks;

namespace BichonDesktopPet.Core.Voice;

public enum RecordingState { Idle, Recording, Ready, Failed, Disposed }

/// <summary>One local recording, bound to a role. All transitions serialized.
/// Poll State from UI; TakeClip transfers ownership only to the matching role.</summary>
public sealed class RecordingSessionCoordinator : IAsyncDisposable
{
    private readonly IAudioCapture _capture;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeSpan _limit;
    private CancellationTokenSource? _deadline;
    private AudioClip? _clip;
    private string? _role;
    private volatile RecordingState _state;
    public RecordingState State => _state;

    public RecordingSessionCoordinator(IAudioCapture capture, TimeSpan? limit = null)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _limit = limit ?? TimeSpan.FromSeconds(AudioClip.MaxSeconds);
        if (_limit <= TimeSpan.Zero || _limit > TimeSpan.FromSeconds(AudioClip.MaxSeconds))
            throw new ArgumentOutOfRangeException(nameof(limit));
    }

    public async Task StartAsync(string role, string? deviceId = null, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_state == RecordingState.Disposed, this);
            if (_state is RecordingState.Recording or RecordingState.Ready)
                throw new InvalidOperationException("Previous recording is still active.");
            try
            {
                await _capture.StartAsync(deviceId, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                _role = role;
                _state = RecordingState.Recording;
                _deadline = new CancellationTokenSource();
                _ = FinishAtDeadlineAsync(_deadline.Token);
            }
            catch
            {
                _role = null;
                _state = RecordingState.Failed;
                await _capture.CancelAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally { _gate.Release(); }
    }

    private async Task FinishAtDeadlineAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(_limit, token).ConfigureAwait(false);
            await _gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (!token.IsCancellationRequested && _state == RecordingState.Recording)
                    await FinishCoreAsync(CancellationToken.None).ConfigureAwait(false);
            }
            finally { _gate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception) { /* FinishCoreAsync records Failed; no unobserved task exception. */ }
    }

    public async Task StopAsync(CancellationToken token = default)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (_state == RecordingState.Recording)
                await FinishCoreAsync(token).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private async Task FinishCoreAsync(CancellationToken token)
    {
        ClearDeadline();
        try
        {
            _clip = await _capture.StopAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            _state = RecordingState.Ready;
        }
        catch
        {
            _clip?.Dispose();
            _clip = null;
            _role = null;
            _state = RecordingState.Failed;
            await _capture.CancelAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async Task<AudioClip?> TakeClipAsync(string role)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_state != RecordingState.Ready || !string.Equals(role, _role, StringComparison.Ordinal)) return null;
            var clip = _clip;
            _clip = null;
            _role = null;
            _state = RecordingState.Idle;
            return clip;
        }
        finally { _gate.Release(); }
    }

    public async Task CancelAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_state != RecordingState.Disposed) await CancelCoreAsync().ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private async Task CancelCoreAsync()
    {
        ClearDeadline();
        _clip?.Dispose();
        _clip = null;
        _role = null;
        try
        {
            await _capture.CancelAsync().ConfigureAwait(false);
            _state = RecordingState.Idle;
        }
        catch { _state = RecordingState.Failed; throw; }
    }

    private void ClearDeadline()
    {
        _deadline?.Cancel();
        _deadline?.Dispose();
        _deadline = null;
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_state == RecordingState.Disposed) return;
            try { await CancelCoreAsync().ConfigureAwait(false); }
            finally
            {
                _state = RecordingState.Disposed;
                await _capture.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally { _gate.Release(); }
    }
}
