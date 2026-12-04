using System;
using System.IO;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class ImportedRuntimeModelTests
{
    [TestMethod]
    public void AllowsOnlyActiveImportedModelAndPackagedResources()
    {
        var session = Guid.NewGuid().ToString("N");
        var model = "https://desktop-pet-avatars.local/model.glb?session=" + session;
        Assert.IsTrue(ImportedRuntimeModel.IsAllowedResource("https://desktop-pet.local/desktop-pet-runtime.html", null));
        Assert.IsTrue(ImportedRuntimeModel.IsAllowedResource(model, session));
        Assert.IsTrue(ImportedRuntimeModel.ShouldAllowResourceRequest(model, session, rendererActive: true));
        Assert.IsFalse(ImportedRuntimeModel.ShouldAllowResourceRequest(model, session, rendererActive: false));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource(model, null));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource(model, Guid.NewGuid().ToString("N")));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("https://desktop-pet-avatars.local/model.glb", session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource(model + "&other=1", session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource(model + "#fragment", session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("https://desktop-pet-avatars.local/catalog.json", session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("https://desktop-pet-avatars.local/other/model.glb?session=" + session, session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("https://desktop-pet-avatars.local.evil.example/model.glb?session=" + session, session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("https://desktop-pet-avatars.local:444/model.glb?session=" + session, session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("https://example.com/model.glb", session));
        Assert.IsFalse(ImportedRuntimeModel.IsAllowedResource("file:///C:/model.glb", session));
    }

    [TestMethod]
    public void RequiresExactCatalogPath()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var id = Guid.NewGuid().ToString("N");
        var directory = Path.Combine(root, id);
        Directory.CreateDirectory(directory);
        try
        {
            var model = Path.Combine(directory, "model.glb");
            File.WriteAllBytes(model, [1, 2, 3]);
            Assert.AreEqual(directory, ImportedRuntimeModel.ResolveDirectory(root, id, model));
            Assert.ThrowsException<InvalidDataException>(() => ImportedRuntimeModel.ResolveDirectory(root, "../bad", model));
            Assert.ThrowsException<InvalidDataException>(() => ImportedRuntimeModel.ResolveDirectory(root, Guid.NewGuid().ToString("N"), model));
            Assert.ThrowsException<InvalidDataException>(() => ImportedRuntimeModel.ResolveDirectory(root, id, null));
        }
        finally { Directory.Delete(root, true); }
    }
}
