using System;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CareControlCommandTests
{
    [DataTestMethod]
    [DataRow("现在先别打扰我。")]
    [DataRow("暂停主动提醒")]
    [DataRow("开启免打扰")]
    public void PauseExpires(string input)
    {
        Assert.AreEqual<CareControlAction?>(CareControlAction.Pause,CareControlCommand.Recognize(input));
        var now=DateTimeOffset.UtcNow;
        Assert.AreEqual<DateTimeOffset?>(now.AddHours(2),CareControlCommand.Apply(CareControlAction.Pause,now));
    }

    [DataTestMethod]
    [DataRow("恢复主动提醒")]
    [DataRow("现在可以提醒我了")]
    public void ResumeClearsPause(string input)
    {
        Assert.AreEqual<CareControlAction?>(CareControlAction.Resume,CareControlCommand.Recognize(input));
        Assert.IsNull(CareControlCommand.Apply(CareControlAction.Resume,DateTimeOffset.UtcNow));
    }

    [DataTestMethod]
    [DataRow("暂停主动提醒吗")]
    [DataRow("我朋友说暂停主动提醒")]
    [DataRow("如果我说暂停主动提醒")]
    public void NonCommandsAreNotExecuted(string input) => Assert.IsNull(CareControlCommand.Recognize(input));
}
