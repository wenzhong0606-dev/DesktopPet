using System;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class WindowsAudioCaptureTests
{
    [TestMethod]
    public async Task IdleStopRejectsAndCancelIsIdempotent()
    {
        await using var capture = new WindowsAudioCapture();
        await capture.CancelAsync();
        await capture.CancelAsync();
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => { await capture.StopAsync(); });
    }

    [TestMethod]
    public async Task InvalidDeviceIdRejectsBeforeOpeningHardware()
    {
        await using var capture = new WindowsAudioCapture();
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => capture.StartAsync("invalid"));
    }

    [TestMethod]
    public async Task CancelledStartDoesNotOpenHardware()
    {
        await using var capture = new WindowsAudioCapture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        try
        {
            await capture.StartAsync(cancellationToken: cancellation.Token);
            Assert.Fail("Expected cancellation.");
        }
        catch (OperationCanceledException) { }
    }

    [TestMethod]
    public async Task DisposedCaptureCannotRestart()
    {
        var capture = new WindowsAudioCapture();
        await capture.DisposeAsync();
        await capture.DisposeAsync();
        await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => capture.StartAsync());
    }
}
