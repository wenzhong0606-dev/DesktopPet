using System;
using System.Buffers.Binary;
using System.IO;
using System.Text.Json;

namespace BichonDesktopPet.App.Services;

public sealed record GlbInspectionResult(bool IsValid, string Message, long FileSizeBytes);

public static class GlbAssetInspector
{
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinaryChunkType = 0x004E4942;
    private const long MaximumFileBytes = 20L * 1024 * 1024;
    private const int MaximumJsonBytes = 4 * 1024 * 1024;

    public static GlbInspectionResult InspectFile(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return Invalid("模型路径为空。");
            if (path.StartsWith(@"\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
                return Invalid("3D 预览只允许本地文件，不接受网络共享路径。");

            var fullPath = Path.GetFullPath(path);
            var file = new FileInfo(fullPath);
            if (!file.Exists) return Invalid("未找到随应用打包的本地 GLB 模型。");
            if (file.Length < 28 || file.Length > MaximumFileBytes)
                return Invalid("GLB 文件大小不在允许范围内。", file.Length);

            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> header = stackalloc byte[12];
            stream.ReadExactly(header);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header[..4]) != GlbMagic)
                return Invalid("模型文件头不是 GLB。", file.Length);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header[4..8]) != 2)
                return Invalid("仅支持 glTF 2.0 GLB。", file.Length);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header[8..12]) != stream.Length)
                return Invalid("GLB 总长度字段无效。", file.Length);

            Span<byte> chunkHeader = stackalloc byte[8];
            stream.ReadExactly(chunkHeader);
            var jsonLength = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[..4]));
            var jsonType = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..8]);
            if (jsonType != JsonChunkType || jsonLength < 2 || jsonLength > MaximumJsonBytes ||
                jsonLength % 4 != 0 || stream.Position + jsonLength + 8 > stream.Length)
                return Invalid("GLB JSON 数据块无效或超出限制。", file.Length);

            var jsonBytes = new byte[jsonLength];
            stream.ReadExactly(jsonBytes);
            using var document = JsonDocument.Parse(jsonBytes, new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            if (!root.TryGetProperty("asset", out var asset) ||
                !asset.TryGetProperty("version", out var version) || version.GetString() != "2.0")
                return Invalid("模型不是有效的 glTF 2.0 资产。", file.Length);
            if (!root.TryGetProperty("buffers", out var buffers) ||
                buffers.ValueKind != JsonValueKind.Array || buffers.GetArrayLength() != 1)
                return Invalid("只允许一个内嵌 GLB 二进制缓冲区。", file.Length);
            var buffer = buffers[0];
            if (buffer.TryGetProperty("uri", out _))
                return Invalid("模型引用了外部资源 URI，已拒绝加载。", file.Length);
            if (root.TryGetProperty("images", out var images) &&
                images.ValueKind == JsonValueKind.Array && images.GetArrayLength() > 0)
                return Invalid("当前预览阶段不接受纹理或图像资源。", file.Length);
            if (root.TryGetProperty("extensionsRequired", out var extensions) &&
                extensions.ValueKind == JsonValueKind.Array && extensions.GetArrayLength() > 0)
                return Invalid("模型声明了当前预览器不支持的必需扩展。", file.Length);
            if (!HasBoundedArray(root, "nodes", 1, 128) ||
                !HasBoundedArray(root, "meshes", 1, 64) ||
                !HasBoundedArray(root, "accessors", 1, 256) ||
                !HasBoundedArray(root, "bufferViews", 1, 256) ||
                !HasBoundedArray(root, "materials", 0, 32) ||
                !HasBoundedArray(root, "animations", 0, 16))
                return Invalid("模型节点、网格、材质或动画数量超出预览限制。", file.Length);

            stream.ReadExactly(chunkHeader);
            var binaryLength = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[..4]);
            var binaryType = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..8]);
            if (binaryType != BinaryChunkType || binaryLength == 0 ||
                binaryLength % 4 != 0 || stream.Position + binaryLength != stream.Length)
                return Invalid("GLB BIN 数据块无效。", file.Length);
            if (!buffer.TryGetProperty("byteLength", out var declaredLength) ||
                declaredLength.GetInt64() <= 0 || declaredLength.GetInt64() > binaryLength)
                return Invalid("GLB 二进制缓冲区长度声明无效。", file.Length);

            return new GlbInspectionResult(true, "本地 GLB 结构检查通过。", file.Length);
        }
        catch (Exception)
        {
            return Invalid("无法读取或解析 GLB 文件。");
        }
    }

    private static bool HasBoundedArray(JsonElement root, string name, int minimum, int maximum) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array &&
        value.GetArrayLength() >= minimum && value.GetArrayLength() <= maximum;

    private static GlbInspectionResult Invalid(string message, long size = 0) => new(false, message, size);
}
