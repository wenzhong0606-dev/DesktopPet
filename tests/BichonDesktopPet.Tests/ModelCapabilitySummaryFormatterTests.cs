using System.Text.Json;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class ModelCapabilitySummaryFormatterTests
{
    [TestMethod]
    public void FormatsGlbStructureCapabilitiesRuntimeCountsAndResourceEstimates()
    {
        var inspection = new GlbInspectionResult(
            true,
            "valid",
            4 * 1024 * 1024,
            NodeCount: 12,
            MeshCount: 4,
            VertexCount: 2400,
            TriangleCount: 1200,
            PrimitiveCount: 5,
            SkinCount: 1,
            JointCount: 24,
            AnimationCount: 2,
            AnimationChannelCount: 48,
            MorphTargetCount: 6,
            ImageCount: 3,
            EstimatedTextureMemoryBytes: 16 * 1024 * 1024,
            EstimatedGeometryMemoryBytes: 8 * 1024 * 1024);

        using var runtime = JsonDocument.Parse(
            """{"meshCount":4,"totalVertices":2400,"triangleCount":1200,"materialCount":3,"textureCount":3,"skinCount":1,"jointCount":24,"morphTargetCount":6,"animations":["Idle","Walk"]}""");

        var summary = ModelCapabilitySummaryFormatter.Format(inspection, runtime.RootElement);

        StringAssert.Contains(summary, "带动画模型");
        StringAssert.Contains(summary, "带骨骼模型");
        StringAssert.Contains(summary, "带 Morph 模型");
        StringAssert.Contains(summary, "GLB 文件：4.0 MiB");
        StringAssert.Contains(summary, "节点 12");
        StringAssert.Contains(summary, "图元 5");
        StringAssert.Contains(summary, "动画：2 组 / 48 通道");
        StringAssert.Contains(summary, "骨骼：1 组 / 24 关节");
        StringAssert.Contains(summary, "Morph targets：6 · 图像：3");
        StringAssert.Contains(summary, "资源估算（非实测显存）：纹理 16.0 MiB · 几何 8.0 MiB · 合计 24.0 MiB");
        StringAssert.Contains(summary, "Babylon 运行时：网格 4 · 顶点 2,400 · 三角面 1,200 · 材质 3 · 纹理 3");
        StringAssert.Contains(summary, "动画组名称：Idle、Walk");
    }

    [TestMethod]
    public void ClassifiesModelWithoutAnimationSkinOrMorphAsStatic()
    {
        var inspection = new GlbInspectionResult(true, "valid", 1024, NodeCount: 1, MeshCount: 1);

        var summary = ModelCapabilitySummaryFormatter.Format(inspection, null);

        StringAssert.Contains(summary, "能力分类：静态模型");
        StringAssert.Contains(summary, "动画：0 组 / 0 通道");
        StringAssert.Contains(summary, "骨骼：0 组 / 0 关节");
    }

    [TestMethod]
    public void MergesStaticAndRuntimeCapabilitiesWithoutLosingRuntimeFeatures()
    {
        var inspection = new GlbInspectionResult(true, "valid", 1024);
        using var runtime = JsonDocument.Parse(
            """{"skinCount":1,"jointCount":8,"morphTargetCount":2,"animations":["Idle"]}""");

        var summary = ModelCapabilitySummaryFormatter.Format(inspection, runtime.RootElement);

        StringAssert.Contains(summary, "带动画模型");
        StringAssert.Contains(summary, "带骨骼模型");
        StringAssert.Contains(summary, "带 Morph 模型");
    }

    [TestMethod]
    public void IgnoresMalformedRuntimeMetricTypesAndNonStringAnimationNames()
    {
        var inspection = new GlbInspectionResult(true, "valid", 1024);
        using var runtime = JsonDocument.Parse(
            """{"meshCount":"four","skinCount":{},"morphTargetCount":false,"animations":[1,null,"Idle"]}""");

        var summary = ModelCapabilitySummaryFormatter.Format(inspection, runtime.RootElement);

        StringAssert.Contains(summary, "带动画模型");
        StringAssert.Contains(summary, "动画组名称：Idle");
        Assert.IsFalse(summary.Contains("Babylon 运行时："));
    }

    [TestMethod]
    public void DoesNotCallUnknownDataAStaticModel()
    {
        var summary = ModelCapabilitySummaryFormatter.Format(null, null);

        StringAssert.Contains(summary, "能力分类：尚无可用数据");
    }

    [TestMethod]
    public void TruncatesLongAnimationNameListsWithoutLosingTheTotalCount()
    {
        var inspection = new GlbInspectionResult(true, "valid", 1024, AnimationCount: 10);
        using var runtime = JsonDocument.Parse(
            """{"animations":["A","B","C","D","E","F","G","H","I","J"]}""");

        var summary = ModelCapabilitySummaryFormatter.Format(inspection, runtime.RootElement);

        StringAssert.Contains(summary, "动画组名称：A、B、C、D、E、F、G、H 等（共 10 组）");
    }
}
