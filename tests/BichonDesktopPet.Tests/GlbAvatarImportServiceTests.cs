using System;
using System.IO;
using System.Text;
using BichonDesktopPet.App.Services;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class GlbAvatarImportServiceTests
{
    private string _root = null!;
    private string _assets = null!;
    private string _userData = null!;
    private string _source = null!;

    [TestInitialize]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "BichonDesktopPet.GlbImportTests", Guid.NewGuid().ToString("N"));
        _assets = Path.Combine(_root, "Assets");
        _userData = Path.Combine(_root, "UserData");
        Directory.CreateDirectory(_assets);
        _source = Path.Combine(_root, "model.glb");
        WriteGlb(_source, CreateMinimalJson(36), 36);
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [TestMethod]
    public void Import_CopiesValidatedGlbAndPersistsModelMetadata()
    {
        var catalog = CreateCatalog();
        var importer = new GlbAvatarImportService(catalog);
        var imported = importer.Import(_source, "测试模型", "dog", "自制 / 已确认拥有使用权");
        var modelPath = catalog.ResolveModelPath(imported.Id);

        Assert.IsFalse(imported.IsBuiltIn);
        Assert.AreEqual("测试模型", imported.Name);
        Assert.IsTrue(imported.Has3DModel);
        Assert.AreEqual("自制 / 已确认拥有使用权", imported.ModelLicense);
        Assert.IsNotNull(modelPath);
        Assert.IsTrue(File.Exists(modelPath));
        Assert.IsNull(catalog.ResolveImagePath(imported.Id));
        Assert.AreNotEqual(Path.GetFullPath(_source), Path.GetFullPath(modelPath));

        var reloaded = CreateCatalog();
        reloaded.Load();
        Assert.IsNotNull(reloaded.ResolveModelPath(imported.Id));
        Assert.AreEqual(imported.ModelPath, reloaded.GetAvatar(imported.Id)!.ModelPath);
        Assert.AreEqual(imported.ModelLicense, reloaded.GetAvatar(imported.Id)!.ModelLicense);
    }

    [TestMethod]
    public void Delete_RemovesImportedModelFileAndCatalogEntry()
    {
        var catalog = CreateCatalog();
        var imported = new GlbAvatarImportService(catalog).Import(_source, "待删除模型", "dog", string.Empty);
        var modelPath = catalog.ResolveModelPath(imported.Id);

        Assert.IsNotNull(modelPath);
        Assert.IsTrue(File.Exists(modelPath));
        Assert.IsTrue(catalog.Delete(imported.Id));
        Assert.IsFalse(File.Exists(modelPath));
        Assert.IsNull(catalog.GetAvatar(imported.Id));
        Assert.AreEqual(1, catalog.GetAvatars().Count);
    }

    [TestMethod]
    public void Import_RejectsExternalBufferUriWithoutCreatingCatalogEntry()
    {
        const string json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"uri\":\"https://example.invalid/model.bin\",\"byteLength\":4}]}";
        WriteGlb(_source, json, 4);
        var catalog = CreateCatalog();
        var importer = new GlbAvatarImportService(catalog);

        Assert.ThrowsException<InvalidDataException>(() => importer.Import(_source, "外链模型", "custom", string.Empty));
        Assert.AreEqual(1, catalog.GetAvatars().Count);
        Assert.IsFalse(Directory.Exists(Path.Combine(catalog.AvatarsDirectory, ".staging")),
            "Rejected imports must remove their temporary staging file and empty staging directory.");
    }

    [TestMethod]
    public void Import_RequiresExplicitConfirmationForLargeButSafeModel()
    {
        WriteGlb(_source, CreateMinimalJson(21 * 1024 * 1024), 21 * 1024 * 1024);
        var catalog = CreateCatalog();
        var importer = new GlbAvatarImportService(catalog);

        var warning = Assert.ThrowsException<GlbResourceWarningException>(
            () => importer.Import(_source, "大模型", "dog", string.Empty));
        Assert.IsTrue(warning.Inspection.IsValid);
        Assert.IsTrue(warning.Inspection.RequiresConfirmation);
        Assert.AreEqual(1, catalog.GetAvatars().Count);
        Assert.IsFalse(Directory.Exists(Path.Combine(catalog.AvatarsDirectory, ".staging")),
            "Declining a resource-warning import must clean its staging file.");

        var imported = importer.Import(_source, "大模型", "dog", string.Empty, allowResourceWarnings: true);
        Assert.IsNotNull(catalog.ResolveModelPath(imported.Id));
        Assert.AreEqual(2, catalog.GetAvatars().Count);
        Assert.IsFalse(Directory.Exists(Path.Combine(catalog.AvatarsDirectory, ".staging")),
            "Successful import must also clean its staging file.");
    }

    [TestMethod]
    public void Import_RejectsNonGlbAndNetworkSharePaths()
    {
        var catalog = CreateCatalog();
        var importer = new GlbAvatarImportService(catalog);
        var textFile = Path.Combine(_root, "model.gltf");
        File.WriteAllText(textFile, "{}");

        Assert.ThrowsException<InvalidDataException>(() => importer.Import(textFile, "JSON", "custom", string.Empty));
        Assert.ThrowsException<InvalidDataException>(() => importer.Import(@"\\server\share\model.glb", "网络", "custom", string.Empty));
        Assert.AreEqual(1, catalog.GetAvatars().Count);
    }

    private AvatarCatalogService CreateCatalog()
    {
        var catalog = new AvatarCatalogService(_assets, _userData);
        catalog.Load();
        return catalog;
    }

    private static string CreateMinimalJson(int binaryLength) =>
        "{\"asset\":{\"version\":\"2.0\"}," +
        "\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
        "\"bufferViews\":[{\"byteLength\":36}]," +
        "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
        "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
        "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";

    private static void WriteGlb(string path, string json, int binaryLength)
    {
        var rawJson = Encoding.UTF8.GetBytes(json);
        var jsonLength = (rawJson.Length + 3) & ~3;
        var totalLength = 12L + 8 + jsonLength + 8 + binaryLength;
        using var stream = File.Create(path);
        Span<byte> header = stackalloc byte[12];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(header[..4], 0x46546C67);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(header[4..8], 2);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(header[8..12], checked((uint)totalLength));
        stream.Write(header);
        Span<byte> chunkHeader = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[..4], checked((uint)jsonLength));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[4..8], 0x4E4F534A);
        stream.Write(chunkHeader);
        stream.Write(rawJson);
        for (var i = rawJson.Length; i < jsonLength; i++) stream.WriteByte(0x20);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[..4], checked((uint)binaryLength));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[4..8], 0x004E4942);
        stream.Write(chunkHeader);
        stream.SetLength(totalLength);
    }
}
