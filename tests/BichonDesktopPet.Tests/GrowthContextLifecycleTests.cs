using System;
using System.IO;
using System.Linq;
using BichonDesktopPet.Core.AI;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class GrowthContextLifecycleTests
{
    [TestMethod]
    public void PauseRollbackAndResetChangeOnlyGrowthContext()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.GrowthLifecycle",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var clock=new MutableClock(new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.Zero));
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var avatar=new AvatarProfile { Id="a",Name="A",Persona=new PersonaProfile { SpeechStyle="cute" } };
            var a=identities.EnsureCompanion(avatar);
            var b=identities.EnsureCompanion(new AvatarProfile { Id="b",Name="B" });
            var history=new ChatHistoryStore(path);
            history.Initialize();
            var sa=history.CreateSession(a.Id);
            var sb=history.CreateSession(b.Id);
            var memory=new CompanionMemoryStore(path,clock);
            memory.Initialize();
            memory.Save(a.Id,"咖啡","用户喜欢咖啡");
            memory.SetRetrievalEnabled(a.Id,true);
            var growth=new PersonalityGrowthStore(path,clock);
            growth.Initialize();
            growth.SetEnabled(a.Id,true);
            growth.SetEnabled(b.Id,true);
            long last=0;
            for(int i=0;i<3;i++)
            {
                clock.Now=clock.Now.AddDays(1);
                last=history.SaveMessage(a.Id,sa.Id,"user","我希望你回答简洁一点",clock.Now).Id;
                growth.Observe(a.Id,last);
                growth.Observe(b.Id,history.SaveMessage(b.Id,sb.Id,"user","我希望你回答详细一点",clock.Now).Id);
            }
            Assert.AreEqual(-1,growth.Read(a.Id).Length);
            Assert.AreEqual(1,growth.Read(b.Id).Length);
            string Context()=>string.Join("\n",ChatContextBuilder.BuildMessages(a,avatar,PetBehaviorState.Idle,[],relevantMemories:memory.Retrieve(a.Id,"咖啡"),growth:growth.Read(a.Id)).Select(x=>x.Content));
            StringAssert.Contains(Context(),"【渐进表达倾向】");
            StringAssert.Contains(Context(),"咖啡");
            growth.SetEnabled(a.Id,false);
            Assert.IsFalse(Context().Contains("【渐进表达倾向】"));
            StringAssert.Contains(Context(),"咖啡");
            Assert.AreEqual(-1,growth.Read(a.Id).Length);
            clock.Now=clock.Now.AddDays(1);
            var paused=history.SaveMessage(a.Id,sa.Id,"user","我希望你回答简洁一点",clock.Now).Id;
            Assert.IsFalse(growth.Observe(a.Id,paused));
            growth.SetEnabled(a.Id,true);
            Assert.IsFalse(growth.Observe(a.Id,paused));
            StringAssert.Contains(Context(),"【渐进表达倾向】");
            Assert.IsTrue(growth.RollbackLast(a.Id));
            Assert.AreEqual(0,growth.Read(a.Id).Length);
            Assert.IsFalse(growth.Observe(a.Id,last));
            for(int i=0;i<3;i++)
            {
                clock.Now=clock.Now.AddDays(1);
                last=history.SaveMessage(a.Id,sa.Id,"user","我希望你回答简洁一点",clock.Now).Id;
                growth.Observe(a.Id,last);
            }
            Assert.AreEqual(-1,growth.Read(a.Id).Length);
            growth.Reset(a.Id);
            var reopened=new PersonalityGrowthStore(path,clock);
            reopened.Initialize();
            Assert.AreEqual(0,reopened.Read(a.Id).Length);
            Assert.AreEqual(0,reopened.RecentChanges(a.Id).Count);
            Assert.IsFalse(reopened.Observe(a.Id,last));
            Assert.IsTrue(reopened.Read(a.Id).Enabled);
            Assert.AreEqual(1,reopened.Read(b.Id).Length);
            Assert.AreEqual(1L,memory.Count(a.Id));
            Assert.AreEqual(7,history.GetMessagePage(a.Id,sa.Id).Messages.Count);
            Assert.AreEqual(a.CorePersonalityJson,identities.GetByAvatarId("a")!.CorePersonalityJson);
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
    private sealed class MutableClock(DateTimeOffset now):TimeProvider
    {
        public DateTimeOffset Now {get;set;}=now;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
}
