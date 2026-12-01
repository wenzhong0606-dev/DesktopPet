using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.AI;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using BichonDesktopPet.Core.Voice;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class VoiceChatIntegrationTests
{
    [TestMethod]
    public async Task RecognizedTranscriptUsesOwningChatAndCannotCrossRoleOrSession()
    {
        var directory = Path.Combine(Path.GetTempPath(), "DesktopPet.VoiceChat", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var database = Path.Combine(directory, "companions.db");
            var identities = new CompanionIdentityStore(database);
            identities.Initialize();
            var first = identities.EnsureCompanion(new AvatarProfile { Id = "voice-a", Name = "A" });
            var second = identities.EnsureCompanion(new AvatarProfile { Id = "voice-b", Name = "B" });
            var history = new ChatHistoryStore(database);
            history.Initialize();
            var firstSession = history.CreateSession(first.Id);
            var secondSession = history.CreateSession(second.Id);
            var memory = new CompanionMemoryStore(database);
            memory.Initialize();
            memory.SetAutomaticEnabled(first.Id, true);
            memory.SetAutomaticEnabled(second.Id, true);

            var ownerA = first.Id + ":" + firstSession.Id;
            var ownerB = second.Id + ":" + secondSession.Id;
            using var input = new AudioClip(new byte[] { 1, 2 });
            var asr = new FixedRecognitionProvider("我比较喜欢喝冰美式，不喜欢喝奶茶。");
            var authorization = new SpeechUploadAuthorization(input, ownerA);
            var transcript = await new SpeechRecognitionService(asr).RecognizeAsync(input, ownerA, authorization);
            var saved = history.SaveMessage(first.Id, firstSession.Id, "user", transcript);

            Assert.AreEqual(2, memory.ObserveUserMessage(first.Id, saved.Id));
            Assert.AreEqual(2L, memory.Count(first.Id));
            Assert.AreEqual(0L, memory.Count(second.Id));

            var clock = new TestClock(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));
            var growth = new PersonalityGrowthStore(database, clock);
            growth.Initialize();
            growth.SetEnabled(first.Id, true);
            growth.SetEnabled(second.Id, true);
            long SaveGrowthEvidence() => history.SaveMessage(first.Id, firstSession.Id, "user",
                "我希望你回答简洁一点", clock.GetUtcNow()).Id;
            var dayOne = SaveGrowthEvidence();
            Assert.IsFalse(growth.Observe(second.Id, dayOne));
            Assert.IsFalse(growth.Observe(first.Id, dayOne));
            clock.Advance(TimeSpan.FromDays(1));
            Assert.IsFalse(growth.Observe(first.Id, SaveGrowthEvidence()));
            clock.Advance(TimeSpan.FromDays(1));
            Assert.IsTrue(growth.Observe(first.Id, SaveGrowthEvidence()));
            Assert.AreEqual(-1, growth.Read(first.Id).Length);
            Assert.AreEqual(0, growth.Read(second.Id).Length);

            await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
                new SpeechRecognitionService(asr).RecognizeAsync(input, ownerB, authorization));
            await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
                new SpeechRecognitionService(asr).RecognizeAsync(input, first.Id + ":another-session",
                    new SpeechUploadAuthorization(input, ownerA)));
            Assert.AreEqual(1, asr.Calls);

            var tts = new FixedSynthesisProvider();
            var synthesis = new SpeechSynthesisService(tts);
            await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
                synthesis.SynthesizeAsync("你好", ownerB, new SpeechSynthesisAuthorization("你好", ownerA)));
            await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
                synthesis.SynthesizeAsync("你好", first.Id + ":another-session",
                    new SpeechSynthesisAuthorization("你好", ownerA)));
            Assert.AreEqual(0, tts.Calls);
            using var replyAudio = await synthesis.SynthesizeAsync("你好", ownerA,
                new SpeechSynthesisAuthorization("你好", ownerA));
            Assert.AreEqual(1, tts.Calls);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
        public void Advance(TimeSpan elapsed) => Now = Now.Add(elapsed);
    }

    private sealed class FixedRecognitionProvider(string result) : ISpeechRecognitionProvider
    {
        public bool IsConfigured => true;
        public int Calls;
        public Task<string> RecognizeAsync(AudioClip clip, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private sealed class FixedSynthesisProvider : ISpeechSynthesisProvider
    {
        public bool IsConfigured => true;
        public int Calls;
        public Task<AudioClip> SynthesizeAsync(string text, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new AudioClip(new byte[] { 1, 2 }));
        }
    }
}
