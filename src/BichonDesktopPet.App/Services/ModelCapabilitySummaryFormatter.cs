using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace BichonDesktopPet.App.Services;

public static class ModelCapabilitySummaryFormatter
{
    private const int MaximumDisplayedAnimationNames = 8;

    public static string Format(GlbInspectionResult? inspection, JsonElement? runtimeCapabilities)
    {
        var runtimeAvailable = runtimeCapabilities is JsonElement runtime &&
            runtime.ValueKind == JsonValueKind.Object;
        var animationNames = ReadAnimationNames(runtimeCapabilities);
        var animationCount = Math.Max(inspection?.AnimationCount ?? 0, animationNames.Count);
        var skinCount = Math.Max(inspection?.SkinCount ?? 0, ReadRuntimeInt(runtimeCapabilities, "skinCount"));
        var jointCount = Math.Max(inspection?.JointCount ?? 0, ReadRuntimeInt(runtimeCapabilities, "jointCount"));
        var morphTargetCount = Math.Max(
            inspection?.MorphTargetCount ?? 0,
            ReadRuntimeInt(runtimeCapabilities, "morphTargetCount"));
        var hasAnimations = animationCount > 0;
        var hasSkin = skinCount > 0;
        var hasMorphTargets = morphTargetCount > 0;

        var labels = new List<string>();
        if (!hasAnimations && !hasSkin && !hasMorphTargets)
            labels.Add(inspection is { IsValid: true } || runtimeAvailable ? "静态模型" : "尚无可用数据");
        if (hasAnimations) labels.Add("带动画模型");
        if (hasSkin) labels.Add("带骨骼模型");
        if (hasMorphTargets) labels.Add("带 Morph 模型");

        var lines = new List<string>
        {
            "能力分类：" + string.Join(" · ", labels)
        };

        if (inspection is { IsValid: true })
        {
            lines.Add(
                $"GLB 文件：{ToMiB(inspection.FileSizeBytes)} · 节点 {inspection.NodeCount:N0} · " +
                $"网格 {inspection.MeshCount:N0} · 图元 {inspection.PrimitiveCount:N0}");
            lines.Add($"几何：顶点 {inspection.VertexCount:N0} · 三角面 {inspection.TriangleCount:N0}");
            lines.Add(
                $"动画：{inspection.AnimationCount:N0} 组 / {inspection.AnimationChannelCount:N0} 通道 · " +
                $"骨骼：{inspection.SkinCount:N0} 组 / {inspection.JointCount:N0} 关节");
            lines.Add($"Morph targets：{inspection.MorphTargetCount:N0} · 图像：{inspection.ImageCount:N0}");
            lines.Add(
                "资源估算（非实测显存）：纹理 " + ToMiB(inspection.EstimatedTextureMemoryBytes) +
                " · 几何 " + ToMiB(inspection.EstimatedGeometryMemoryBytes) +
                " · 合计 " + ToMiB(inspection.EstimatedTotalGraphicsMemoryBytes));
        }

        var runtimeMeshCount = ReadRuntimeInt(runtimeCapabilities, "meshCount", -1);
        if (runtimeMeshCount >= 0)
        {
            lines.Add(
                $"Babylon 运行时：网格 {runtimeMeshCount:N0} · 顶点 {ReadRuntimeInt(runtimeCapabilities, "totalVertices", -1):N0} · " +
                $"三角面 {ReadRuntimeInt(runtimeCapabilities, "triangleCount", -1):N0} · " +
                $"材质 {ReadRuntimeInt(runtimeCapabilities, "materialCount", -1):N0} · " +
                $"纹理 {ReadRuntimeInt(runtimeCapabilities, "textureCount", -1):N0}");
        }

        if (animationNames.Count > 0)
        {
            var visibleNames = animationNames.GetRange(
                0, Math.Min(animationNames.Count, MaximumDisplayedAnimationNames));
            var suffix = animationNames.Count > visibleNames.Count
                ? $" 等（共 {animationNames.Count:N0} 组）"
                : string.Empty;
            lines.Add("动画组名称：" + string.Join("、", visibleNames) + suffix);
        }
        else if (animationCount > 0)
        {
            lines.Add("动画组名称：运行时未返回名称。");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static List<string> ReadAnimationNames(JsonElement? runtimeCapabilities)
    {
        var names = new List<string>();
        if (runtimeCapabilities is not JsonElement runtime ||
            runtime.ValueKind != JsonValueKind.Object ||
            !runtime.TryGetProperty("animations", out var animations) ||
            animations.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var animation in animations.EnumerateArray())
        {
            if (animation.ValueKind != JsonValueKind.String) continue;
            var name = animation.GetString();
            if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
        }

        return names;
    }

    private static int ReadRuntimeInt(JsonElement? runtimeCapabilities, string propertyName, int fallback = 0)
    {
        if (runtimeCapabilities is not JsonElement runtime ||
            runtime.ValueKind != JsonValueKind.Object ||
            !runtime.TryGetProperty(propertyName, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var result))
        {
            return fallback;
        }

        return result;
    }

    private static string ToMiB(long bytes) =>
        (Math.Max(0, bytes) / 1024d / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";
}
