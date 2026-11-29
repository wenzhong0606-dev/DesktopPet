using System;
using BichonDesktopPet.Core.Voice;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class AudioCaptureBufferTests
{
    [TestMethod]
    public void BufferCapsAtThirtySeconds()
    {
        using var buffer = new PcmCaptureBuffer();
        Assert.IsFalse(buffer.Append(new byte[AudioClip.MaxBytes + 2]));
        using var clip = buffer.Complete();
        Assert.AreEqual(AudioClip.MaxBytes, clip.Pcm.Length);
        Assert.AreEqual(TimeSpan.FromSeconds(30), clip.Duration);
        Assert.ThrowsException<ObjectDisposedException>(() => buffer.Complete());
    }

    [TestMethod]
    public void ClipOwnsCopyAndClearsOnDispose()
    {
        var input = new byte[] { 1, 2 };
        using var clip = new AudioClip(input);
        input[0] = 9;
        var retained = clip.Pcm;
        Assert.AreEqual((byte)1, retained.Span[0]);
        clip.Dispose();
        Assert.AreEqual((byte)0, retained.Span[0]);
        Assert.ThrowsException<ObjectDisposedException>(() => { _ = clip.Pcm; });
    }

    [TestMethod]
    public void DisposedBufferRejectsLateCallbacks()
    {
        using var buffer = new PcmCaptureBuffer();
        buffer.Append(new byte[] { 1, 2 });
        buffer.Dispose();
        Assert.ThrowsException<ObjectDisposedException>(() => buffer.Append(new byte[2]));
    }

    [TestMethod]
    public void RejectsPartialSamples()
    {
        using var buffer = new PcmCaptureBuffer();
        Assert.ThrowsException<ArgumentException>(() => buffer.Append(new byte[1]));
        Assert.ThrowsException<ArgumentException>(() => new AudioClip(new byte[1]));
    }
}
