using System;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class WebView2RuntimeProbeTests
{
    [TestMethod]
    public void ReportsInstalledRuntimeVersion()
    {
        var status = WebView2RuntimeProbe.Check(() => "143.0.3650.80");
        Assert.IsTrue(status.IsAvailable);
        Assert.AreEqual("143.0.3650.80", status.Version);
        StringAssert.Contains(status.Message, status.Version);
    }

    [TestMethod]
    public void MissingRuntimeFailsClosedWithoutLeakingExceptionDetails()
    {
        var status = WebView2RuntimeProbe.Check(() => throw new InvalidOperationException("private diagnostic detail"));
        Assert.IsFalse(status.IsAvailable);
        Assert.IsNull(status.Version);
        StringAssert.Contains(status.Message, "现有图片桌宠不受影响");
        Assert.IsFalse(status.Message.Contains("private diagnostic detail", StringComparison.Ordinal));
    }

    [TestMethod]
    public void EmptyVersionIsTreatedAsUnavailable()
    {
        var status = WebView2RuntimeProbe.Check(() => "  ");
        Assert.IsFalse(status.IsAvailable);
        Assert.IsNull(status.Version);
    }
}
