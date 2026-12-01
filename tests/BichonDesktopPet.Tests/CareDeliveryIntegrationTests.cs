using System;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CareDeliveryIntegrationTests
{
    [TestMethod]
    public void SuppressedActivityDoesNotConsumeSharedWeatherBudget()
    {
        var start=new DateTimeOffset(2026,11,29,8,0,0,TimeSpan.Zero);
        var rhythm=new ActivityRhythmEngine();
        var gate=new ProactiveCarePolicy();
        rhythm.Observe(start,TimeSpan.Zero,false);
        var now=start.AddHours(1);
        var reminder=rhythm.Observe(now,TimeSpan.Zero,false);
        Assert.IsNotNull(reminder);
        var context=new CareContext(now,true,true,false,false,false,false,false);
        Assert.IsFalse(gate.CanDeliver(reminder!.Type,context));
        Assert.AreEqual(0,gate.Snapshot().Length);
        var weather=new WeatherReminderPolicy().Evaluate(new WeatherSnapshot(now,0,0,null,null,[]),now);
        Assert.IsNotNull(weather);
        context=context with { ChatVisible=false,Busy=true };
        Assert.IsFalse(gate.CanDeliver(weather!.Type,context));
        context=context with { Busy=false,DoNotDisturb=true };
        Assert.IsFalse(gate.CanDeliver(weather.Type,context));
        context=context with { DoNotDisturb=false };
        Assert.IsTrue(gate.CanDeliver(weather.Type,context));
        gate.MarkDelivered(now);
        Assert.IsFalse(gate.CanDeliver(reminder.Type,context));
        now=now.AddMinutes(90);
        reminder=rhythm.Observe(now,TimeSpan.Zero,false);
        Assert.IsNotNull(reminder);
        context=context with { Now=now };
        Assert.IsTrue(gate.CanDeliver(reminder!.Type,context));
        gate.MarkDelivered(now);
        rhythm.MarkDelivered(now);
        Assert.IsNull(rhythm.Observe(now.AddMinutes(1),TimeSpan.Zero,false));
        var restored=new ProactiveCarePolicy();
        restored.Restore(gate.Snapshot(),now);
        context=context with { Now=now.AddHours(3),ReduceFrequency=true };
        Assert.IsFalse(restored.CanDeliver(CareReminderType.ColdWeather,context));
        context=context with { ReduceFrequency=false };
        Assert.IsTrue(restored.CanDeliver(CareReminderType.ColdWeather,context));
        context=context with { Active=null };
        Assert.IsFalse(restored.CanDeliver(CareReminderType.TakeBreak,context));
        Assert.IsTrue(restored.CanDeliver(CareReminderType.ColdWeather,context));
    }
    [TestMethod]
    public void VisibleChatSuppressesProactiveCareDuringVoiceInteractionWithoutConsumingDeliveryBudget()
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var policy = new ProactiveCarePolicy();
        var visibleChat = new CareContext(now, true, true, false, false, false, false, false);
        Assert.IsFalse(policy.CanDeliver(CareReminderType.TakeBreak, visibleChat));
        Assert.IsFalse(policy.CanDeliver(CareReminderType.ColdWeather, visibleChat));
        Assert.AreEqual(0, policy.Snapshot().Length);

        var afterChatClosed = visibleChat with { ChatVisible = false };
        var voiceStillPlaying = afterChatClosed with { Busy = true };
        Assert.IsFalse(policy.CanDeliver(CareReminderType.ColdWeather, voiceStillPlaying));
        Assert.AreEqual(0, policy.Snapshot().Length);
        Assert.IsTrue(policy.CanDeliver(CareReminderType.ColdWeather, afterChatClosed));
        Assert.AreEqual(0, policy.Snapshot().Length);
        policy.MarkDelivered(now);
        Assert.AreEqual(1, policy.Snapshot().Length);
    }

}
