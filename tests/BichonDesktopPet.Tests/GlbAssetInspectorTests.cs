using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class GlbAssetInspectorTests
{
    [TestMethod]
    public void BundledBichonModelIsAValidSelfContainedGlb()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "3d", "bichon-companion.glb");
        var result = GlbAssetInspector.InspectFile(path);
        Assert.IsTrue(result.IsValid, result.Message);
        Assert.IsTrue(result.FileSizeBytes > 0);
        Assert.IsTrue(result.FileSizeBytes <= 20L * 1024 * 1024);
    }

    [TestMethod]
    public void RejectsFileWithInvalidGlbMagic()
    {
        var path = Path.Combine(Path.GetTempPath(), $"desktop-pet-invalid-{Guid.NewGuid():N}.glb");
        try
        {
            File.WriteAllBytes(path, new byte[64]);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "GLB");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsExternalBufferUri()
    {
        const string json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"uri\":\"https://example.invalid/model.bin\",\"byteLength\":4}],\"nodes\":[{}],\"meshes\":[{}],\"accessors\":[{}],\"bufferViews\":[{}]}";
        var path = Path.Combine(Path.GetTempPath(), $"desktop-pet-external-{Guid.NewGuid():N}.glb");
        try
        {
            File.WriteAllBytes(path, CreateGlb(json));
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "外部资源 URI");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static byte[] CreateGlb(string json)
    {
        var rawJson = Encoding.UTF8.GetBytes(json);
        var jsonLength = (rawJson.Length + 3) & ~3;
        var totalLength = 12 + 8 + jsonLength + 8 + 4;
        var bytes = new byte[totalLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8, 4), (uint)totalLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12, 4), (uint)jsonLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16, 4), 0x4E4F534A);
        rawJson.AsSpan().CopyTo(bytes.AsSpan(20));
        bytes.AsSpan(20 + rawJson.Length, jsonLength - rawJson.Length).Fill(0x20);
        var binaryHeader = 20 + jsonLength;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(binaryHeader, 4), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(binaryHeader + 4, 4), 0x004E4942);
        return bytes;
    }
}
