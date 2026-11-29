using System;
using System.IO;
using System.Linq;
using BichonDesktopPet.Core.AI;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class MemoryContextLifecycleTests
{
    [TestMethod]
    public void ManagementChangesAreReflectedInFreshContextWithoutAffectingOtherRole()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.MemoryContext",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var avatar=new AvatarProfile { Id="a",Name="A" };
            var otherAvatar=new AvatarProfile { Id="b",Name="B" };
            var a=identities.EnsureCompanion(avatar);
            var b=identities.EnsureCompanion(otherAvatar);
            var store=new CompanionMemoryStore(path);
            store.Initialize();
            store.SetRetrievalEnabled(a.Id,true);
            store.SetRetrievalEnabled(b.Id,true);
            store.Save(a.Id,"咖啡","用户偏好甲标记");
            store.Save(b.Id,"咖啡","用户偏好乙标记");
            string Context(CompanionIdentity identity,AvatarProfile profile) =>
                string.Join("\n",ChatContextBuilder.BuildMessages(identity,profile,PetBehaviorState.Idle,[],relevantMemories:store.Retrieve(identity.Id,"咖啡")).Select(x=>x.Content));
            StringAssert.Contains(Context(a,avatar),"甲标记");
            Assert.IsFalse(Context(a,avatar).Contains("乙标记"));
            store.Save(a.Id,"咖啡","用户偏好新标记");
            StringAssert.Contains(Context(a,avatar),"新标记");
            Assert.IsFalse(Context(a,avatar).Contains("甲标记"));
            Assert.IsTrue(store.SetArchived(a.Id,"咖啡",true));
            Assert.IsFalse(Context(a,avatar).Contains("新标记"));
            Assert.IsTrue(store.SetArchived(a.Id,"咖啡",false));
            StringAssert.Contains(Context(a,avatar),"新标记");
            Assert.IsTrue(store.SetExpiry(a.Id,"咖啡",DateTimeOffset.UtcNow.AddDays(-1)));
            Assert.IsFalse(Context(a,avatar).Contains("新标记"));
            Assert.IsTrue(store.SetExpiry(a.Id,"咖啡",null));
            store.SetRetrievalEnabled(a.Id,false);
            Assert.IsFalse(Context(a,avatar).Contains("新标记"));
            store.SetRetrievalEnabled(a.Id,true);
            StringAssert.Contains(Context(a,avatar),"新标记");
            Assert.IsTrue(store.Delete(a.Id,"咖啡"));
            Assert.IsFalse(Context(a,avatar).Contains("新标记"));
            store.Save(a.Id,"咖啡","用户偏好清空标记");
            Assert.AreEqual(1,store.Clear(a.Id));
            Assert.IsFalse(Context(a,avatar).Contains("清空标记"));
            StringAssert.Contains(Context(b,otherAvatar),"乙标记");
            Assert.AreEqual(1L,store.Count(b.Id));
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
}
