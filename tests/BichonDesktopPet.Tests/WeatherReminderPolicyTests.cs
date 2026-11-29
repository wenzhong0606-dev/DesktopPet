using System;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class WeatherReminderPolicyTests
{
    [TestMethod]
    public void Evaluate_ColdFrontSuggestsAddingClothes()
    {
        var now = new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
        var snapshot = new WeatherSnapshot(now, 18, 17, 0, 1,
        [
            new WeatherHour(now.AddHours(2), 11, 9, 5, 0),
            new WeatherHour(now.AddHours(4), 10, 8, 10, 0)
        ]);

        var alert = new WeatherReminderPolicy().Evaluate(snapshot, now);

        Assert.IsNotNull(alert);
        Assert.AreEqual(CareReminderType.ColdWeather, alert!.Type);
    }

    [TestMethod]
    public void Evaluate_RainForecastSuggestsUmbrella()
    {
        var now = new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
        var snapshot = new WeatherSnapshot(now, 22, 22, 10, 2,
        [
            new WeatherHour(now.AddHours(1), 22, 22, 75, 0.4)
        ]);

        var alert = new WeatherReminderPolicy().Evaluate(snapshot, now);

        Assert.IsNotNull(alert);
        Assert.AreEqual(CareReminderType.RainExpected, alert!.Type);
    }

    [TestMethod]
    public void Evaluate_StaleOrMissingForecastDoesNotRemind()
    {
        var now = new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
        var stale = new WeatherSnapshot(now.AddHours(-3), 0, 0, 100, 65, []);
        var missing = new WeatherSnapshot(now, null, null, null, null, []);

        Assert.IsNull(new WeatherReminderPolicy().Evaluate(stale, now));
        Assert.IsNull(new WeatherReminderPolicy().Evaluate(missing, now));
    }

    [TestMethod]
    public void Evaluate_InvalidValuesAndFutureSnapshotsDoNotRemind()
    {
        var now = new DateTimeOffset(2026, 11, 29, 8, 0, 0, TimeSpan.Zero);
        var policy = new WeatherReminderPolicy();
        Assert.IsNull(policy.Evaluate(new WeatherSnapshot(now, -999, 999, null, null,
            [new WeatherHour(now.AddHours(1), double.NaN, double.PositiveInfinity, 101, null)]), now));
        Assert.IsNull(policy.Evaluate(new WeatherSnapshot(now.AddSeconds(1), 0, 0, null, null, []), now));
        Assert.IsNull(policy.Evaluate(new WeatherSnapshot(now.AddHours(-2).AddSeconds(-1), 0, 0, null, null, []), now));
        Assert.IsNotNull(policy.Evaluate(new WeatherSnapshot(now.AddHours(-2), 0, 0, null, null, []), now));
    }

    [TestMethod]
    public void Evaluate_ExpiredAndDistantForecastHoursDoNotRemind()
    {
        var now = new DateTimeOffset(2026, 11, 29, 8, 0, 0, TimeSpan.Zero);
        var snapshot = new WeatherSnapshot(now, 22, 22, null, null,
        [
            new WeatherHour(now.AddMinutes(-1), 0, 0, 100, 1),
            new WeatherHour(now.AddHours(3).AddSeconds(1), 22, 22, 100, 1),
            new WeatherHour(now.AddHours(6).AddSeconds(1), 0, 0, 100, 1)
        ]);
        Assert.IsNull(new WeatherReminderPolicy().Evaluate(snapshot, now));
    }
}
