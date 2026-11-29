using System;
using System.IO;
using System.Linq;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class ChatTransactionRecoveryTests
{
    [TestMethod]
    public void FailedSessionUpdateRollsBackMessageAndAllowsRetry()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.ChatRecovery",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var id=identities.EnsureCompanion(new AvatarProfile { Id="a",Name="A" }).Id;
            var history=new ChatHistoryStore(path);
            history.Initialize();
            var session=history.CreateSession(id);
            using(var connection=new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                connection.Open();
                using var command=connection.CreateCommand();
                command.CommandText="CREATE TRIGGER fail_session_update BEFORE UPDATE ON chat_sessions BEGIN SELECT RAISE(ABORT,'injected failure'); END;";
                command.ExecuteNonQuery();
                Assert.ThrowsException<SqliteException>(()=>history.SaveMessage(id,session.Id,"user","测试消息"));
                Assert.AreEqual(0,history.GetMessagePage(id,session.Id).Messages.Count);
                Assert.AreEqual(session.Title,history.GetSessions(id).Single().Title);
                command.CommandText="DROP TRIGGER fail_session_update;";
                command.ExecuteNonQuery();
            }
            var reopened=new ChatHistoryStore(path);
            reopened.Initialize();
            reopened.SaveMessage(id,session.Id,"user","测试消息");
            Assert.AreEqual(1,reopened.GetMessagePage(id,session.Id).Messages.Count);
            Assert.AreEqual("测试消息",reopened.GetSessions(id).Single().Title);
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }

    [TestMethod]
    public void IndependentStoresPreserveMessagesAcrossConcurrentWrites()
    {
        var directory=Path.Combine(Path.GetTempPath(),"DesktopPet.ChatConcurrent",Guid.NewGuid().ToString("N"));
        try
        {
            var path=Path.Combine(directory,"companions.db");
            var identities=new CompanionIdentityStore(path);
            identities.Initialize();
            var id=identities.EnsureCompanion(new AvatarProfile { Id="a",Name="A" }).Id;
            var history=new ChatHistoryStore(path);
            history.Initialize();
            var session=history.CreateSession(id);
            var writers = Enumerable.Range(0,12).Select(_ =>
            {
                var writer = new ChatHistoryStore(path);
                writer.Initialize();
                return writer;
            }).ToArray();
            System.Threading.Tasks.Parallel.For(0, writers.Length, i =>
                writers[i].SaveMessage(id,session.Id,"user","消息"+i));
            var messages=history.GetMessagePage(id,session.Id).Messages;
            Assert.AreEqual(12,messages.Count);
            Assert.AreEqual(12,messages.Select(m=>m.Content).Distinct().Count());
        }
        finally { if(Directory.Exists(directory))Directory.Delete(directory,true); }
    }
}
