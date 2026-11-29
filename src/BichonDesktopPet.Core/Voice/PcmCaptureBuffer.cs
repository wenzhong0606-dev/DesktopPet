using System;

namespace BichonDesktopPet.Core.Voice;

/// <summary>Single recording buffer. Append returns false when the recording limit is reached.
/// Caller must stop the capture device at that point.</summary>
public sealed class PcmCaptureBuffer : IDisposable
{
    private readonly object _gate = new();
    private byte[]? _buffer = new byte[AudioClip.MaxBytes];
    private int _length;
    public bool Append(ReadOnlySpan<byte> pcm)
    {
        if (pcm.Length % 2 != 0) throw new ArgumentException("PCM must contain complete samples.", nameof(pcm));
        lock (_gate)
        {
            var buffer = _buffer ?? throw new ObjectDisposedException(nameof(PcmCaptureBuffer));
            var count = Math.Min(pcm.Length, buffer.Length - _length);
            pcm[..count].CopyTo(buffer.AsSpan(_length));
            _length += count;
            return _length < buffer.Length;
        }
    }
    public AudioClip Complete()
    {
        lock (_gate)
        {
            var buffer = _buffer ?? throw new ObjectDisposedException(nameof(PcmCaptureBuffer));
            try { return new AudioClip(buffer.AsSpan(0, _length)); }
            finally { Clear(); }
        }
    }
    public void Dispose()
    {
        lock (_gate) Clear();
    }
    private void Clear()
    {
        if (_buffer is not null) Array.Clear(_buffer);
        _buffer = null;
        _length = 0;
    }
}
