using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Voice;
using NAudio.Wave;

namespace BichonDesktopPet.App.Services;

public sealed record AudioInputDevice(string Id, string Name);

/// <summary>Explicit single recording. No network, files or automatic device fallback.</summary>
public sealed class WindowsAudioCapture : IAudioCapture
{
    private readonly SemaphoreSlim _operations = new(1, 1);
    private Recording? _recording;
    private bool _disposed;

    public static IReadOnlyList<AudioInputDevice> EnumerateDevices()
    {
        var devices = new List<AudioInputDevice>();
        for (var i = 0; i < WaveIn.DeviceCount; i++)
            devices.Add(new AudioInputDevice(i.ToString(CultureInfo.InvariantCulture),
                WaveIn.GetCapabilities(i).ProductName));
        return devices;
    }

    public async Task StartAsync(string? deviceId = null, CancellationToken cancellationToken = default)
    {
        await _operations.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_recording is not null) throw new InvalidOperationException("Recording already exists.");
            var number = 0;
            if (deviceId is not null && !int.TryParse(deviceId, NumberStyles.None, CultureInfo.InvariantCulture, out number))
                throw new ArgumentException("Invalid audio device ID.", nameof(deviceId));
            if (number < 0 || number >= WaveIn.DeviceCount)
                throw new InvalidOperationException("Audio input device unavailable.");
            cancellationToken.ThrowIfCancellationRequested();
            var recording = await Task.Run(() => new Recording(number), cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                recording.Start();
                cancellationToken.ThrowIfCancellationRequested();
                _recording = recording;
            }
            catch
            {
                recording.Dispose();
                throw;
            }
        }
        finally { _operations.Release(); }
    }

    public async Task<AudioClip> StopAsync(CancellationToken cancellationToken = default)
    {
        await _operations.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var recording = _recording ?? throw new InvalidOperationException("No recording.");
            try
            {
                recording.RequestStop();
                await recording.Stopped.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return recording.Complete();
            }
            finally { _recording = null; recording.Dispose(); }
        }
        finally { _operations.Release(); }
    }

    public async Task CancelAsync()
    {
        await _operations.WaitAsync().ConfigureAwait(false);
        try { await CancelCoreAsync().ConfigureAwait(false); }
        finally { _operations.Release(); }
    }

    private async Task CancelCoreAsync()
    {
        var recording = _recording;
        _recording = null;
        if (recording is null) return;
        try
        {
            recording.RequestStop();
            await recording.Stopped.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        finally { recording.Dispose(); }
    }

    public async ValueTask DisposeAsync()
    {
        await _operations.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) return;
            _disposed = true;
            await CancelCoreAsync().ConfigureAwait(false);
        }
        finally { _operations.Release(); }
    }

    private sealed class Recording : IDisposable
    {
        private readonly WaveInEvent _device;
        private readonly PcmCaptureBuffer _buffer = new();
        private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private System.Threading.Timer? _timer;
        private int _stopRequested;
        private int _disposed;
        public Task Stopped => _stopped.Task;

        public Recording(int number)
        {
            _device = new WaveInEvent
            {
                DeviceNumber = number,
                WaveFormat = new WaveFormat(AudioClip.SampleRate, AudioClip.BitsPerSample, AudioClip.Channels),
                BufferMilliseconds = 50
            };
            _device.DataAvailable += OnData;
            _device.RecordingStopped += OnStopped;
        }

        public void Start()
        {
            _device.StartRecording();
            _timer = new System.Threading.Timer(_ => RequestStop(), null, TimeSpan.FromSeconds(AudioClip.MaxSeconds), Timeout.InfiniteTimeSpan);
        }

        private void OnData(object? sender, WaveInEventArgs args)
        {
            try
            {
                if (Volatile.Read(ref _disposed) != 0 || Volatile.Read(ref _stopRequested) != 0) return;
                if (!_buffer.Append(args.Buffer.AsSpan(0, args.BytesRecorded)))
                    RequestStop();
            }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                _stopped.TrySetException(ex);
                RequestStop();
            }
            finally { Array.Clear(args.Buffer, 0, args.BytesRecorded); }
        }

        public void RequestStop()
        {
            if (Interlocked.Exchange(ref _stopRequested, 1) != 0 || Volatile.Read(ref _disposed) != 0) return;
            try { _device.StopRecording(); }
            catch (Exception ex) { _stopped.TrySetException(ex); }
        }

        private void OnStopped(object? sender, StoppedEventArgs args)
        {
            Interlocked.Exchange(ref _stopRequested, 1);
            _timer?.Dispose();
            if (args.Exception is not null) _stopped.TrySetException(args.Exception);
            else _stopped.TrySetResult();
        }

        public AudioClip Complete() => _buffer.Complete();

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _timer?.Dispose();
            _device.DataAvailable -= OnData;
            _device.RecordingStopped -= OnStopped;
            try { _device.Dispose(); }
            finally { _buffer.Dispose(); }
        }
    }
}
