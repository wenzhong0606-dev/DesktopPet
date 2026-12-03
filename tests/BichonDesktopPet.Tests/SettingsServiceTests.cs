using System;
using System.Collections.Generic;
using System.IO;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class SettingsServiceTests
{
    private string _testDirectory = null!;

    [TestInitialize]
    public void SetUp()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "BichonDesktopPet.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void SaveAndLoad_RoundTripsUserPreferencesAndCreatesDirectory()
    {
        var settingsPath = Path.Combine(_testDirectory, "nested", "settings.json");
        var service = new SettingsService(settingsPath);
        var expected = new PetSettings
        {
            WindowLeft = 123.5,
            WindowTop = 456.5,
            ActiveAvatarId = "test-avatar",
            Use3DModel = false,
            AlwaysOnTop = false,
            SnowEnabled = false,
            DecorativeLightsEnabled = true,
            MusicEnabled = false,
            ActivityAwarenessEnabled = false,
            AutomaticIpLocationEnabled = true,
            WeatherRemindersEnabled = true,
            PreferredLocation = "上海",
            CachedLocationName = "上海, 中国",
            CachedLocationCity = "上海",
            CachedLocationCountry = "中国",
            CachedLocationLatitude = 31.2304,
            CachedLocationLongitude = 121.4737,
            CachedLocationTimeZoneId = "Asia/Shanghai",
            CachedLocationSource = "manual",
            CachedLocationQuery = "上海",
            CachedLocationUpdatedAtUtc = new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero),
            LastColdWeatherReminderAtUtc = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero),
            LastRainReminderAtUtc = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero),
            LastHeatReminderAtUtc = new DateTimeOffset(2026, 11, 27, 11, 0, 0, TimeSpan.Zero),
            WindowWidth = 280,
            WindowHeight = 360
        };

        Assert.IsTrue(service.Save(expected));
        var actual = service.Load();

        Assert.IsTrue(File.Exists(settingsPath));
        Assert.AreEqual(expected.WindowLeft, actual.WindowLeft);
        Assert.AreEqual(expected.WindowTop, actual.WindowTop);
        Assert.AreEqual(expected.ActiveAvatarId, actual.ActiveAvatarId);
        Assert.AreEqual(expected.Use3DModel, actual.Use3DModel);
        Assert.AreEqual(expected.AlwaysOnTop, actual.AlwaysOnTop);
        Assert.AreEqual(expected.SnowEnabled, actual.SnowEnabled);
        Assert.AreEqual(expected.DecorativeLightsEnabled, actual.DecorativeLightsEnabled);
        Assert.AreEqual(expected.MusicEnabled, actual.MusicEnabled);
        Assert.AreEqual(expected.ActivityAwarenessEnabled, actual.ActivityAwarenessEnabled);
        Assert.AreEqual(expected.AutomaticIpLocationEnabled, actual.AutomaticIpLocationEnabled);
        Assert.AreEqual(expected.WeatherRemindersEnabled, actual.WeatherRemindersEnabled);
        Assert.AreEqual(expected.PreferredLocation, actual.PreferredLocation);
        Assert.AreEqual(expected.CachedLocationName, actual.CachedLocationName);
        Assert.AreEqual(expected.CachedLocationLatitude, actual.CachedLocationLatitude);
        Assert.AreEqual(expected.CachedLocationLongitude, actual.CachedLocationLongitude);
        Assert.AreEqual(expected.CachedLocationSource, actual.CachedLocationSource);
        Assert.AreEqual(expected.CachedLocationUpdatedAtUtc, actual.CachedLocationUpdatedAtUtc);
        Assert.AreEqual(expected.LastColdWeatherReminderAtUtc, actual.LastColdWeatherReminderAtUtc);
        Assert.AreEqual(expected.LastRainReminderAtUtc, actual.LastRainReminderAtUtc);
        Assert.AreEqual(expected.LastHeatReminderAtUtc, actual.LastHeatReminderAtUtc);
    }

    [TestMethod]
    public void CareStateSurvivesSettingsReloadAndResume()
    {
        var path=Path.Combine(_testDirectory,"care.json");
        var now=new DateTimeOffset(2026,11,29,12,0,0,TimeSpan.Zero);
        var settings=new PetSettings
        {
            CarePausedUntilUtc=CareControlCommand.Apply(CareControlAction.Pause,now),
            CareDeliveryHistoryUtc=[now.AddHours(-3),now.AddHours(-1)]
        };
        Assert.IsTrue(new SettingsService(path).Save(settings));
        var loaded=new SettingsService(path).Load();
        Assert.AreEqual(settings.CarePausedUntilUtc,loaded.CarePausedUntilUtc);
        CollectionAssert.AreEqual(settings.CareDeliveryHistoryUtc,loaded.CareDeliveryHistoryUtc);
        var policy=new ProactiveCarePolicy();
        policy.Restore(loaded.CareDeliveryHistoryUtc,now);
        Assert.IsFalse(policy.CanDeliver(CareReminderType.TakeBreak,new CareContext(now,false,true,false,false,false,false,false)));
        loaded.CarePausedUntilUtc=CareControlCommand.Apply(CareControlAction.Resume,now);
        Assert.IsTrue(new SettingsService(path).Save(loaded));
        Assert.IsNull(new SettingsService(path).Load().CarePausedUntilUtc);
    }

    [TestMethod]
    public void Load_WhenFileDoesNotExist_ReturnsDefaults()
    {
        var settingsPath = Path.Combine(_testDirectory, "not-created.json");
        var service = new SettingsService(settingsPath);

        var settings = service.Load();

        Assert.IsTrue(settings.AlwaysOnTop);
        Assert.IsTrue(settings.SnowEnabled);
        Assert.IsTrue(settings.DecorativeLightsEnabled);
        Assert.IsFalse(settings.MusicEnabled);
        Assert.IsTrue(settings.ActivityAwarenessEnabled);
        Assert.IsNull(settings.Use3DModel);
    }

    [TestMethod]
    public void Load_WhenOlderSettingsFileHasNoAvatarId_DefaultsToBichon()
    {
        var settingsPath = Path.Combine(_testDirectory, "legacy-settings.json");
        File.WriteAllText(settingsPath, "{\"AlwaysOnTop\":false}");
        var service = new SettingsService(settingsPath);

        var settings = service.Load();

        Assert.IsFalse(settings.AlwaysOnTop);
        Assert.AreEqual("bichon", settings.ActiveAvatarId);
        Assert.IsNull(settings.CarePausedUntilUtc);
        Assert.AreEqual(0, settings.CareDeliveryHistoryUtc.Length);
    }

    [TestMethod]
    public void Load_WhenJsonIsCorrupt_ReturnsDefaultsAndReportsFailure()
    {
        var settingsPath = Path.Combine(_testDirectory, "settings.json");
        File.WriteAllText(settingsPath, "{ this is not valid JSON");
        var loggedMessages = new List<string>();
        var service = new SettingsService(settingsPath, (message, _) => loggedMessages.Add(message));

        var settings = service.Load();

        Assert.IsTrue(settings.AlwaysOnTop);
        Assert.IsTrue(settings.SnowEnabled);
        Assert.IsTrue(settings.DecorativeLightsEnabled);
        Assert.IsFalse(settings.MusicEnabled);
        Assert.AreEqual(1, loggedMessages.Count);
        StringAssert.Contains(loggedMessages[0], "Unable to read");
    }
    [TestMethod]
    public void Save_WhenTargetIsDirectory_ReportsFailureWithoutThrowing()
    {
        var loggedMessages = new List<string>();
        var service = new SettingsService(_testDirectory, (message, _) => loggedMessages.Add(message));

        Assert.IsFalse(service.Save(new PetSettings()));

        Assert.AreEqual(1, loggedMessages.Count);
        StringAssert.Contains(loggedMessages[0], "Unable to save");
    }


    [TestMethod]
    public void Save_LeavesUnrelatedTemporaryFileUntouched()
    {
        var path = Path.Combine(_testDirectory, "settings.json");
        File.WriteAllText(path + ".tmp", "unrelated");
        var service = new SettingsService(path);
        Assert.IsTrue(service.Save(new PetSettings { ActiveAvatarId = "custom" }));
        Assert.AreEqual("custom", service.Load().ActiveAvatarId);
        Assert.AreEqual("unrelated", File.ReadAllText(path + ".tmp"));
        Assert.AreEqual(1, Directory.GetFiles(_testDirectory, "*.tmp").Length);
    }

    [TestMethod]
    public void Save_FailedReplacementCleansOwnTemporaryFile()
    {
        var path = Path.Combine(_testDirectory, "settings.json");
        Directory.CreateDirectory(path);
        Assert.IsFalse(new SettingsService(path).Save(new PetSettings()));
        Assert.IsTrue(Directory.Exists(path));
        Assert.AreEqual(0, Directory.GetFiles(_testDirectory, "*.tmp").Length);
    }

    [TestMethod]
    public void Load_CorruptSettingsNeverRestoreNetworkConsentFromStaleTemporaryFile()
    {
        var path = Path.Combine(_testDirectory, "settings.json");
        File.WriteAllText(path, "{broken");
        File.WriteAllText(path + ".tmp", "{\"AutomaticIpLocationEnabled\":true,\"WeatherRemindersEnabled\":true}");
        var loaded = new SettingsService(path).Load();
        Assert.IsFalse(loaded.AutomaticIpLocationEnabled);
        Assert.IsFalse(loaded.WeatherRemindersEnabled);
    }
}
