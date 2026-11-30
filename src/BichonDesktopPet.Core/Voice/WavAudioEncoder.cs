using System;
using System.Buffers.Binary;

namespace BichonDesktopPet.Core.Voice;

public static class WavAudioEncoder
{
    public static byte[] Encode(AudioClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        var pcm = clip.Pcm;
        var wav = new byte[44 + pcm.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), wav.Length - 8);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), AudioClip.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), AudioClip.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), AudioClip.SampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), AudioClip.BitsPerSample);
        "data"u8.CopyTo(wav.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), pcm.Length);
        pcm.Span.CopyTo(wav.AsSpan(44));
        return wav;
    }
}
