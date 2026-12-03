using System;

namespace BichonDesktopPet.App.Services;

public static class MainWindow3DRecoveryPolicy
{
    public static readonly TimeSpan ContextRestoreTimeout = TimeSpan.FromSeconds(8);

    public static bool HasTimedOut(TimeSpan elapsed) =>
        elapsed >= ContextRestoreTimeout;
}
