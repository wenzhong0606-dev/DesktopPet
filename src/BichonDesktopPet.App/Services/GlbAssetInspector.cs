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
    private const int MaximumAccessorCount = 512;
    private const int MaximumBufferViewCount = 512;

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
            if (root.TryGetProperty("extensionsRequired", out var extensions) &&
                (extensions.ValueKind != JsonValueKind.Array || extensions.GetArrayLength() > 0))
                return Invalid("模型声明了当前桌宠加载配置不支持的必需扩展。", file.Length);
            if (!HasBoundedArray(root, "nodes", 1, 128) ||
                !HasBoundedArray(root, "meshes", 1, 64) ||
                !HasBoundedArray(root, "accessors", 1, MaximumAccessorCount) ||
                !HasBoundedArray(root, "bufferViews", 1, MaximumBufferViewCount) ||
                !HasBoundedArray(root, "materials", 0, 32) ||
                !HasBoundedArray(root, "animations", 0, 16))
                return Invalid("模型节点、网格、材质、访问器或缓冲视图数量超出预览限制。", file.Length);

            if (root.TryGetProperty("images", out var images) &&
                (images.ValueKind != JsonValueKind.Array || images.GetArrayLength() > 8))
                return Invalid("模型图像数量或声明无效。", file.Length);

            stream.ReadExactly(chunkHeader);
            var binaryLength = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[..4]);
            var binaryType = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..8]);
            if (binaryType != BinaryChunkType || binaryLength == 0 ||
                binaryLength % 4 != 0 || stream.Position + binaryLength != stream.Length)
                return Invalid("GLB BIN 数据块无效。", file.Length);
            if (!buffer.TryGetProperty("byteLength", out var declaredLength) ||
                declaredLength.GetInt64() <= 0 || declaredLength.GetInt64() > binaryLength)
                return Invalid("GLB 二进制缓冲区长度声明无效。", file.Length);

            var bufferViews = root.GetProperty("bufferViews");
            foreach (var view in bufferViews.EnumerateArray())
            {
                var bufferIndex = view.TryGetProperty("buffer", out var bufferElement) ? bufferElement.GetInt32() : 0;
                var byteOffset = view.TryGetProperty("byteOffset", out var offsetElement) ? offsetElement.GetInt64() : 0;
                if (!view.TryGetProperty("byteLength", out var lengthElement))
                    return Invalid("GLB 缓冲视图缺少长度声明。", file.Length);
                var byteLength = lengthElement.GetInt64();
                if (bufferIndex != 0 || byteOffset < 0 || byteLength <= 0 || byteOffset + byteLength > declaredLength.GetInt64())
                    return Invalid("GLB 缓冲视图引用越界或外部缓冲区。", file.Length);
                if (view.TryGetProperty("byteStride", out var strideElement))
                {
                    var stride = strideElement.GetInt32();
                    if (stride < 4 || stride > 252 || stride % 4 != 0)
                        return Invalid("GLB 缓冲视图步长无效。", file.Length);
                }
            }

            if (root.TryGetProperty("images", out images))
            {
                foreach (var image in images.EnumerateArray())
                {
                    if (image.TryGetProperty("uri", out _) ||
                        !image.TryGetProperty("bufferView", out var imageView) ||
                        imageView.ValueKind != JsonValueKind.Number ||
                        imageView.GetInt32() < 0 || imageView.GetInt32() >= bufferViews.GetArrayLength() ||
                        !image.TryGetProperty("mimeType", out var mimeType) ||
                        mimeType.GetString() is not ("image/png" or "image/jpeg"))
                        return Invalid("模型包含外部图像或不支持的嵌入式图像格式。", file.Length);
                }
            }

            return new GlbInspectionResult(true, "本地 GLB 结构检查通过（包含内嵌纹理资源）。", file.Length);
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
