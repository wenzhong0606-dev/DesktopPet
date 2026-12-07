using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class GlbAssetInspectorTests
{
    [TestMethod]
    public void BundledProductionLodsPassTheBundledRuntimeInspector()
    {
        foreach (var name in new[] { "desktop_pet_runtime_lod0.glb", "desktop_pet_runtime_lod1.glb" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "3d", "runtime", name);
            var inspection = GlbAssetInspector.InspectBundledRuntimeAsset(path);
            Assert.IsTrue(inspection.IsValid, name + ": " + inspection.Message);
            Assert.AreEqual(680, inspection.AnimationChannelCount, name + " animation channel count changed.");
        }
    }

    [TestMethod]
    public void AcceptsSparseAccessorWithAllUnsignedIndexWidthsAndNoBaseBufferView()
    {
        foreach (var componentType in new[] { 5121, 5123, 5125 })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteSparseAccessorGlb(path, [0, 1, 2], componentType);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsTrue(result.IsValid, $"componentType={componentType}: {result.Message}");
                Assert.AreEqual(3, result.VertexCount);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsSparseAccessorIndicesOutsideAccessorRange()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteSparseAccessorGlb(path, [0, 1, 3], 5121);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "严格递增");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsSparseAccessorDuplicateOrUnsortedIndices()
    {
        foreach (var indices in new[] { new uint[] { 0, 1, 1 }, new uint[] { 2, 1, 0 } })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteSparseAccessorGlb(path, indices, 5121);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, "严格递增");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsStridedSparseAccessorIndexBufferView()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteSparseAccessorGlb(path, [0, 1, 2], 5121, indicesByteStride: 4);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "不能声明 byteStride");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void UserImportRetainsThe512AnimationChannelHardLimit()
    {
        var path = NewTemporaryPath();
        try
        {
            var channels = new StringBuilder();
            for (var index = 0; index < 680; index++)
            {
                if (index > 0) channels.Append(',');
                channels.Append("{\"sampler\":0,\"target\":{\"node\":0,\"path\":\"translation\"}}");
            }

            const int binaryLength = 84;
            var json = "{\"asset\":{\"version\":\"2.0\"}," +
                "\"buffers\":[{\"byteLength\":84}]," +
                "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":12},{\"byteOffset\":48,\"byteLength\":36}]," +
                "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
                "{\"bufferView\":1,\"componentType\":5126,\"count\":3,\"type\":\"SCALAR\"}," +
                "{\"bufferView\":2,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
                "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
                "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"skins\":[],\"textures\":[],\"images\":[]," +
                "\"animations\":[{\"samplers\":[{\"input\":1,\"output\":2}],\"channels\":[" + channels + "]}]}";
            WriteGlbWithPayload(path, json, new byte[binaryLength]);

            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "512");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsTriangleCountAbove500000()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteTriangleLimitGlb(path);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "500,000");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsGeometryMemoryAbove256MiB()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteLargeGeometryBudgetGlb(path, customAttributeCount: 16, includeImages: false);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "几何 GPU 缓冲区超过 256 MiB");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsCombinedTextureAndGeometryMemoryAbove384MiB()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteLargeGeometryBudgetGlb(path, customAttributeCount: 11, includeImages: true);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "总量超过 384 MiB");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsMoreThan256JointsInOneSkin()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteSkinBudgetGlb(path, skinCount: 1, jointsPerSkin: 257);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "单个骨架 256");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsMoreThan512JointsAcrossSkins()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteSkinBudgetGlb(path, skinCount: 3, jointsPerSkin: 256);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "总关节数量超过 512");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsAnimationKeyframesAbove500000()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteAnimationKeyframeBudgetGlb(path);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "500,000");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsMoreThan32MorphTargetsOnOnePrimitive()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteMorphTargetBudgetGlb(path, primitiveCount: 1, targetsPerPrimitive: 33);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "单个图元 Morph Target 数量超过 32");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsMoreThan256MorphTargetsAcrossPrimitives()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteMorphTargetBudgetGlb(path, primitiveCount: 9, targetsPerPrimitive: 29);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "总 Morph Target 数量超过 256");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void ValidatesInverseBindMatrixAccessorLayout()
    {
        foreach (var (type, count, shouldPass) in new[]
        {
            ("MAT4", 1, true),
            ("VEC4", 1, false),
            ("MAT4", 2, false)
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteSkinInverseBindMatricesGlb(path, type, count);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.AreEqual(shouldPass, result.IsValid, result.Message);
                if (!shouldPass)
                    StringAssert.Contains(result.Message, "FLOAT MAT4");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsSkinNodeWithoutMeshAndInvalidSkeletonRoot()
    {
        foreach (var (nodeHasMesh, skeletonIndex) in new[] { (false, 1), (true, 8) })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteSkinNodeGlb(path, nodeHasMesh, skeletonIndex);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, nodeHasMesh ? "骨架根节点" : "带骨架的模型节点");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsInvalidMorphTargetAttributeSemanticsAndTypes()
    {
        foreach (var (semantic, type) in new[] { ("POSITION", "VEC4"), ("_CUSTOM0", "VEC3") })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteMorphTargetBudgetGlb(path, primitiveCount: 1, targetsPerPrimitive: 1,
                    targetSemantic: semantic, targetType: type);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, "Morph Target 仅支持 FLOAT VEC3");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void ValidatesAnimationOutputTypeInterpolationAndCubicSplineCount()
    {
        foreach (var (outputType, interpolation, outputCount, shouldPass) in new[]
        {
            ("VEC3", "LINEAR", 2, true),
            ("VEC4", "LINEAR", 2, false),
            ("VEC3", "BEZIER", 2, false),
            ("VEC3", "CUBICSPLINE", 2, false),
            ("VEC3", "CUBICSPLINE", 6, true)
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteAnimationCompatibilityGlb(path, outputType, interpolation, outputCount);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.AreEqual(shouldPass, result.IsValid, result.Message);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsDenseIndexValuesOutsidePositionAccessor()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteIndexedModelGlb(path, [0, 1, 3], sparse: false);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "索引值超出 POSITION 顶点范围");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void ValidatesSparseIndexAccessorValues()
    {
        foreach (var (indices, shouldPass) in new[]
        {
            (new uint[] { 0, 1, 2 }, true),
            (new uint[] { 0, 1, 3 }, false)
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteIndexedModelGlb(path, indices, sparse: true);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.AreEqual(shouldPass, result.IsValid, result.Message);
                if (!shouldPass)
                    StringAssert.Contains(result.Message, "索引值超出 POSITION 顶点范围");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsAccessorWithoutBufferViewOrSparseData()
    {
        const string json = """{"asset":{"version":"2.0"},"buffers":[{"byteLength":36}],"bufferViews":[{"byteLength":36}],"accessors":[{"componentType":5126,"count":3,"type":"VEC3"}],"meshes":[{"primitives":[{"attributes":{"POSITION":0}}]}],"nodes":[{"mesh":0}],"materials":[],"animations":[],"skins":[],"textures":[],"images":[]}""";
        var path = NewTemporaryPath();
        try
        {
            WriteGlb(path, json, 36);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "必须声明 Sparse 数据");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void AcceptsAcyclicNodeHierarchyAndValidDefaultScene()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteNodeGraphGlb(
                path,
                "[{\"mesh\":0,\"children\":[1]},{\"name\":\"child\"}]",
                "[{\"nodes\":[0]}]",
                defaultScene: 0);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsTrue(result.IsValid, result.Message);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsSelfChildrenDuplicateChildrenMultipleParentsAndCycles()
    {
        foreach (var nodes in new[]
        {
            ("[{\"mesh\":0,\"children\":[0]}]", "自身"),
            ("[{\"mesh\":0,\"children\":[1,1]},{\"name\":\"child\"}]", "重复子节点"),
            ("[{\"mesh\":0,\"children\":[2]},{\"children\":[2]},{\"name\":\"shared\"}]", "多个父节点"),
            ("[{\"mesh\":0,\"children\":[1]},{\"children\":[0]}]", "循环引用")
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteNodeGraphGlb(path, nodes.Item1);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, nodes.Item2);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsSceneRootsThatAreChildrenAndInvalidDefaultSceneIndex()
    {
        foreach (var (scenes, defaultScene, expectedMessage) in new[]
        {
            ("[{\"nodes\":[1]}]", (int?)0, "没有父节点的有效根节点"),
            ("[{\"nodes\":[0]}]", (int?)1, "默认场景索引无效")
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteNodeGraphGlb(
                    path,
                    "[{\"mesh\":0,\"children\":[1]},{\"name\":\"child\"}]",
                    scenes,
                    defaultScene);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, expectedMessage);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void AcceptsEmbeddedPbrAndMaterialTexturesWithValidSampler()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteTexturedMaterialGlb(
                path,
                "{\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0},\"metallicRoughnessTexture\":{\"index\":0}}," +
                "\"normalTexture\":{\"index\":0},\"occlusionTexture\":{\"index\":0},\"emissiveTexture\":{\"index\":0}}",
                "{\"source\":0,\"sampler\":0}",
                "{\"magFilter\":9729,\"minFilter\":9987,\"wrapS\":10497,\"wrapT\":33071}");

            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsTrue(result.IsValid, result.Message);
            Assert.AreEqual(1, result.ImageCount);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsMaterialTextureReferencesOutsideTextureArray()
    {
        foreach (var material in new[]
        {
            "{\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":1}}}",
            "{\"pbrMetallicRoughness\":{\"metallicRoughnessTexture\":{\"index\":1}}}",
            "{\"normalTexture\":{\"index\":1}}",
            "{\"occlusionTexture\":{\"index\":1}}",
            "{\"emissiveTexture\":{\"index\":1}}"
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteTexturedMaterialGlb(
                    path, material, "{\"source\":0}", sampler: null);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, "材质纹理引用无效");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsTextureSamplerReferencesAndInvalidSamplerEnums()
    {
        foreach (var (texture, sampler, expectedMessage) in new[]
        {
            ("{\"source\":0,\"sampler\":1}", "{\"magFilter\":9729}", "不存在的采样器"),
            ("{\"source\":0,\"sampler\":0}", "{\"magFilter\":9987}", "magFilter"),
            ("{\"source\":0,\"sampler\":0}", "{\"minFilter\":1234}", "minFilter"),
            ("{\"source\":0,\"sampler\":0}", "{\"wrapS\":1234}", "wrapS/wrapT"),
            ("{\"source\":0,\"sampler\":0}", "{\"wrapT\":1234}", "wrapS/wrapT")
        })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteTexturedMaterialGlb(path, "{}", texture, sampler);
                var result = GlbAssetInspector.InspectFile(path);
                Assert.IsFalse(result.IsValid);
                StringAssert.Contains(result.Message, expectedMessage);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void BundledBichonModelIsAValidSelfContainedGlb()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "3d", "bichon-companion.glb");
        var result = GlbAssetInspector.InspectFile(path);
        Assert.IsTrue(result.IsValid, result.Message);
        Assert.IsTrue(result.FileSizeBytes > 0);
        Assert.IsTrue(result.FileSizeBytes <= GlbAssetInspector.MaximumFileBytes);
    }

    [TestMethod]
    public void RejectsFileWithInvalidGlbMagic()
    {
        var path = NewTemporaryPath();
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
        const string json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"uri\":\"https://example.invalid/model.bin\",\"byteLength\":4}]}";
        var path = NewTemporaryPath();
        try
        {
            WriteGlb(path, json, 4);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "外部资源 URI");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void AcceptsValidModelAboveTwentyMiBWithConfirmationWarning()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteGlb(path, CreateMinimalJson(21 * 1024 * 1024), 21 * 1024 * 1024);
            var result = GlbAssetInspector.InspectFile(path);

            Assert.IsTrue(result.IsValid, result.Message);
            Assert.IsTrue(result.RequiresConfirmation);
            StringAssert.Contains(result.WarningMessage, "20 MiB");
            Assert.IsTrue(result.FileSizeBytes > GlbAssetInspector.SoftWarningFileBytes);
            Assert.IsTrue(result.FileSizeBytes < GlbAssetInspector.MaximumFileBytes);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsFileAboveOneHundredMiBHardLimit()
    {
        var path = NewTemporaryPath();
        try
        {
            using (var stream = File.Create(path))
                stream.SetLength(GlbAssetInspector.MaximumFileBytes + 1);

            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "100 MiB");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsTextureDimensionAbove4096Pixels()
    {
        var path = NewTemporaryPath();
        try
        {
            const int binaryLength = 60;
            var json = "{\"asset\":{\"version\":\"2.0\"}," +
                "\"buffers\":[{\"byteLength\":60}]," +
                "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":24}]," +
                "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
                "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
                "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[]," +
                "\"images\":[{\"bufferView\":1,\"mimeType\":\"image/png\"}]}";
            var binary = new byte[binaryLength];
            var pngHeader = new byte[24];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(pngHeader, 0);
            BinaryPrimitives.WriteUInt32BigEndian(pngHeader.AsSpan(8, 4), 13);
            Encoding.ASCII.GetBytes("IHDR").CopyTo(pngHeader, 12);
            BinaryPrimitives.WriteUInt32BigEndian(pngHeader.AsSpan(16, 4), 8192);
            BinaryPrimitives.WriteUInt32BigEndian(pngHeader.AsSpan(20, 4), 1024);
            pngHeader.CopyTo(binary, 36);
            WriteGlbWithPayload(path, json, binary);

            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "4096");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsExternalImageUri()
    {
        const string json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":36}]," +
            "\"bufferViews\":[{\"byteLength\":36}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[]," +
            "\"images\":[{\"uri\":\"https://example.invalid/texture.png\",\"mimeType\":\"image/png\"}]}";
        var path = NewTemporaryPath();
        try
        {
            WriteGlb(path, json, 36);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "内嵌资源");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsUnsupportedCompressionExtension()
    {
        const string json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":4}]," +
            "\"extensionsUsed\":[\"KHR_draco_mesh_compression\"]}";
        var path = NewTemporaryPath();
        try
        {
            WriteGlb(path, json, 4);
            var result = GlbAssetInspector.InspectFile(path);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "没有解码器");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void AcceptsTwoFourKTexturesWithResourceWarning()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteGlbWithImages(path, 2, 4096, 4096);
            var result = GlbAssetInspector.InspectFile(path);

            Assert.IsTrue(result.IsValid, result.Message);
            Assert.IsTrue(result.RequiresConfirmation);
            Assert.IsTrue(result.EstimatedTextureMemoryBytes > GlbAssetInspector.SoftWarningTextureMemoryBytes);
            StringAssert.Contains(result.WarningMessage, "纹理估算内存较高");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void AcceptsThreeFourKTexturesWithMipmapsAtExactHardBudgetBoundary()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteGlbWithImages(path, 3, 4096, 4096, minFilter: 9987);
            var result = GlbAssetInspector.InspectFile(path);

            Assert.IsTrue(result.IsValid, result.Message);
            Assert.AreEqual(GlbAssetInspector.MaximumTextureMemoryBytes - 4, result.EstimatedTextureMemoryBytes);
            Assert.IsTrue(result.RequiresConfirmation);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void AcceptsThreeFourKTexturesWithoutMipmapsUsingBaseLevelOnly()
    {
        foreach (var minFilter in new[] { 9728, 9729 })
        {
            var path = NewTemporaryPath();
            try
            {
                WriteGlbWithImages(path, 3, 4096, 4096, minFilter);
                var result = GlbAssetInspector.InspectFile(path);

                Assert.IsTrue(result.IsValid, $"minFilter={minFilter}: {result.Message}");
                Assert.AreEqual(3L * 4096 * 4096 * 4, result.EstimatedTextureMemoryBytes);
                Assert.IsTrue(result.RequiresConfirmation);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }

    [TestMethod]
    public void RejectsTextureMemoryAboveHardBudget()
    {
        var path = NewTemporaryPath();
        try
        {
            WriteGlbWithImages(path, 4, 4096, 4096, minFilter: 9987);
            var result = GlbAssetInspector.InspectFile(path);

            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "256 MiB");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [TestMethod]
    public void RejectsModelAboveVertexBudget()
    {
        var path = NewTemporaryPath();
        try
        {
            const int binaryLength = 12_000_024;
            var json = CreateMinimalJson(binaryLength, vertexCount: 1_000_002);
            WriteGlb(path, json, binaryLength);
            var result = GlbAssetInspector.InspectFile(path);

            Assert.IsFalse(result.IsValid);
            StringAssert.Contains(result.Message, "顶点数量");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static string NewTemporaryPath() =>
        Path.Combine(Path.GetTempPath(), $"desktop-pet-glb-{Guid.NewGuid():N}.glb");

    private static string CreateMinimalJson(int binaryLength, int vertexCount = 3) =>
        "{\"asset\":{\"version\":\"2.0\"}," +
        "\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
        "\"bufferViews\":[{\"byteLength\":" + binaryLength + "}]," +
        "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":" + vertexCount + ",\"type\":\"VEC3\"}]," +
        "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
        "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";

    private static void WriteNodeGraphGlb(
        string path,
        string nodes,
        string? scenes = null,
        int? defaultScene = null)
    {
        var sceneArray = scenes is null ? string.Empty : ",\"scenes\":" + scenes;
        var defaultSceneField = defaultScene.HasValue ? ",\"scene\":" + defaultScene.Value : string.Empty;
        var json = "{\"asset\":{\"version\":\"2.0\"}," +
            "\"buffers\":[{\"byteLength\":36}]," +
            "\"bufferViews\":[{\"byteLength\":36}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":" + nodes + sceneArray + defaultSceneField + "," +
            "\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";
        WriteGlbWithPayload(path, json, new byte[36]);
    }

    private static void WriteTexturedMaterialGlb(
        string path,
        string material,
        string texture,
        string? sampler)
    {
        const int geometryBytes = 36;
        const int imageHeaderBytes = 24;
        var binary = new byte[geometryBytes + imageHeaderBytes];
        WritePngHeader(binary, geometryBytes, 1, 1);
        var samplerArray = sampler is null ? string.Empty : ",\"samplers\":[" + sampler + "]";
        var json = "{\"asset\":{\"version\":\"2.0\"}," +
            "\"buffers\":[{\"byteLength\":60}]," +
            "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":24}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0},\"material\":0}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[" + material + "]," +
            "\"textures\":[" + texture + "]" + samplerArray + "," +
            "\"images\":[{\"bufferView\":1,\"mimeType\":\"image/png\"}]," +
            "\"animations\":[],\"skins\":[]}";
        WriteGlbWithPayload(path, json, binary);
    }

    private static void WriteGlbWithImages(
        string path,
        int imageCount,
        int width,
        int height,
        int? minFilter = null)
    {
        const int geometryBytes = 36;
        const int imageHeaderBytes = 24;
        var views = new List<string> { "{\"byteLength\":36}" };
        var images = new List<string>();
        var textures = new List<string>();
        var binary = new byte[geometryBytes + imageCount * imageHeaderBytes];
        for (var index = 0; index < imageCount; index++)
        {
            var offset = geometryBytes + index * imageHeaderBytes;
            views.Add("{\"byteOffset\":" + offset + ",\"byteLength\":24}");
            images.Add("{\"bufferView\":" + (index + 1) + ",\"mimeType\":\"image/png\"}");
            textures.Add("{\"source\":" + index +
                (minFilter.HasValue ? ",\"sampler\":0" : string.Empty) + "}");
            var png = new byte[imageHeaderBytes];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
            BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(8, 4), 13);
            Encoding.ASCII.GetBytes("IHDR").CopyTo(png, 12);
            BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16, 4), checked((uint)width));
            BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20, 4), checked((uint)height));
            png.CopyTo(binary, offset);
        }

        var pbrTextureInfos = new List<string>();
        if (imageCount > 0) pbrTextureInfos.Add("\"baseColorTexture\":{\"index\":0}");
        if (imageCount > 1) pbrTextureInfos.Add("\"metallicRoughnessTexture\":{\"index\":1}");
        var materialProperties = new List<string>();
        if (pbrTextureInfos.Count > 0)
            materialProperties.Add("\"pbrMetallicRoughness\":{" + string.Join(",", pbrTextureInfos) + "}");
        if (imageCount > 2) materialProperties.Add("\"normalTexture\":{\"index\":2}");
        if (imageCount > 3) materialProperties.Add("\"occlusionTexture\":{\"index\":3}");
        if (imageCount > 4) materialProperties.Add("\"emissiveTexture\":{\"index\":4}");
        var materials = imageCount > 0
            ? "[{" + string.Join(",", materialProperties) + "}]"
            : "[]";
        var samplerArray = minFilter.HasValue
            ? ",\"samplers\":[{\"minFilter\":" + minFilter.Value + "}]"
            : string.Empty;
        var primitiveMaterial = imageCount > 0 ? ",\"material\":0" : string.Empty;

        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binary.Length + "}]," +
            "\"bufferViews\":[" + string.Join(",", views) + "]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}" + primitiveMaterial + "}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":" + materials + ",\"animations\":[],\"skins\":[]," +
            "\"textures\":[" + string.Join(",", textures) + "]" + samplerArray + "," +
            "\"images\":[" + string.Join(",", images) + "]}";
        WriteGlbWithPayload(path, json, binary);
    }

    private static void WriteTriangleLimitGlb(string path)
    {
        const int indexCount = 1_500_003;
        const int positionBytes = 36;
        const int indexBytes = indexCount * 4;
        const int binaryLength = positionBytes + indexBytes;
        var json = "{\"asset\":{\"version\":\"2.0\"}," +
            "\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
            "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":" + indexBytes + "}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
            "{\"bufferView\":1,\"componentType\":5125,\"count\":" + indexCount + ",\"type\":\"SCALAR\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0},\"indices\":1}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";
        WriteGlbWithPayload(path, json, new byte[binaryLength]);
    }

    private static void WriteLargeGeometryBudgetGlb(string path, int customAttributeCount, bool includeImages)
    {
        const int vertexCount = 1_000_000;
        const int positionViewBytes = 16_000_000;
        const int indexCount = 999_999;
        const int indexBytes = indexCount * 4;
        var imageCount = includeImages ? 3 : 0;
        var imageBytes = imageCount * 24;
        var binaryLength = checked(positionViewBytes + indexBytes + imageBytes);

        var accessors = new StringBuilder();
        accessors.Append("{\"bufferView\":0,\"componentType\":5126,\"count\":")
            .Append(vertexCount).Append(",\"type\":\"VEC3\"");
        var attributes = new StringBuilder("\"POSITION\":0");
        for (var index = 0; index < customAttributeCount; index++)
        {
            accessors.Append("},{\"bufferView\":0,\"componentType\":5126,\"count\":")
                .Append(vertexCount).Append(",\"type\":\"VEC4\"");
            attributes.Append(",\"_CUSTOM_").Append(index).Append("\":").Append(index + 1);
        }
        var indexAccessor = customAttributeCount + 1;
        accessors.Append("},{\"bufferView\":1,\"componentType\":5125,\"count\":")
            .Append(indexCount).Append(",\"type\":\"SCALAR\"");

        var bufferViews = new StringBuilder("{\"byteLength\":")
            .Append(positionViewBytes).Append("},{\"byteOffset\":")
            .Append(positionViewBytes).Append(",\"byteLength\":").Append(indexBytes);
        var images = new StringBuilder();
        var textures = new StringBuilder();
        if (includeImages)
        {
            for (var index = 0; index < imageCount; index++)
            {
                var viewIndex = index + 2;
                var offset = positionViewBytes + indexBytes + index * 24;
                bufferViews.Append("},{\"byteOffset\":").Append(offset).Append(",\"byteLength\":24");
                if (index > 0) { images.Append(','); textures.Append(','); }
                images.Append("{\"bufferView\":").Append(viewIndex).Append(",\"mimeType\":\"image/png\"}");
                textures.Append("{\"source\":").Append(index).Append('}');
            }
        }

        var json = "{\"asset\":{\"version\":\"2.0\"}," +
            "\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
            "\"bufferViews\":[" + bufferViews + "}]," +
            "\"accessors\":[" + accessors + "}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{" + attributes + "},\"indices\":" + indexAccessor + "}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[]," +
            "\"textures\":[" + textures + "],\"images\":[" + images + "]}";
        var binary = new byte[binaryLength];
        if (includeImages)
        {
            var imageStart = positionViewBytes + indexBytes;
            WritePngHeader(binary, imageStart, 4096, 4096);
            WritePngHeader(binary, imageStart + 24, 4096, 4096);
            WritePngHeader(binary, imageStart + 48, 3072, 3072);
        }
        WriteGlbWithPayload(path, json, binary);
    }

    private static void WritePngHeader(byte[] binary, int offset, int width, int height)
    {
        var png = new byte[24];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(8, 4), 13);
        Encoding.ASCII.GetBytes("IHDR").CopyTo(png, 12);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16, 4), checked((uint)width));
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20, 4), checked((uint)height));
        png.CopyTo(binary, offset);
    }

    private static void WriteSkinBudgetGlb(string path, int skinCount, int jointsPerSkin)
    {
        var nodeCount = jointsPerSkin;
        var nodes = new StringBuilder();
        for (var index = 0; index < nodeCount; index++)
        {
            if (index > 0) nodes.Append(',');
            nodes.Append(index == 0 ? "{\"mesh\":0}" : "{}");
        }

        var joints = new StringBuilder();
        for (var index = 0; index < jointsPerSkin; index++)
        {
            if (index > 0) joints.Append(',');
            joints.Append(index);
        }

        var skins = new StringBuilder();
        for (var index = 0; index < skinCount; index++)
        {
            if (index > 0) skins.Append(',');
            skins.Append("{\"joints\":[").Append(joints.ToString()).Append("]}");
        }

        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":36}]," +
            "\"bufferViews\":[{\"byteLength\":36}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[" + nodes + "],\"materials\":[],\"animations\":[],\"skins\":[" + skins + "],\"textures\":[],\"images\":[]}";
        WriteGlbWithPayload(path, json, new byte[36]);
    }

    private static void WriteAnimationKeyframeBudgetGlb(string path)
    {
        const int keyframeCount = 500_001;
        const int positionBytes = 36;
        const int inputBytes = keyframeCount * 4;
        const int outputBytes = keyframeCount * 12;
        const int binaryLength = positionBytes + inputBytes + outputBytes;
        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
            "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":" + inputBytes +
            "},{\"byteOffset\":" + (positionBytes + inputBytes) + ",\"byteLength\":" + outputBytes + "}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
            "{\"bufferView\":1,\"componentType\":5126,\"count\":" + keyframeCount + ",\"type\":\"SCALAR\"}," +
            "{\"bufferView\":2,\"componentType\":5126,\"count\":" + keyframeCount + ",\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"skins\":[],\"textures\":[],\"images\":[]," +
            "\"animations\":[{\"samplers\":[{\"input\":1,\"output\":2}],\"channels\":[{\"sampler\":0,\"target\":{\"node\":0,\"path\":\"translation\"}}]}]}";
        WriteGlbWithPayload(path, json, new byte[binaryLength]);
    }

    private static void WriteSkinInverseBindMatricesGlb(string path, string inverseType, int inverseCount)
    {
        const int positionBytes = 36;
        var inverseBytes = checked(inverseCount * 64);
        var binaryLength = positionBytes + inverseBytes;
        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
            "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":" + inverseBytes + "}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
            "{\"bufferView\":1,\"componentType\":5126,\"count\":" + inverseCount + ",\"type\":\"" + inverseType + "\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[{\"mesh\":0,\"skin\":0},{\"name\":\"Joint\"}],\"materials\":[],\"animations\":[]," +
            "\"skins\":[{\"joints\":[1],\"skeleton\":1,\"inverseBindMatrices\":1}],\"textures\":[],\"images\":[]}";
        WriteGlb(path, json, binaryLength);
    }

    private static void WriteSkinNodeGlb(string path, bool nodeHasMesh, int skeletonIndex)
    {
        var firstNode = nodeHasMesh ? "{\"mesh\":0,\"skin\":0}" : "{\"skin\":0}";
        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":36}]," +
            "\"bufferViews\":[{\"byteLength\":36}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[" + firstNode + ",{}],\"materials\":[],\"animations\":[]," +
            "\"skins\":[{\"joints\":[1],\"skeleton\":" + skeletonIndex + "}],\"textures\":[],\"images\":[]}";
        WriteGlb(path, json, 36);
    }

    private static void WriteAnimationCompatibilityGlb(
        string path,
        string outputType,
        string interpolation,
        int outputCount)
    {
        const int keyframeCount = 2;
        var outputComponents = outputType switch
        {
            "VEC3" => 3,
            "VEC4" => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(outputType))
        };
        const int positionBytes = 36;
        const int inputBytes = keyframeCount * sizeof(float);
        var outputBytes = checked(outputCount * outputComponents * sizeof(float));
        var inputOffset = positionBytes;
        var outputOffset = inputOffset + inputBytes;
        var binaryLength = outputOffset + outputBytes;
        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
            "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":" + inputOffset + ",\"byteLength\":" + inputBytes + "}," +
            "{\"byteOffset\":" + outputOffset + ",\"byteLength\":" + outputBytes + "}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
            "{\"bufferView\":1,\"componentType\":5126,\"count\":" + keyframeCount + ",\"type\":\"SCALAR\"}," +
            "{\"bufferView\":2,\"componentType\":5126,\"count\":" + outputCount + ",\"type\":\"" + outputType + "\"}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"skins\":[],\"textures\":[],\"images\":[]," +
            "\"animations\":[{\"samplers\":[{\"input\":1,\"output\":2,\"interpolation\":\"" + interpolation + "\"}]," +
            "\"channels\":[{\"sampler\":0,\"target\":{\"node\":0,\"path\":\"translation\"}}]}]}";
        WriteGlb(path, json, binaryLength);
    }

    private static void WriteMorphTargetBudgetGlb(
        string path,
        int primitiveCount,
        int targetsPerPrimitive,
        string targetSemantic = "POSITION",
        string targetType = "VEC3")
    {
        var targets = new StringBuilder();
        for (var index = 0; index < targetsPerPrimitive; index++)
        {
            if (index > 0) targets.Append(',');
            targets.Append("{\"").Append(targetSemantic).Append("\":1}");
        }

        var primitive = "{\"attributes\":{\"POSITION\":0},\"targets\":[" + targets + "]}";
        var primitives = new StringBuilder();
        for (var index = 0; index < primitiveCount; index++)
        {
            if (index > 0) primitives.Append(',');
            primitives.Append(primitive);
        }

        var targetElementBytes = targetType == "VEC4" ? 16 : 12;
        var targetBytes = checked(targetElementBytes * 3);
        var binaryLength = 36 + targetBytes;
        var json = "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
            "\"bufferViews\":[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":" + targetBytes + "}]," +
            "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
            "{\"bufferView\":1,\"componentType\":5126,\"count\":3,\"type\":\"" + targetType + "\"}]," +
            "\"meshes\":[{\"primitives\":[" + primitives + "]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";
        WriteGlbWithPayload(path, json, new byte[binaryLength]);
    }

    private static void WriteIndexedModelGlb(string path, uint[] indices, bool sparse)
    {
        const int positionBytes = 36;
        var indexBytes = new byte[indices.Length];
        var binaryLength = 0;
        string bufferViews;
        string indexAccessor;
        if (sparse)
        {
            var sparseValuesOffset = (positionBytes + indices.Length + 3) & ~3;
            binaryLength = sparseValuesOffset + indices.Length;
            var sparseIndexValues = new byte[indices.Length];
            for (var index = 0; index < indices.Length; index++)
            {
                sparseIndexValues[index] = checked((byte)index);
                indexBytes[index] = checked((byte)indices[index]);
            }
            bufferViews = "[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":" + indices.Length +
                "},{\"byteOffset\":" + sparseValuesOffset + ",\"byteLength\":" + indices.Length + "}]";
            indexAccessor = "{\"componentType\":5121,\"count\":" + indices.Length + ",\"type\":\"SCALAR\"," +
                "\"sparse\":{\"count\":" + indices.Length + ",\"indices\":{\"bufferView\":1,\"componentType\":5121}," +
                "\"values\":{\"bufferView\":2}}}";
            var binary = new byte[(binaryLength + 3) & ~3];
            sparseIndexValues.CopyTo(binary, positionBytes);
            indexBytes.CopyTo(binary, sparseValuesOffset);
            var json = CreateIndexedModelJson(binary.Length, bufferViews, indexAccessor);
            WriteGlbWithPayload(path, json, binary);
            return;
        }

        binaryLength = positionBytes + indices.Length;
        bufferViews = "[{\"byteLength\":36},{\"byteOffset\":36,\"byteLength\":" + indices.Length + "}]";
        indexAccessor = "{\"bufferView\":1,\"componentType\":5121,\"count\":" + indices.Length + ",\"type\":\"SCALAR\"}";
        var denseBinary = new byte[(binaryLength + 3) & ~3];
        for (var index = 0; index < indices.Length; index++)
            denseBinary[positionBytes + index] = checked((byte)indices[index]);
        var denseJson = CreateIndexedModelJson(denseBinary.Length, bufferViews, indexAccessor);
        WriteGlbWithPayload(path, denseJson, denseBinary);
    }

    private static string CreateIndexedModelJson(int binaryLength, string bufferViews, string indexAccessor) =>
        "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":" + binaryLength + "}]," +
        "\"bufferViews\":" + bufferViews + "," +
        "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}," +
        indexAccessor + "],\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0},\"indices\":1}]}]," +
        "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";

    private static void WriteSparseAccessorGlb(
        string path,
        uint[] sparseIndices,
        int indexComponentType,
        int? indicesByteStride = null)
    {
        var indexComponentBytes = indexComponentType switch
        {
            5121 => 1,
            5123 => 2,
            5125 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(indexComponentType))
        };
        var indicesLength = checked(sparseIndices.Length * indexComponentBytes);
        var valuesOffset = (indicesLength + 3) & ~3;
        var binary = new byte[valuesOffset + 36];
        for (var index = 0; index < sparseIndices.Length; index++)
        {
            var offset = index * indexComponentBytes;
            switch (indexComponentBytes)
            {
                case 1:
                    binary[offset] = checked((byte)sparseIndices[index]);
                    break;
                case 2:
                    BinaryPrimitives.WriteUInt16LittleEndian(
                        binary.AsSpan(offset, 2), checked((ushort)sparseIndices[index]));
                    break;
                case 4:
                    BinaryPrimitives.WriteUInt32LittleEndian(binary.AsSpan(offset, 4), sparseIndices[index]);
                    break;
            }
        }

        var indicesView = "{\"byteLength\":" + indicesLength +
            (indicesByteStride.HasValue ? ",\"byteStride\":" + indicesByteStride.Value : string.Empty) + "}";
        var json = "{\"asset\":{\"version\":\"2.0\"}," +
            "\"buffers\":[{\"byteLength\":" + binary.Length + "}]," +
            "\"bufferViews\":[" + indicesView + ",{\"byteOffset\":" + valuesOffset + ",\"byteLength\":36}]," +
            "\"accessors\":[{\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"," +
            "\"sparse\":{\"count\":3,\"indices\":{\"bufferView\":0,\"componentType\":" + indexComponentType + "}," +
            "\"values\":{\"bufferView\":1}}}]," +
            "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}]," +
            "\"nodes\":[{\"mesh\":0}],\"materials\":[],\"animations\":[],\"skins\":[],\"textures\":[],\"images\":[]}";
        WriteGlbWithPayload(path, json, binary);
    }

    private static void WriteGlbWithPayload(string path, string json, byte[] binary)
    {
        var rawJson = Encoding.UTF8.GetBytes(json);
        var jsonLength = (rawJson.Length + 3) & ~3;
        var totalLength = 12L + 8 + jsonLength + 8 + binary.Length;
        using var stream = File.Create(path);
        Span<byte> header = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(header[..4], 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..8], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(header[8..12], checked((uint)totalLength));
        stream.Write(header);
        Span<byte> chunkHeader = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[..4], checked((uint)jsonLength));
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[4..8], 0x4E4F534A);
        stream.Write(chunkHeader);
        stream.Write(rawJson);
        for (var i = rawJson.Length; i < jsonLength; i++) stream.WriteByte(0x20);
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[..4], checked((uint)binary.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[4..8], 0x004E4942);
        stream.Write(chunkHeader);
        stream.Write(binary);
    }

    private static void WriteGlb(string path, string json, int binaryLength)
    {
        var rawJson = Encoding.UTF8.GetBytes(json);
        var jsonLength = (rawJson.Length + 3) & ~3;
        var totalLength = 12L + 8 + jsonLength + 8 + binaryLength;
        using var stream = File.Create(path);
        Span<byte> header = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(header[..4], 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..8], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(header[8..12], checked((uint)totalLength));
        stream.Write(header);

        Span<byte> chunkHeader = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[..4], checked((uint)jsonLength));
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[4..8], 0x4E4F534A);
        stream.Write(chunkHeader);
        stream.Write(rawJson);
        for (var i = rawJson.Length; i < jsonLength; i++) stream.WriteByte(0x20);

        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[..4], checked((uint)binaryLength));
        BinaryPrimitives.WriteUInt32LittleEndian(chunkHeader[4..8], 0x004E4942);
        stream.Write(chunkHeader);
        stream.SetLength(totalLength);
    }
}
