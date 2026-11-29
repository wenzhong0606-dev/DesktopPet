using System;
using System.IO;
using System.Linq;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class CarePreferenceIntegrationTests
{
    [TestMethod]
    public void CarePreferencesAreScopedAndRequireBothConsents()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.CarePreferences",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var a=identities.EnsureCompanion(new AvatarProfile { Id="a",Name="A" }).Id;
            var b=identities.EnsureCompanion(new AvatarProfile { Id="b",Name="B" }).Id;
            var store=new CompanionMemoryStore(path);
            store.Initialize();
            var history=new ChatHistoryStore(path);
            history.Initialize();
            store.SetAutomaticEnabled(a,true);
            store.SetRetrievalEnabled(a,true);
            store.SetAutomaticEnabled(b,true);
            store.SetRetrievalEnabled(b,true);
            var session=history.CreateSession(a);
            foreach(var content in new[]{"以后少提醒我一点","以后提醒我时简短一点","我今天很忙","我喜欢咖啡"})
            {
                var message=history.SaveMessage(a,session.Id,"user",content);
                Assert.AreEqual(1,store.ObserveUserMessage(a,message.Id));
            }
            Assert.AreEqual(3,store.ReadCarePreferences(a).Count);
            Assert.AreEqual(0,store.ReadCarePreferences(b).Count);
            store.SetRetrievalEnabled(a,false);
            Assert.AreEqual(0,store.ReadCarePreferences(a).Count);
            store.SetRetrievalEnabled(a,true);
            store.SetAutomaticEnabled(a,false);
            Assert.AreEqual(0,store.ReadCarePreferences(a).Count);
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
}
