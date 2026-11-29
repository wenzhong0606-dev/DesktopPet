using System;
using BichonDesktopPet.Core.AI;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class LocalTimeBoundaryTests
{
    [TestMethod]
    public void SameInstantUsesSelectedLocalDateAndWeekday()
    {
        var now=new DateTimeOffset(2026,11,29,16,0,0,TimeSpan.Zero);
        var east=TimeZoneInfo.CreateCustomTimeZone("East",TimeSpan.FromHours(8),"East","East");
        var west=TimeZoneInfo.CreateCustomTimeZone("West",TimeSpan.FromHours(-6),"West","West");
        Assert.IsTrue(LocalTimeQueryHandler.TryHandle("今天几号，现在几点",out var a,now,east));
        StringAssert.Contains(a,"2026年11月30日 00:00:00");
        StringAssert.Contains(a,"星期一");
        Assert.IsTrue(LocalTimeQueryHandler.TryHandle("今天几号，现在几点",out var b,now,west));
        StringAssert.Contains(b,"2026年11月29日 10:00:00");
        StringAssert.Contains(b,"星期日");
    }

    [TestMethod]
    public void MidnightAndOffsetChangeDoNotResetElapsedActivity()
    {
        var engine=new ActivityRhythmEngine();
        var start=new DateTimeOffset(2026,11,29,23,30,0,TimeSpan.FromHours(8));
        Assert.IsNull(engine.Observe(start,TimeSpan.Zero));
        Assert.IsNull(engine.Observe(start.AddMinutes(30),TimeSpan.Zero));
        Assert.IsNotNull(engine.Observe(start.AddHours(1).ToOffset(TimeSpan.FromHours(9)),TimeSpan.Zero));
        Assert.AreEqual(TimeSpan.FromHours(1),engine.CurrentActiveDuration);
    }

    [TestMethod]
    public void BackwardClockAdjustmentRestartsActivityMeasurement()
    {
        var engine=new ActivityRhythmEngine();
        var start=new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.Zero);
        engine.Observe(start,TimeSpan.Zero);
        Assert.IsNotNull(engine.Observe(start.AddHours(1),TimeSpan.Zero));
        Assert.IsNull(engine.Observe(start.AddMinutes(45),TimeSpan.Zero));
        Assert.AreEqual(TimeSpan.Zero,engine.CurrentActiveDuration);
        Assert.IsNull(engine.Observe(start.AddMinutes(104),TimeSpan.Zero));
        Assert.IsNotNull(engine.Observe(start.AddMinutes(105),TimeSpan.Zero));
    }
}
