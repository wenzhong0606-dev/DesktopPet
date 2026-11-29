using System;
using System.IO;
using System.Linq;
using BichonDesktopPet.Core.AI;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CompanionLifecycleIntegrationTests
{
    [TestMethod]
    public void SwitchingAndReopeningPreserveIndependentRoleStateAndConsent()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.Lifecycle",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var clock=new MutableClock(new DateTimeOffset(2026,11,29,10,0,0,TimeSpan.Zero));
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var avatarA=new AvatarProfile { Id="a",Name="A",Persona=new PersonaProfile { SpeechStyle="cute" } };
            var avatarB=new AvatarProfile { Id="b",Name="B" };
            var a=identities.EnsureCompanion(avatarA);
            var b=identities.EnsureCompanion(avatarB);
            Assert.AreNotEqual(a.Id,b.Id);
            var history=new ChatHistoryStore(path);
            history.Initialize();
            var memory=new CompanionMemoryStore(path,clock);
            memory.Initialize();
            var growth=new PersonalityGrowthStore(path,clock);
            growth.Initialize();
            memory.SetAutomaticEnabled(a.Id,true);
            memory.SetRetrievalEnabled(a.Id,true);
            growth.SetEnabled(a.Id,true);
            var session=history.CreateSession(a.Id);
            var preference=history.SaveMessage(a.Id,session.Id,"user","我喜欢咖啡",clock.Now);
            Assert.AreEqual(1,memory.ObserveUserMessage(a.Id,preference.Id));
            for(var i=0;i<3;i++)
            {
                clock.Now=clock.Now.AddDays(1);
                var message=history.SaveMessage(a.Id,session.Id,"user","我希望你回答简洁一点",clock.Now);
                growth.Observe(a.Id,message.Id);
                Assert.IsFalse(growth.Observe(b.Id,message.Id));
            }
            Assert.AreEqual(-1,growth.Read(a.Id).Length);
            Assert.AreEqual(0,growth.Read(b.Id).Length);
            Assert.AreEqual(b.Id,identities.EnsureCompanion(avatarB).Id);
            Assert.AreEqual(a.Id,identities.EnsureCompanion(avatarA).Id);
            var reopened=new CompanionIdentityStore(path);
            reopened.Initialize();
            var reopenedMemory=new CompanionMemoryStore(path,clock);
            reopenedMemory.Initialize();
            var reopenedGrowth=new PersonalityGrowthStore(path,clock);
            reopenedGrowth.Initialize();
            Assert.AreEqual(a.CorePersonalityJson,reopened.GetByAvatarId("a")!.CorePersonalityJson);
            Assert.AreEqual(-1,reopenedGrowth.Read(a.Id).Length);
            Assert.AreEqual(1,reopenedMemory.Retrieve(a.Id,"咖啡").Count);
            Assert.AreEqual(0,reopenedMemory.Retrieve(b.Id,"咖啡").Count);
            var context=ChatContextBuilder.BuildMessages(a,avatarA,PetBehaviorState.Idle,[],relevantMemories:reopenedMemory.Retrieve(a.Id,"咖啡"),growth:reopenedGrowth.Read(a.Id));
            StringAssert.Contains(context[0].Content,"咖啡");
            StringAssert.Contains(context[0].Content,"【渐进表达倾向】");
            reopenedMemory.SetRetrievalEnabled(a.Id,false);
            Assert.AreEqual(0,reopenedMemory.Retrieve(a.Id,"咖啡").Count);
            Assert.AreEqual(-1,reopenedGrowth.Read(a.Id).Length);
            reopenedGrowth.Reset(a.Id);
            reopenedMemory.SetRetrievalEnabled(a.Id,true);
            Assert.AreEqual(1,reopenedMemory.Retrieve(a.Id,"咖啡").Count);
            Assert.AreEqual(0,reopenedGrowth.Read(a.Id).Length);
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
    private sealed class MutableClock(DateTimeOffset now):TimeProvider
    {
        public DateTimeOffset Now {get;set;}=now;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
}
