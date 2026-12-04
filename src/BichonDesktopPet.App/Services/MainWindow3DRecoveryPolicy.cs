using System;

namespace BichonDesktopPet.App.Services;

public static class MainWindow3DRecoveryPolicy
{
    public static readonly TimeSpan ContextRestoreTimeout = TimeSpan.FromSeconds(8);

    public static bool HasTimedOut(TimeSpan elapsed) =>
        elapsed >= ContextRestoreTimeout;

    public static bool ShouldFallbackToPng(bool rendererDisposed, bool recoveryPending, TimeSpan elapsed) =>
        !rendererDisposed && recoveryPending && HasTimedOut(elapsed);

    public static bool ShouldSignalFailure(bool rendererDisposed, bool failureAlreadyRaised) =>
        !rendererDisposed && !failureAlreadyRaised;
}
