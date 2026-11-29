using System;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CareMessageRegressionTests
{
    [TestMethod]
    public void ConciseWeatherRetainsAttribution()
    {
        var location=new CareLocation("测试城市","测试城市","CN",30,120,"Asia/Shanghai","ip",DateTimeOffset.UtcNow);
        var alert=new WeatherCareAlert(CareReminderType.ColdWeather,"低温",5);
        var message=CareReminderMessageBuilder.BuildWeatherReminder(null,location,alert,concise:true);
        StringAssert.Contains(message,"测试城市");
        StringAssert.Contains(message,"Open-Meteo");
        StringAssert.Contains(message,"DB-IP");
        StringAssert.Contains(message,"CC BY 4.0");
        StringAssert.Contains(CareReminderMessageBuilder.BuildBreakReminder(null,concise:true),"休息眼睛");
    }
}
