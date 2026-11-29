using System;
using System.IO;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class LegacyCompanionUpgradeTests
{
    [TestMethod]
    public void LegacyMemorySchemaUpgradesWithoutChangingIdentityHistoryOrConsent()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.LegacyUpgrade",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var avatar=new AvatarProfile { Id="a",Name="A" };
            var a=identities.EnsureCompanion(avatar);
            var b=identities.EnsureCompanion(new AvatarProfile { Id="b",Name="B" });
            var history=new ChatHistoryStore(path);
            history.Initialize();
            var session=history.CreateSession(a.Id);
            var message=history.SaveMessage(a.Id,session.Id,"user","我喜欢咖啡");
            using(var connection=new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                connection.Open();
                using var command=connection.CreateCommand();
                command.CommandText="""
                    CREATE TABLE companion_memories(
                      companion_id TEXT NOT NULL,topic TEXT COLLATE NOCASE NOT NULL,content TEXT NOT NULL,
                      updated_at_utc TEXT NOT NULL,PRIMARY KEY(companion_id,topic),
                      FOREIGN KEY(companion_id) REFERENCES companions(companion_id) ON DELETE CASCADE);
                    INSERT INTO companion_memories VALUES($a,'咖啡','用户喜欢咖啡','2026-11-28T10:00:00.0000000+00:00');
                    INSERT INTO companion_memories VALUES($b,'咖啡','用户不喜欢咖啡','2026-11-28T10:00:00.0000000+00:00');
                    """;
                command.Parameters.AddWithValue("$a",a.Id);
                command.Parameters.AddWithValue("$b",b.Id);
                command.ExecuteNonQuery();
            }
            var memory=new CompanionMemoryStore(path);
            memory.Initialize();
            memory.Initialize();
            var growth=new PersonalityGrowthStore(path);
            growth.Initialize();
            growth.Initialize();
            Assert.AreEqual(a.Id,identities.EnsureCompanion(avatar).Id);
            Assert.AreEqual(message.Id,history.GetMessagePage(a.Id,session.Id).Messages[0].Id);
            Assert.AreEqual("用户喜欢咖啡",memory.GetPage(a.Id)[0].Content);
            Assert.AreEqual("manual",memory.GetPage(a.Id)[0].Source);
            Assert.AreEqual("用户不喜欢咖啡",memory.GetPage(b.Id)[0].Content);
            Assert.IsFalse(memory.IsAutomaticEnabled(a.Id));
            Assert.IsFalse(memory.IsRetrievalEnabled(a.Id));
            Assert.IsFalse(memory.IsCloudEnhancedEnabled(a.Id));
            Assert.IsFalse(memory.IsOpenPreferenceEnabled(a.Id));
            Assert.IsFalse(memory.IsSemanticEnabled(a.Id));
            Assert.IsFalse(growth.Read(a.Id).Enabled);
            Assert.AreEqual(0,memory.Retrieve(a.Id,"咖啡").Count);
            memory.SetAutomaticEnabled(a.Id,true);
            memory.SetRetrievalEnabled(a.Id,true);
            growth.SetEnabled(a.Id,true);
            Assert.AreEqual(0,memory.ObserveUserMessage(a.Id,message.Id));
            Assert.IsFalse(growth.Observe(a.Id,message.Id));
            Assert.AreEqual(1,memory.Retrieve(a.Id,"咖啡").Count);
            Assert.AreEqual(0,memory.Retrieve(b.Id,"咖啡").Count);
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
}
