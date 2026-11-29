using System;
using System.IO;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CompanionArchiveRecoveryTests
{
    [TestMethod]
    public void ArchiveAndRestoreAcrossReopenPreservesCompanionState()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.ArchiveRecovery",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var clock=new MutableClock(new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.Zero));
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var avatar=new AvatarProfile { Id="a",Name="A" };
            var a=identities.EnsureCompanion(avatar,clock.Now);
            var b=identities.EnsureCompanion(new AvatarProfile { Id="b",Name="B" },clock.Now);
            var history=new ChatHistoryStore(path);
            history.Initialize();
            var session=history.CreateSession(a.Id);
            var memory=new CompanionMemoryStore(path,clock);
            memory.Initialize();
            memory.Save(a.Id,"咖啡","用户喜欢咖啡");
            memory.Save(b.Id,"咖啡","用户不喜欢咖啡");
            memory.SetAutomaticEnabled(a.Id,true);
            memory.SetRetrievalEnabled(a.Id,true);
            var growth=new PersonalityGrowthStore(path,clock);
            growth.Initialize();
            growth.SetEnabled(a.Id,true);
            for(int i=0;i<3;i++)
            {
                clock.Now=clock.Now.AddDays(1);
                growth.Observe(a.Id,history.SaveMessage(a.Id,session.Id,"user","我希望你回答简洁一点",clock.Now).Id);
            }
            Assert.AreEqual(-1,growth.Read(a.Id).Length);
            identities.RecordInteraction(a.Id,"pet_clicked");
            identities.ArchiveByAvatarId("a",clock.Now);
            Assert.IsNull(identities.GetByAvatarId("a"));
            Assert.AreEqual(b.Id,identities.GetByAvatarId("b")!.Id);
            var reopened=new CompanionIdentityStore(path);
            reopened.Initialize();
            Assert.IsNull(reopened.GetByAvatarId("a"));
            var restored=reopened.EnsureCompanion(new AvatarProfile { Id="a",Name="A restored" },clock.Now);
            Assert.AreEqual(a.Id,restored.Id);
            Assert.AreEqual(a.CreatedAtUtc,restored.CreatedAtUtc);
            Assert.AreEqual("A restored",restored.DisplayName);
            Assert.AreEqual(1,reopened.GetRecentInteractions(a.Id).Count);
            var reopenedHistory=new ChatHistoryStore(path);
            reopenedHistory.Initialize();
            Assert.AreEqual(3,reopenedHistory.GetMessagePage(a.Id,session.Id).Messages.Count);
            var reopenedMemory=new CompanionMemoryStore(path,clock);
            reopenedMemory.Initialize();
            Assert.IsTrue(reopenedMemory.IsAutomaticEnabled(a.Id));
            Assert.IsTrue(reopenedMemory.IsRetrievalEnabled(a.Id));
            Assert.AreEqual("用户喜欢咖啡",reopenedMemory.Retrieve(a.Id,"咖啡")[0].Content);
            Assert.AreEqual("用户不喜欢咖啡",reopenedMemory.GetPage(b.Id)[0].Content);
            var reopenedGrowth=new PersonalityGrowthStore(path,clock);
            reopenedGrowth.Initialize();
            Assert.IsTrue(reopenedGrowth.Read(a.Id).Enabled);
            Assert.AreEqual(-1,reopenedGrowth.Read(a.Id).Length);
            Assert.AreEqual(1,reopenedGrowth.RecentChanges(a.Id).Count);
            Assert.AreEqual(0,reopenedGrowth.Read(b.Id).Length);
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
    private sealed class MutableClock(DateTimeOffset now):TimeProvider
    {
        public DateTimeOffset Now {get;set;}=now;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
}
