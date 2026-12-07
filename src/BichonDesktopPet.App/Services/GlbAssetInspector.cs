using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BichonDesktopPet.App.Services;

public sealed record GlbInspectionResult(
    bool IsValid,
    string Message,
    long FileSizeBytes,
    int NodeCount = 0,
    int MeshCount = 0,
    int VertexCount = 0,
    int TriangleCount = 0,
    int PrimitiveCount = 0,
    int SkinCount = 0,
    int JointCount = 0,
    int AnimationCount = 0,
    int AnimationChannelCount = 0,
    int MorphTargetCount = 0,
    int ImageCount = 0,
    long EstimatedTextureMemoryBytes = 0,
    long EstimatedGeometryMemoryBytes = 0,
    bool RequiresConfirmation = false,
    string WarningMessage = "")
{
    public long EstimatedTotalGraphicsMemoryBytes =>
        checked(EstimatedTextureMemoryBytes + EstimatedGeometryMemoryBytes);

    public string MetricsSummary =>
        $"文件 {FileSizeBytes / 1024d / 1024d:F1} MiB · {VertexCount:N0} 顶点 · {TriangleCount:N0} 三角面 · " +
        $"{JointCount:N0} 骨骼关节 · {AnimationCount:N0} 动画 · {MorphTargetCount:N0} Morph · " +
        $"纹理估算 {EstimatedTextureMemoryBytes / 1024d / 1024d:F1} MiB · " +
        $"几何估算 {EstimatedGeometryMemoryBytes / 1024d / 1024d:F1} MiB · " +
        $"合计 {EstimatedTotalGraphicsMemoryBytes / 1024d / 1024d:F1} MiB";
}

public static class GlbAssetInspector
{
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinaryChunkType = 0x004E4942;

    public const long SoftWarningFileBytes = 20L * 1024 * 1024;
    public const long MaximumFileBytes = 100L * 1024 * 1024;
    public const long SoftWarningTextureMemoryBytes = 128L * 1024 * 1024;
    public const long MaximumTextureMemoryBytes = 256L * 1024 * 1024;
    public const long SoftWarningGeometryMemoryBytes = 128L * 1024 * 1024;
    public const long MaximumGeometryMemoryBytes = 256L * 1024 * 1024;
    public const long SoftWarningTotalMemoryBytes = 192L * 1024 * 1024;
    public const long MaximumTotalMemoryBytes = 384L * 1024 * 1024;

    private const int MaximumJsonBytes = 8 * 1024 * 1024;
    private const int MaximumNodeCount = 512;
    private const int MaximumMeshCount = 128;
    private const int MaximumAccessorCount = 2048;
    private const int MaximumBufferViewCount = 2048;
    private const int MaximumMaterialCount = 64;
    private const int MaximumImageCount = 16;
    private const int MaximumTextureCount = 16;
    private const int MaximumSamplerCount = 16;
    private const int MaximumSceneCount = 64;
    private const int MaximumImageDimension = 4096;
    private const int MaximumPrimitiveCount = 256;
    private const int SoftWarningVertexCount = 500_000;
    private const int MaximumVertexCount = 1_000_000;
    private const int SoftWarningTriangleCount = 250_000;
    private const int MaximumTriangleCount = 500_000;
    private const int MaximumSkinCount = 8;
    private const int MaximumJointsPerSkin = 256;
    private const int MaximumTotalJointCount = 512;
    private const int MaximumAnimationCount = 32;
    // The bundled Bichon LODs contain 680 channels (85 channels × 8 clips).
    // Keep the stricter 512-channel ceiling for untrusted user imports.
    private const int MaximumAnimationChannelCount = 512;
    private const int MaximumBundledRuntimeAnimationChannelCount = 768;
    private const int MaximumAnimationKeyframeCount = 500_000;
    private const int MaximumMorphTargetsPerPrimitive = 32;
    private const int MaximumTotalMorphTargets = 256;

    private static readonly HashSet<string> UnsupportedExtensions = new(StringComparer.Ordinal)
    {
        "KHR_draco_mesh_compression",
        "EXT_meshopt_compression",
        "KHR_texture_basisu",
        "EXT_texture_webp"
    };

    public static GlbInspectionResult InspectFile(string path) =>
        InspectFileCore(path, MaximumAnimationChannelCount);

    /// <summary>
    /// Inspects a model shipped inside the application package. This higher animation-channel
    /// ceiling is not available to user-supplied GLB files.
    /// </summary>
    public static GlbInspectionResult InspectBundledRuntimeAsset(string path) =>
        InspectFileCore(path, MaximumBundledRuntimeAnimationChannelCount);

    private static GlbInspectionResult InspectFileCore(string path, int maximumAnimationChannelCount)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
                return Invalid("模型路径为空。");
            if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
                return Invalid("只允许导入本机文件，不接受网络共享路径。");

            var fullPath = Path.GetFullPath(path);
            var file = new FileInfo(fullPath);
            if (!file.Exists)
                return Invalid("未找到 GLB 文件。");
            if (file.Length < 28 || file.Length > MaximumFileBytes)
                return Invalid($"GLB 文件必须在 28 字节至 {MaximumFileBytes / 1024 / 1024} MiB 之间。", file.Length);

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
            if (BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..8]) != JsonChunkType ||
                jsonLength < 2 || jsonLength > MaximumJsonBytes || jsonLength % 4 != 0 ||
                stream.Position + jsonLength + 8 > stream.Length)
                return Invalid("GLB JSON 数据块无效或超过 8 MiB。", file.Length);

            var jsonBytes = new byte[jsonLength];
            stream.ReadExactly(jsonBytes);
            using var document = JsonDocument.Parse(jsonBytes, new JsonDocumentOptions { MaxDepth = 64 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Invalid("GLB JSON 根节点无效。");
            if (!root.TryGetProperty("asset", out var asset) ||
                asset.ValueKind != JsonValueKind.Object ||
                !asset.TryGetProperty("version", out var version) ||
                version.ValueKind != JsonValueKind.String ||
                version.GetString() != "2.0")
                return Invalid("模型不是有效的 glTF 2.0 资产。");

            if (!root.TryGetProperty("buffers", out var buffers) ||
                buffers.ValueKind != JsonValueKind.Array || buffers.GetArrayLength() != 1)
                return Invalid("只允许一个自包含 GLB 二进制缓冲区。");
            var buffer = buffers[0];
            if (buffer.ValueKind != JsonValueKind.Object || buffer.TryGetProperty("uri", out _))
                return Invalid("模型引用了外部资源 URI，已拒绝加载。");

            if (root.TryGetProperty("extensionsRequired", out var requiredExtensions) &&
                (requiredExtensions.ValueKind != JsonValueKind.Array || requiredExtensions.GetArrayLength() > 0))
                return Invalid("模型声明了当前本地运行时不支持的必需扩展。");
            if (root.TryGetProperty("extensionsUsed", out var usedExtensions))
            {
                if (usedExtensions.ValueKind != JsonValueKind.Array)
                    return Invalid("模型扩展声明无效。");
                foreach (var extension in usedExtensions.EnumerateArray())
                {
                    if (extension.ValueKind != JsonValueKind.String)
                        return Invalid("模型扩展名称无效。");
                    if (UnsupportedExtensions.Contains(extension.GetString()!))
                        return Invalid("模型使用了当前本地运行时没有解码器的压缩扩展。");
                }
            }

            if (!HasBoundedArray(root, "nodes", 1, MaximumNodeCount) ||
                !HasBoundedArray(root, "meshes", 1, MaximumMeshCount) ||
                !HasBoundedArray(root, "accessors", 1, MaximumAccessorCount) ||
                !HasBoundedArray(root, "bufferViews", 1, MaximumBufferViewCount) ||
                !HasBoundedArray(root, "materials", 0, MaximumMaterialCount) ||
                !HasBoundedArray(root, "animations", 0, MaximumAnimationCount) ||
                !HasBoundedArray(root, "skins", 0, MaximumSkinCount) ||
                !HasBoundedArray(root, "textures", 0, MaximumTextureCount) ||
                !HasBoundedArray(root, "samplers", 0, MaximumSamplerCount) ||
                !HasBoundedArray(root, "scenes", 0, MaximumSceneCount) ||
                !HasBoundedArray(root, "images", 0, MaximumImageCount))
                return Invalid("模型节点、网格、材质、纹理、骨架或访问器数量超出导入限制。");

            stream.ReadExactly(chunkHeader);
            var binaryLength = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[..4]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..8]) != BinaryChunkType ||
                binaryLength == 0 || binaryLength % 4 != 0 ||
                stream.Position + binaryLength != stream.Length)
                return Invalid("GLB BIN 数据块无效。", file.Length);
            var binaryDataOffset = stream.Position;

            if (!buffer.TryGetProperty("byteLength", out var declaredLengthElement) ||
                !declaredLengthElement.TryGetInt64(out var declaredBufferLength) ||
                declaredBufferLength <= 0 || declaredBufferLength > binaryLength ||
                binaryLength - declaredBufferLength > 3)
                return Invalid("GLB 二进制缓冲区长度声明无效。", file.Length);

            var bufferViews = root.GetProperty("bufferViews");
            foreach (var view in bufferViews.EnumerateArray())
            {
                if (view.ValueKind != JsonValueKind.Object)
                    return Invalid("GLB 缓冲视图结构无效。");
                var bufferIndex = view.TryGetProperty("buffer", out var bufferElement) ? GetInt32(bufferElement, -1) : 0;
                var byteOffset = view.TryGetProperty("byteOffset", out var offsetElement) ? GetInt64(offsetElement, -1) : 0;
                var byteLength = view.TryGetProperty("byteLength", out var lengthElement) ? GetInt64(lengthElement, -1) : -1;
                if (bufferIndex != 0 || byteOffset < 0 || byteLength <= 0 ||
                    byteOffset > declaredBufferLength || byteLength > declaredBufferLength - byteOffset)
                    return Invalid("GLB 缓冲视图引用越界或外部缓冲区。");
                if (view.TryGetProperty("byteStride", out var strideElement))
                {
                    var stride = GetInt32(strideElement, -1);
                    if (stride < 4 || stride > 252 || stride % 4 != 0)
                        return Invalid("GLB 缓冲视图步长无效。");
                }
            }

            var accessors = root.GetProperty("accessors");
            foreach (var accessor in accessors.EnumerateArray())
            {
                if (accessor.ValueKind != JsonValueKind.Object ||
                    !accessor.TryGetProperty("count", out var countElement) ||
                    !countElement.TryGetInt32(out var accessorCount) ||
                    accessorCount < 1 || accessorCount > 2_000_000 ||
                    !accessor.TryGetProperty("componentType", out var componentElement) ||
                    GetInt32(componentElement, -1) is not (5120 or 5121 or 5122 or 5123 or 5125 or 5126) ||
                    !accessor.TryGetProperty("type", out var typeElement) ||
                    typeElement.ValueKind != JsonValueKind.String ||
                    typeElement.GetString() is not ("SCALAR" or "VEC2" or "VEC3" or "VEC4" or "MAT2" or "MAT3" or "MAT4"))
                    return Invalid("模型访问器格式无效或数量超出限制。");
                var hasBaseBufferView = accessor.TryGetProperty("bufferView", out var accessorView);
                var accessorViewIndex = hasBaseBufferView ? GetInt32(accessorView, -1) : -1;
                if (hasBaseBufferView &&
                    (accessorViewIndex < 0 || accessorViewIndex >= bufferViews.GetArrayLength()))
                    return Invalid("模型访问器缺少有效缓冲视图引用。");

                var componentType = GetInt32(componentElement, -1);
                var componentBytes = GetComponentByteSize(componentType);
                var elementBytes = GetAccessorElementSize(typeElement.GetString()!, componentBytes);
                var accessorOffset = accessor.TryGetProperty("byteOffset", out var accessorOffsetElement)
                    ? GetInt64(accessorOffsetElement, -1)
                    : 0;
                if (accessorOffset < 0 || accessorOffset % componentBytes != 0)
                    return Invalid("模型访问器偏移或步长无效。");

                if (hasBaseBufferView)
                {
                    var view = bufferViews[accessorViewIndex];
                    var viewOffset = view.TryGetProperty("byteOffset", out var viewOffsetElement)
                        ? GetInt64(viewOffsetElement, -1)
                        : 0;
                    var stride = view.TryGetProperty("byteStride", out var strideElement)
                        ? GetInt32(strideElement, -1)
                        : elementBytes;
                    var viewLength = GetInt64(view.GetProperty("byteLength"), -1);
                    if (viewOffset < 0 || (viewOffset + accessorOffset) % componentBytes != 0 ||
                        stride < elementBytes || stride % componentBytes != 0 || viewLength < 0)
                        return Invalid("模型访问器偏移或步长无效。");
                    var requiredLength = checked(accessorOffset + (long)(accessorCount - 1) * stride + elementBytes);
                    if (requiredLength > viewLength)
                        return Invalid("模型访问器数据长度超出其缓冲视图范围。");
                }
                else if (accessorOffset != 0)
                {
                    return Invalid("未绑定缓冲视图的访问器不能声明非零字节偏移。");
                }
                else if (!accessor.TryGetProperty("sparse", out _))
                {
                    return Invalid("未绑定缓冲视图的访问器必须声明 Sparse 数据。");
                }

                if (accessor.TryGetProperty("sparse", out var sparse) &&
                    !TryValidateSparseAccessor(
                        stream,
                        binaryDataOffset,
                        bufferViews,
                        sparse,
                        accessorCount,
                        componentBytes,
                        elementBytes,
                        out var sparseError))
                    return Invalid(sparseError);
            }

            var nodes = root.GetProperty("nodes");
            var meshes = root.GetProperty("meshes");
            var materialItems = GetOptionalArray(root, "materials");
            foreach (var node in nodes.EnumerateArray())
            {
                if (node.ValueKind != JsonValueKind.Object)
                    return Invalid("模型节点结构无效。");
                if (node.TryGetProperty("mesh", out var meshIndex) &&
                    (GetInt32(meshIndex, -1) < 0 || GetInt32(meshIndex, -1) >= meshes.GetArrayLength()))
                    return Invalid("模型节点引用了不存在的网格。");
                if (node.TryGetProperty("skin", out var skinIndex))
                {
                    if (!node.TryGetProperty("mesh", out _) ||
                        !root.TryGetProperty("skins", out var skinsForNode) ||
                        GetInt32(skinIndex, -1) < 0 || GetInt32(skinIndex, -1) >= skinsForNode.GetArrayLength())
                        return Invalid("带骨架的模型节点必须引用有效网格和骨架。");
                }
                if (node.TryGetProperty("children", out var children))
                {
                    if (children.ValueKind != JsonValueKind.Array)
                        return Invalid("模型节点子级列表无效。");
                    foreach (var child in children.EnumerateArray())
                    {
                        var childIndex = GetInt32(child, -1);
                        if (childIndex < 0 || childIndex >= nodes.GetArrayLength())
                            return Invalid("模型节点子级索引越界。");
                    }
                }
            }

            if (!TryValidateNodeHierarchy(root, nodes, out var nodeHierarchyError))
                return Invalid(nodeHierarchyError);

            var primitiveCount = 0;
            var vertexCount = 0;
            var triangleCount = 0;
            var morphTargetCount = 0;
            var meshMorphTargetCounts = new int[meshes.GetArrayLength()];
            var meshIndexForMorphs = 0;
            long estimatedGeometryBytes = 0;
            foreach (var mesh in meshes.EnumerateArray())
            {
                if (mesh.ValueKind != JsonValueKind.Object ||
                    !mesh.TryGetProperty("primitives", out var primitives) ||
                    primitives.ValueKind != JsonValueKind.Array || primitives.GetArrayLength() < 1)
                    return Invalid("模型网格缺少有效图元。");

                var meshMorphTargetCount = -1;
                foreach (var primitive in primitives.EnumerateArray())
                {
                    var currentMorphTargetCount =
                        primitive.TryGetProperty("targets", out var primitiveTargetsForMesh) &&
                        primitiveTargetsForMesh.ValueKind == JsonValueKind.Array
                            ? primitiveTargetsForMesh.GetArrayLength()
                            : 0;
                    if (meshMorphTargetCount >= 0 && meshMorphTargetCount != currentMorphTargetCount)
                        return Invalid("同一网格的所有图元必须声明相同数量的 Morph Target。");
                    meshMorphTargetCount = currentMorphTargetCount;
                    primitiveCount++;
                    if (primitiveCount > MaximumPrimitiveCount)
                        return Invalid("模型图元数量超过 256 个的导入上限。");
                    if (primitive.ValueKind != JsonValueKind.Object ||
                        (primitive.TryGetProperty("mode", out var mode) && GetInt32(mode, -1) != 4))
                        return Invalid("当前导入版本只支持三角形网格图元。");
                    if (!primitive.TryGetProperty("attributes", out var attributes) ||
                        attributes.ValueKind != JsonValueKind.Object ||
                        !attributes.TryGetProperty("POSITION", out var positionAccessorElement))
                        return Invalid("模型图元缺少 POSITION 顶点访问器。");

                    foreach (var attribute in attributes.EnumerateObject())
                    {
                        var attributeIndex = GetInt32(attribute.Value, -1);
                        if (attributeIndex < 0 || attributeIndex >= accessors.GetArrayLength())
                            return Invalid("模型顶点属性引用了不存在的访问器。");
                    }

                    if (primitive.TryGetProperty("material", out var materialIndex) &&
                        (GetInt32(materialIndex, -1) < 0 || GetInt32(materialIndex, -1) >= materialItems.Length))
                        return Invalid("模型图元引用了不存在的材质。");

                    var positionAccessorIndex = GetInt32(positionAccessorElement, -1);
                    if (positionAccessorIndex < 0 || positionAccessorIndex >= accessors.GetArrayLength())
                        return Invalid("模型 POSITION 访问器索引越界。");
                    var positionAccessor = accessors[positionAccessorIndex];
                    if (positionAccessor.GetProperty("type").GetString() != "VEC3" ||
                        GetInt32(positionAccessor.GetProperty("componentType"), -1) != 5126)
                        return Invalid("模型 POSITION 必须使用 FLOAT VEC3 访问器。");
                    var primitiveVertices = GetInt32(positionAccessor.GetProperty("count"), -1);
                    if (primitiveVertices < 3)
                        return Invalid("模型 POSITION 顶点数量无效。");

                    long attributeBytesPerVertex = 0;
                    foreach (var attribute in attributes.EnumerateObject())
                    {
                        var attributeAccessor = accessors[GetInt32(attribute.Value, -1)];
                        if (GetInt32(attributeAccessor.GetProperty("count"), -1) != primitiveVertices)
                            return Invalid("模型顶点属性的元素数量与 POSITION 不一致。");
                        var attributeComponentBytes = GetComponentByteSize(
                            GetInt32(attributeAccessor.GetProperty("componentType"), -1));
                        attributeBytesPerVertex = checked(attributeBytesPerVertex +
                            GetAccessorElementSize(
                                attributeAccessor.GetProperty("type").GetString()!,
                                attributeComponentBytes));
                    }

                    var indexCount = primitiveVertices;
                    var indexBytesPerElement = 0;
                    if (primitive.TryGetProperty("indices", out var indicesElement))
                    {
                        var indexAccessorIndex = GetInt32(indicesElement, -1);
                        if (indexAccessorIndex < 0 || indexAccessorIndex >= accessors.GetArrayLength())
                            return Invalid("模型图元索引访问器越界。");
                        var indexAccessor = accessors[indexAccessorIndex];
                        var indexComponentType = GetInt32(indexAccessor.GetProperty("componentType"), -1);
                        if (indexAccessor.GetProperty("type").GetString() != "SCALAR" ||
                            indexComponentType is not (5121 or 5123 or 5125))
                            return Invalid("模型索引访问器格式无效。");
                        indexCount = GetInt32(indexAccessor.GetProperty("count"), -1);
                        indexBytesPerElement = GetComponentByteSize(indexComponentType);
                    }
                    if (indexCount < 3 || indexCount % 3 != 0)
                        return Invalid("模型三角形索引数量无效。");
                    if (primitive.TryGetProperty("indices", out var validatedIndicesElement) &&
                        !TryValidateIndexAccessor(
                            stream,
                            binaryDataOffset,
                            bufferViews,
                            accessors[GetInt32(validatedIndicesElement, -1)],
                            primitiveVertices,
                            out var indexValidationError))
                        return Invalid(indexValidationError);

                    vertexCount = checked(vertexCount + primitiveVertices);
                    triangleCount = checked(triangleCount + indexCount / 3);
                    if (vertexCount > MaximumVertexCount)
                        return Invalid("模型顶点数量超过 1,000,000 的导入上限。");
                    if (triangleCount > MaximumTriangleCount)
                        return Invalid("模型超过 500,000 个三角面的导入上限。");

                    var primitiveMorphTargets = 0;
                    long morphBytesPerVertex = 0;
                    if (primitive.TryGetProperty("targets", out var targets))
                    {
                        if (targets.ValueKind != JsonValueKind.Array ||
                            targets.GetArrayLength() > MaximumMorphTargetsPerPrimitive)
                            return Invalid("模型单个图元 Morph Target 数量超过 32 个。");
                        primitiveMorphTargets = targets.GetArrayLength();
                        foreach (var target in targets.EnumerateArray())
                        {
                            if (target.ValueKind != JsonValueKind.Object)
                                return Invalid("模型 Morph Target 结构无效。");
                            foreach (var targetAttribute in target.EnumerateObject())
                            {
                                var targetAccessorIndex = GetInt32(targetAttribute.Value, -1);
                                if (targetAccessorIndex < 0 || targetAccessorIndex >= accessors.GetArrayLength())
                                    return Invalid("模型 Morph Target 引用了不存在的访问器。");
                                var targetAccessor = accessors[targetAccessorIndex];
                                if (targetAttribute.Name is not ("POSITION" or "NORMAL" or "TANGENT") ||
                                    targetAccessor.GetProperty("type").GetString() != "VEC3" ||
                                    GetInt32(targetAccessor.GetProperty("componentType"), -1) != 5126)
                                    return Invalid("Morph Target 仅支持 FLOAT VEC3 的 POSITION、NORMAL 或 TANGENT 属性。");
                                if (GetInt32(targetAccessor.GetProperty("count"), -1) != primitiveVertices)
                                    return Invalid("模型 Morph Target 的元素数量与 POSITION 不一致。");
                                morphBytesPerVertex = checked(morphBytesPerVertex +
                                    GetAccessorElementSize(
                                        targetAccessor.GetProperty("type").GetString()!,
                                        GetComponentByteSize(GetInt32(targetAccessor.GetProperty("componentType"), -1))));
                            }
                        }
                        morphTargetCount = checked(morphTargetCount + primitiveMorphTargets);
                        if (morphTargetCount > MaximumTotalMorphTargets)
                            return Invalid("模型总 Morph Target 数量超过 256 个。");
                    }

                    var primitiveGeometryBytes = checked(
                        (long)primitiveVertices * (attributeBytesPerVertex + morphBytesPerVertex) +
                        (long)indexCount * indexBytesPerElement);
                    primitiveGeometryBytes = checked((primitiveGeometryBytes * 5 + 3) / 4);
                    estimatedGeometryBytes = checked(estimatedGeometryBytes + primitiveGeometryBytes);
                    if (estimatedGeometryBytes > MaximumGeometryMemoryBytes)
                        return Invalid("模型估算几何 GPU 缓冲区超过 256 MiB 的导入预算。");
                }

                meshMorphTargetCounts[meshIndexForMorphs] = Math.Max(0, meshMorphTargetCount);
                if (mesh.TryGetProperty("weights", out var meshWeights) &&
                    (meshWeights.ValueKind != JsonValueKind.Array ||
                     meshWeights.GetArrayLength() != meshMorphTargetCounts[meshIndexForMorphs]))
                    return Invalid("网格默认权重数量必须与 Morph Target 数量一致。");
                meshIndexForMorphs++;
            }

            foreach (var node in nodes.EnumerateArray())
            {
                if (!node.TryGetProperty("weights", out var nodeWeights)) continue;
                if (!node.TryGetProperty("mesh", out var nodeMeshElement))
                    return Invalid("声明 Morph 权重的节点必须引用网格。");
                var nodeMeshIndex = GetInt32(nodeMeshElement, -1);
                if (nodeMeshIndex < 0 || nodeMeshIndex >= meshMorphTargetCounts.Length ||
                    nodeWeights.ValueKind != JsonValueKind.Array ||
                    nodeWeights.GetArrayLength() != meshMorphTargetCounts[nodeMeshIndex])
                    return Invalid("节点权重数量必须与其网格 Morph Target 数量一致。");
            }

            var skinItems = GetOptionalArray(root, "skins");
            var skinCount = skinItems.Length;
            var jointCount = 0;
            foreach (var skin in skinItems)
            {
                if (skin.ValueKind != JsonValueKind.Object ||
                    !skin.TryGetProperty("joints", out var joints) ||
                    joints.ValueKind != JsonValueKind.Array ||
                    joints.GetArrayLength() < 1 || joints.GetArrayLength() > MaximumJointsPerSkin)
                    return Invalid("模型骨架关节数量无效或超过单个骨架 256 个的上限。");
                jointCount = checked(jointCount + joints.GetArrayLength());
                if (jointCount > MaximumTotalJointCount)
                    return Invalid("模型骨架总关节数量超过 512 个的导入上限。");
                var uniqueJoints = new HashSet<int>();
                foreach (var joint in joints.EnumerateArray())
                {
                    var jointIndex = GetInt32(joint, -1);
                    if (jointIndex < 0 || jointIndex >= nodes.GetArrayLength() || !uniqueJoints.Add(jointIndex))
                        return Invalid("模型骨架引用了无效或重复的关节节点。");
                }
                if (skin.TryGetProperty("skeleton", out var skeletonElement) &&
                    (GetInt32(skeletonElement, -1) < 0 || GetInt32(skeletonElement, -1) >= nodes.GetArrayLength()))
                    return Invalid("模型骨架根节点引用无效。");
                if (skin.TryGetProperty("inverseBindMatrices", out var inverseBindMatrices))
                {
                    var inverseAccessorIndex = GetInt32(inverseBindMatrices, -1);
                    if (inverseAccessorIndex < 0 || inverseAccessorIndex >= accessors.GetArrayLength())
                        return Invalid("模型骨架 inverse bind matrices 引用了不存在的访问器。");
                    var inverseAccessor = accessors[inverseAccessorIndex];
                    if (inverseAccessor.GetProperty("type").GetString() != "MAT4" ||
                        GetInt32(inverseAccessor.GetProperty("componentType"), -1) != 5126 ||
                        GetInt32(inverseAccessor.GetProperty("count"), -1) != joints.GetArrayLength())
                        return Invalid("inverse bind matrices 必须是与关节数量一致的 FLOAT MAT4 访问器。");
                }
            }

            var animationItems = GetOptionalArray(root, "animations");
            var animationCount = animationItems.Length;
            var animationChannelCount = 0;
            var animationKeyframeCount = 0;
            foreach (var animation in animationItems)
            {
                if (animation.ValueKind != JsonValueKind.Object ||
                    !animation.TryGetProperty("channels", out var channels) ||
                    channels.ValueKind != JsonValueKind.Array ||
                    !animation.TryGetProperty("samplers", out var samplers) ||
                    samplers.ValueKind != JsonValueKind.Array)
                    return Invalid("模型动画通道或采样器列表无效。");
                animationChannelCount = checked(animationChannelCount + channels.GetArrayLength());
                if (animationChannelCount > maximumAnimationChannelCount)
                    return Invalid($"模型动画通道超过 {maximumAnimationChannelCount} 个的检查上限。");
                foreach (var channel in channels.EnumerateArray())
                {
                    var samplerIndex = channel.TryGetProperty("sampler", out var samplerElement)
                        ? GetInt32(samplerElement, -1)
                        : -1;
                    if (samplerIndex < 0 || samplerIndex >= samplers.GetArrayLength() ||
                        !channel.TryGetProperty("target", out var target) ||
                        target.ValueKind != JsonValueKind.Object)
                        return Invalid("模型动画通道引用无效。");
                    if (!target.TryGetProperty("node", out var targetNode) ||
                        GetInt32(targetNode, -1) < 0 || GetInt32(targetNode, -1) >= nodes.GetArrayLength() ||
                        !target.TryGetProperty("path", out var targetPath) ||
                        targetPath.ValueKind != JsonValueKind.String ||
                        targetPath.GetString() is not ("translation" or "rotation" or "scale" or "weights"))
                        return Invalid("模型动画通道目标节点或路径无效。");
                    var sampler = samplers[samplerIndex];
                    if (sampler.ValueKind != JsonValueKind.Object)
                        return Invalid("模型动画采样器结构无效。");
                    var inputIndex = sampler.TryGetProperty("input", out var input) ? GetInt32(input, -1) : -1;
                    var outputIndex = sampler.TryGetProperty("output", out var output) ? GetInt32(output, -1) : -1;
                    if (inputIndex < 0 || inputIndex >= accessors.GetArrayLength() ||
                        outputIndex < 0 || outputIndex >= accessors.GetArrayLength())
                        return Invalid("模型动画采样器引用了无效访问器。");

                    var inputAccessor = accessors[inputIndex];
                    var outputAccessor = accessors[outputIndex];
                    if (inputAccessor.GetProperty("type").GetString() != "SCALAR" ||
                        GetInt32(inputAccessor.GetProperty("componentType"), -1) != 5126 ||
                        GetInt32(outputAccessor.GetProperty("componentType"), -1) != 5126)
                        return Invalid("动画输入必须为 FLOAT SCALAR，输出必须使用 FLOAT 访问器。");

                    var interpolation = sampler.TryGetProperty("interpolation", out var interpolationElement)
                        ? interpolationElement.GetString()
                        : "LINEAR";
                    if (interpolation is not ("LINEAR" or "STEP" or "CUBICSPLINE"))
                        return Invalid("模型动画插值模式无效。");
                    var interpolationMultiplier = interpolation == "CUBICSPLINE" ? 3 : 1;
                    var targetPathName = targetPath.GetString()!;
                    var expectedOutputType = targetPathName switch
                    {
                        "translation" or "scale" => "VEC3",
                        "rotation" => "VEC4",
                        "weights" => "SCALAR",
                        _ => string.Empty
                    };
                    if (outputAccessor.GetProperty("type").GetString() != expectedOutputType)
                        return Invalid("动画输出 accessor 类型与目标路径不匹配。");

                    var inputKeyframeCount = GetInt32(inputAccessor.GetProperty("count"), 0);
                    var expectedOutputCount = checked(inputKeyframeCount * interpolationMultiplier);
                    if (targetPathName == "weights")
                    {
                        var targetNodeIndex = GetInt32(targetNode, -1);
                        var targetNodeElement = nodes[targetNodeIndex];
                        if (!targetNodeElement.TryGetProperty("mesh", out var targetMeshElement))
                            return Invalid("weights 动画目标节点必须引用包含 Morph Target 的网格。");
                        var targetMeshIndex = GetInt32(targetMeshElement, -1);
                        if (targetMeshIndex < 0 || targetMeshIndex >= meshMorphTargetCounts.Length ||
                            meshMorphTargetCounts[targetMeshIndex] < 1)
                            return Invalid("weights 动画目标网格缺少 Morph Target。");
                        expectedOutputCount = checked(expectedOutputCount * meshMorphTargetCounts[targetMeshIndex]);
                    }
                    if (GetInt32(outputAccessor.GetProperty("count"), -1) != expectedOutputCount)
                        return Invalid("动画输出 accessor 元素数量与输入关键帧、插值模式或 Morph 权重数量不匹配。");

                    animationKeyframeCount = checked(animationKeyframeCount + inputKeyframeCount);
                    if (animationKeyframeCount > MaximumAnimationKeyframeCount)
                        return Invalid("模型动画关键帧总数超过 500,000 的导入上限。");
                }
            }

            var imageItems = GetOptionalArray(root, "images");
            var textureItems = GetOptionalArray(root, "textures");
            var samplerItems = GetOptionalArray(root, "samplers");
            var imageCount = imageItems.Length;
            foreach (var sampler in samplerItems)
            {
                if (sampler.ValueKind != JsonValueKind.Object)
                    return Invalid("模型纹理采样器结构无效。");
                if (sampler.TryGetProperty("magFilter", out var magFilter) &&
                    GetInt32(magFilter, -1) is not (9728 or 9729))
                    return Invalid("模型纹理采样器 magFilter 值无效。");
                if (sampler.TryGetProperty("minFilter", out var minFilter) &&
                    GetInt32(minFilter, -1) is not (9728 or 9729 or 9984 or 9985 or 9986 or 9987))
                    return Invalid("模型纹理采样器 minFilter 值无效。");
                foreach (var wrapName in new[] { "wrapS", "wrapT" })
                {
                    if (sampler.TryGetProperty(wrapName, out var wrapMode) &&
                        GetInt32(wrapMode, -1) is not (33071 or 33648 or 10497))
                        return Invalid("模型纹理采样器 wrapS/wrapT 值无效。");
                }
            }

            var imageHasTexture = new bool[imageCount];
            var imageRequiresMipmaps = new bool[imageCount];
            foreach (var texture in textureItems)
            {
                if (texture.ValueKind != JsonValueKind.Object ||
                    !texture.TryGetProperty("source", out var source) ||
                    GetInt32(source, -1) < 0 || GetInt32(source, -1) >= imageCount)
                    return Invalid("模型纹理引用了不存在的嵌入图像。");

                var imageIndex = GetInt32(source, -1);
                var textureRequiresMipmaps = true; // glTF 2.0 default minFilter is LINEAR_MIPMAP_LINEAR.
                if (texture.TryGetProperty("sampler", out var samplerIndex))
                {
                    var samplerIndexValue = GetInt32(samplerIndex, -1);
                    if (samplerIndexValue < 0 || samplerIndexValue >= samplerItems.Length)
                        return Invalid("模型纹理引用了不存在的采样器.");

                    var sampler = samplerItems[samplerIndexValue];
                    var minFilter = sampler.TryGetProperty("minFilter", out var minFilterElement)
                        ? GetInt32(minFilterElement, 9987)
                        : 9987;
                    textureRequiresMipmaps = minFilter is not (9728 or 9729);
                }

                imageHasTexture[imageIndex] = true;
                imageRequiresMipmaps[imageIndex] |= textureRequiresMipmaps;
            }

            foreach (var material in materialItems)
            {
                if (material.ValueKind != JsonValueKind.Object)
                    return Invalid("模型材质结构无效。");
                if (material.TryGetProperty("pbrMetallicRoughness", out var pbr))
                {
                    if (pbr.ValueKind != JsonValueKind.Object)
                        return Invalid("模型 PBR 材质结构无效。");
                    foreach (var textureInfoName in new[] { "baseColorTexture", "metallicRoughnessTexture" })
                    {
                        if (pbr.TryGetProperty(textureInfoName, out var textureInfo) &&
                            !TryValidateTextureInfo(textureInfo, textureItems.Length))
                            return Invalid("模型 PBR 材质纹理引用无效。");
                    }
                }
                foreach (var textureInfoName in new[] { "normalTexture", "occlusionTexture", "emissiveTexture" })
                {
                    if (material.TryGetProperty(textureInfoName, out var textureInfo) &&
                        !TryValidateTextureInfo(textureInfo, textureItems.Length))
                        return Invalid("模型材质纹理引用无效。");
                }
            }

            long estimatedTextureBytes = 0;
            for (var imageIndex = 0; imageIndex < imageItems.Length; imageIndex++)
            {
                var image = imageItems[imageIndex];
                if (image.ValueKind != JsonValueKind.Object ||
                    image.TryGetProperty("uri", out _) ||
                    !image.TryGetProperty("bufferView", out var imageViewElement) ||
                    !image.TryGetProperty("mimeType", out var mimeTypeElement) ||
                    mimeTypeElement.ValueKind != JsonValueKind.String)
                    return Invalid("模型图像必须使用 GLB 内嵌资源。");
                var imageViewIndex = GetInt32(imageViewElement, -1);
                if (imageViewIndex < 0 || imageViewIndex >= bufferViews.GetArrayLength())
                    return Invalid("模型图像引用了不存在的缓冲视图。");
                var imageView = bufferViews[imageViewIndex];
                var imageOffset = imageView.TryGetProperty("byteOffset", out var imageOffsetElement)
                    ? GetInt64(imageOffsetElement, -1)
                    : 0;
                var imageLength = GetInt64(imageView.GetProperty("byteLength"), 0);
                if (imageLength < 8 || imageLength > 64L * 1024 * 1024)
                    return Invalid("模型单张嵌入图像数据长度无效或超过 64 MiB。");

                var mimeType = mimeTypeElement.GetString();
                if (!TryReadImageDimensions(stream, binaryDataOffset + imageOffset, imageLength, mimeType, out var width, out var height))
                    return Invalid("模型图像格式或尺寸头无效；仅支持有效的 PNG/JPEG 内嵌纹理。");
                if (width < 1 || height < 1 || width > MaximumImageDimension || height > MaximumImageDimension)
                    return Invalid("模型纹理单边尺寸不能超过 4096 像素。");

                // Images not referenced by a texture retain the conservative mipmapped estimate.
                // For referenced images, any texture using this image may require a mip chain.
                var requiresMipmaps = !imageHasTexture[imageIndex] || imageRequiresMipmaps[imageIndex];
                var imageMemoryBytes = EstimateRgba8TextureMemoryBytes(width, height, requiresMipmaps);
                estimatedTextureBytes = checked(estimatedTextureBytes + imageMemoryBytes);
                if (estimatedTextureBytes > MaximumTextureMemoryBytes)
                    return Invalid("模型估算纹理解码/GPU 内存超过 256 MiB 的导入预算。");
            }

            var estimatedTotalMemoryBytes = checked(estimatedTextureBytes + estimatedGeometryBytes);
            if (estimatedTotalMemoryBytes > MaximumTotalMemoryBytes)
                return Invalid("模型估算纹理与几何资源总量超过 384 MiB 的导入预算。");

            var warnings = new List<string>();
            if (file.Length > SoftWarningFileBytes)
                warnings.Add($"文件体积超过软提示阈值 {SoftWarningFileBytes / 1024 / 1024} MiB");
            if (vertexCount > SoftWarningVertexCount)
                warnings.Add($"顶点数量较高（{vertexCount:N0}）");
            if (triangleCount > SoftWarningTriangleCount)
                warnings.Add($"三角面数量较高（{triangleCount:N0}）");
            if (estimatedTextureBytes > SoftWarningTextureMemoryBytes)
                warnings.Add($"纹理估算内存较高（{estimatedTextureBytes / 1024d / 1024d:F1} MiB）");
            if (estimatedGeometryBytes > SoftWarningGeometryMemoryBytes)
                warnings.Add($"几何缓冲区估算内存较高（{estimatedGeometryBytes / 1024d / 1024d:F1} MiB）");
            if (estimatedTotalMemoryBytes > SoftWarningTotalMemoryBytes)
                warnings.Add($"纹理与几何资源总估算较高（{estimatedTotalMemoryBytes / 1024d / 1024d:F1} MiB）");

            return new GlbInspectionResult(
                true,
                "GLB 2.0 结构与本地资源检查通过。",
                file.Length,
                nodes.GetArrayLength(),
                meshes.GetArrayLength(),
                vertexCount,
                triangleCount,
                primitiveCount,
                skinCount,
                jointCount,
                animationCount,
                animationChannelCount,
                morphTargetCount,
                imageCount,
                estimatedTextureBytes,
                estimatedGeometryBytes,
                warnings.Count > 0,
                warnings.Count == 0 ? string.Empty : "该模型通过安全校验，但资源规模偏大：\n- " + string.Join("\n- ", warnings));
        }
        catch (Exception)
        {
            return Invalid("无法读取或解析 GLB 文件；文件可能损坏或包含无效结构。");
        }
    }

    private static bool TryValidateIndexAccessor(
        FileStream stream,
        long binaryDataOffset,
        JsonElement bufferViews,
        JsonElement accessor,
        int vertexCount,
        out string error)
    {
        error = "模型索引访问器数据无效。";
        var componentType = GetInt32(accessor.GetProperty("componentType"), -1);
        var componentBytes = GetComponentByteSize(componentType);
        var count = GetInt32(accessor.GetProperty("count"), -1);
        if (count < 1 || componentType is not (5121 or 5123 or 5125))
            return false;

        if (accessor.TryGetProperty("bufferView", out var viewElement))
        {
            var viewIndex = GetInt32(viewElement, -1);
            if (viewIndex < 0 || viewIndex >= bufferViews.GetArrayLength())
                return false;
            var view = bufferViews[viewIndex];
            if (view.TryGetProperty("byteStride", out _))
            {
                error = "模型索引缓冲视图不能声明 byteStride。";
                return false;
            }
            var viewOffset = view.TryGetProperty("byteOffset", out var viewOffsetElement)
                ? GetInt64(viewOffsetElement, -1)
                : 0;
            var accessorOffset = accessor.TryGetProperty("byteOffset", out var accessorOffsetElement)
                ? GetInt64(accessorOffsetElement, -1)
                : 0;
            if (viewOffset < 0 || accessorOffset < 0)
                return false;
            if (!TryValidateIndexValues(
                stream,
                checked(binaryDataOffset + viewOffset + accessorOffset),
                count,
                componentBytes,
                vertexCount,
                out error))
                return false;
        }

        if (accessor.TryGetProperty("sparse", out var sparse))
        {
            if (!sparse.TryGetProperty("count", out var sparseCountElement) ||
                !sparseCountElement.TryGetInt32(out var sparseCount) ||
                !sparse.TryGetProperty("values", out var values) ||
                !values.TryGetProperty("bufferView", out var valuesViewElement))
                return false;
            var valuesViewIndex = GetInt32(valuesViewElement, -1);
            if (valuesViewIndex < 0 || valuesViewIndex >= bufferViews.GetArrayLength())
                return false;
            var valuesView = bufferViews[valuesViewIndex];
            var valuesViewOffset = valuesView.TryGetProperty("byteOffset", out var valuesViewOffsetElement)
                ? GetInt64(valuesViewOffsetElement, -1)
                : 0;
            var valuesByteOffset = values.TryGetProperty("byteOffset", out var valuesByteOffsetElement)
                ? GetInt64(valuesByteOffsetElement, -1)
                : 0;
            if (valuesViewOffset < 0 || valuesByteOffset < 0)
                return false;
            if (!TryValidateIndexValues(
                stream,
                checked(binaryDataOffset + valuesViewOffset + valuesByteOffset),
                sparseCount,
                componentBytes,
                vertexCount,
                out error))
                return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryValidateIndexValues(
        FileStream stream,
        long offset,
        int count,
        int componentBytes,
        int vertexCount,
        out string error)
    {
        error = "模型索引值超出 POSITION 顶点范围。";
        const int bufferSize = 64 * 1024;
        var buffer = new byte[bufferSize];
        var remaining = count;
        var currentOffset = offset;
        while (remaining > 0)
        {
            var valuesPerChunk = Math.Min(remaining, buffer.Length / componentBytes);
            var bytesToRead = checked(valuesPerChunk * componentBytes);
            stream.Position = currentOffset;
            stream.ReadExactly(buffer.AsSpan(0, bytesToRead));
            for (var index = 0; index < valuesPerChunk; index++)
            {
                var valueBytes = buffer.AsSpan(index * componentBytes, componentBytes);
                var value = componentBytes switch
                {
                    1 => valueBytes[0],
                    2 => BinaryPrimitives.ReadUInt16LittleEndian(valueBytes),
                    4 => BinaryPrimitives.ReadUInt32LittleEndian(valueBytes),
                    _ => uint.MaxValue
                };
                if (value >= vertexCount)
                    return false;
            }
            remaining -= valuesPerChunk;
            currentOffset = checked(currentOffset + bytesToRead);
        }
        error = string.Empty;
        return true;
    }

    private static bool TryValidateSparseAccessor(
        FileStream stream,
        long binaryDataOffset,
        JsonElement bufferViews,
        JsonElement sparse,
        int accessorCount,
        int componentBytes,
        int elementBytes,
        out string error)
    {
        error = "模型 Sparse Accessor 结构无效。";
        if (sparse.ValueKind != JsonValueKind.Object ||
            !sparse.TryGetProperty("count", out var sparseCountElement) ||
            !sparseCountElement.TryGetInt32(out var sparseCount) ||
            sparseCount < 1 || sparseCount > accessorCount ||
            !sparse.TryGetProperty("indices", out var indices) ||
            indices.ValueKind != JsonValueKind.Object ||
            !sparse.TryGetProperty("values", out var values) ||
            values.ValueKind != JsonValueKind.Object)
            return false;

        if (!indices.TryGetProperty("bufferView", out var indicesViewElement) ||
            !indices.TryGetProperty("componentType", out var indicesComponentElement))
            return false;
        var indicesViewIndex = GetInt32(indicesViewElement, -1);
        var indicesComponentType = GetInt32(indicesComponentElement, -1);
        if (indicesViewIndex < 0 || indicesViewIndex >= bufferViews.GetArrayLength() ||
            indicesComponentType is not (5121 or 5123 or 5125))
        {
            error = "模型 Sparse Accessor 索引缓冲视图或无符号索引类型无效。";
            return false;
        }

        var indicesView = bufferViews[indicesViewIndex];
        if (indicesView.TryGetProperty("byteStride", out _))
        {
            error = "Sparse Accessor 索引缓冲视图不能声明 byteStride。";
            return false;
        }

        var indicesComponentBytes = GetComponentByteSize(indicesComponentType);
        var indicesViewOffset = indicesView.TryGetProperty("byteOffset", out var indicesViewOffsetElement)
            ? GetInt64(indicesViewOffsetElement, -1)
            : 0;
        var indicesByteOffset = indices.TryGetProperty("byteOffset", out var indicesByteOffsetElement)
            ? GetInt64(indicesByteOffsetElement, -1)
            : 0;
        var indicesViewLength = GetInt64(indicesView.GetProperty("byteLength"), -1);
        var indicesRequiredLength = checked(indicesByteOffset + (long)sparseCount * indicesComponentBytes);
        if (indicesViewOffset < 0 || indicesByteOffset < 0 ||
            (indicesViewOffset + indicesByteOffset) % indicesComponentBytes != 0 ||
            indicesRequiredLength > indicesViewLength)
        {
            error = "Sparse Accessor 索引数据超出缓冲视图范围或未对齐。";
            return false;
        }

        var valuesViewIndex = values.TryGetProperty("bufferView", out var valuesViewElement)
            ? GetInt32(valuesViewElement, -1)
            : -1;
        if (valuesViewIndex < 0 || valuesViewIndex >= bufferViews.GetArrayLength())
        {
            error = "Sparse Accessor 数值缓冲视图引用无效。";
            return false;
        }

        var valuesView = bufferViews[valuesViewIndex];
        if (valuesView.TryGetProperty("byteStride", out _))
        {
            error = "Sparse Accessor 数值缓冲视图不能声明 byteStride。";
            return false;
        }

        var valuesViewOffset = valuesView.TryGetProperty("byteOffset", out var valuesViewOffsetElement)
            ? GetInt64(valuesViewOffsetElement, -1)
            : 0;
        var valuesByteOffset = values.TryGetProperty("byteOffset", out var valuesByteOffsetElement)
            ? GetInt64(valuesByteOffsetElement, -1)
            : 0;
        var valuesViewLength = GetInt64(valuesView.GetProperty("byteLength"), -1);
        var valuesRequiredLength = checked(valuesByteOffset + (long)sparseCount * elementBytes);
        if (valuesViewOffset < 0 || valuesByteOffset < 0 ||
            (valuesViewOffset + valuesByteOffset) % componentBytes != 0 ||
            valuesRequiredLength > valuesViewLength)
        {
            error = "Sparse Accessor 数值数据超出缓冲视图范围或未对齐。";
            return false;
        }

        var sparseIndexData = new byte[checked(sparseCount * indicesComponentBytes)];
        stream.Position = checked(binaryDataOffset + indicesViewOffset + indicesByteOffset);
        stream.ReadExactly(sparseIndexData);
        long previousIndex = -1;
        for (var index = 0; index < sparseCount; index++)
        {
            var indexBytes = sparseIndexData.AsSpan(index * indicesComponentBytes, indicesComponentBytes);
            var sparseIndex = indicesComponentBytes switch
            {
                1 => indexBytes[0],
                2 => BinaryPrimitives.ReadUInt16LittleEndian(indexBytes),
                4 => BinaryPrimitives.ReadUInt32LittleEndian(indexBytes),
                _ => uint.MaxValue
            };
            if (sparseIndex >= accessorCount || sparseIndex <= previousIndex)
            {
                error = "Sparse Accessor 索引必须在访问器范围内严格递增且不能重复。";
                return false;
            }
            previousIndex = sparseIndex;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryValidateNodeHierarchy(JsonElement root, JsonElement nodes, out string error)
    {
        error = "模型节点层级结构无效。";
        var nodeCount = nodes.GetArrayLength();
        var parentCounts = new int[nodeCount];
        var childrenByNode = new List<int>[nodeCount];

        for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            childrenByNode[nodeIndex] = [];
            var node = nodes[nodeIndex];
            if (!node.TryGetProperty("children", out var children)) continue;
            if (children.ValueKind != JsonValueKind.Array)
            {
                error = "模型节点子级列表无效。";
                return false;
            }

            var uniqueChildren = new HashSet<int>();
            foreach (var child in children.EnumerateArray())
            {
                var childIndex = GetInt32(child, -1);
                if (childIndex < 0 || childIndex >= nodeCount)
                {
                    error = "模型节点子级索引越界。";
                    return false;
                }
                if (childIndex == nodeIndex || !uniqueChildren.Add(childIndex))
                {
                    error = "模型节点不能将自身或重复子节点列入 children。";
                    return false;
                }
                parentCounts[childIndex]++;
                if (parentCounts[childIndex] > 1)
                {
                    error = "glTF 节点不能同时属于多个父节点。";
                    return false;
                }
                childrenByNode[nodeIndex].Add(childIndex);
            }
        }

        var remainingParents = (int[])parentCounts.Clone();
        var ready = new Queue<int>();
        for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            if (remainingParents[nodeIndex] == 0) ready.Enqueue(nodeIndex);
        }

        var visited = 0;
        while (ready.Count > 0)
        {
            var parent = ready.Dequeue();
            visited++;
            foreach (var child in childrenByNode[parent])
            {
                remainingParents[child]--;
                if (remainingParents[child] == 0) ready.Enqueue(child);
            }
        }
        if (visited != nodeCount)
        {
            error = "模型节点层级存在循环引用。";
            return false;
        }

        var scenes = GetOptionalArray(root, "scenes");
        foreach (var scene in scenes)
        {
            if (scene.ValueKind != JsonValueKind.Object)
            {
                error = "模型场景结构无效。";
                return false;
            }
            if (!scene.TryGetProperty("nodes", out var sceneNodes)) continue;
            if (sceneNodes.ValueKind != JsonValueKind.Array)
            {
                error = "模型场景根节点列表无效。";
                return false;
            }

            var uniqueRoots = new HashSet<int>();
            foreach (var sceneNode in sceneNodes.EnumerateArray())
            {
                var sceneNodeIndex = GetInt32(sceneNode, -1);
                if (sceneNodeIndex < 0 || sceneNodeIndex >= nodeCount ||
                    !uniqueRoots.Add(sceneNodeIndex) || parentCounts[sceneNodeIndex] != 0)
                {
                    error = "模型场景必须引用唯一且没有父节点的有效根节点。";
                    return false;
                }
            }
        }

        if (root.TryGetProperty("scene", out var defaultSceneElement))
        {
            var defaultSceneIndex = GetInt32(defaultSceneElement, -1);
            if (defaultSceneIndex < 0 || defaultSceneIndex >= scenes.Length)
            {
                error = "模型默认场景索引无效。";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    private static bool TryValidateTextureInfo(JsonElement textureInfo, int textureCount)
    {
        if (textureInfo.ValueKind != JsonValueKind.Object ||
            !textureInfo.TryGetProperty("index", out var indexElement))
            return false;
        var index = GetInt32(indexElement, -1);
        if (index < 0 || index >= textureCount) return false;
        if (textureInfo.TryGetProperty("texCoord", out var texCoord) &&
            GetInt32(texCoord, -1) < 0)
            return false;
        return true;
    }

    private static bool HasBoundedArray(JsonElement root, string name, int minimum, int maximum)
    {
        if (!root.TryGetProperty(name, out var value)) return minimum == 0;
        return value.ValueKind == JsonValueKind.Array &&
            value.GetArrayLength() >= minimum && value.GetArrayLength() <= maximum;
    }

    private static JsonElement[] GetOptionalArray(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().ToArray()
            : Array.Empty<JsonElement>();

    private static int GetComponentByteSize(int componentType) =>
        componentType is 5120 or 5121 ? 1 :
        componentType is 5122 or 5123 ? 2 :
        componentType is 5125 or 5126 ? 4 :
        throw new InvalidDataException("Unsupported glTF component type.");

    private static int GetAccessorElementSize(string type, int componentBytes)
    {
        var components = type switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            "MAT2" => 4,
            "MAT3" => 9,
            "MAT4" => 16,
            _ => 0
        };
        if (components == 0) return int.MaxValue;
        if (type is "MAT2" or "MAT3" or "MAT4")
        {
            var dimension = type[3] - '0';
            var columnBytes = dimension * componentBytes;
            if (componentBytes < 4) columnBytes = (columnBytes + 3) & ~3;
            return checked(columnBytes * dimension);
        }
        return checked(components * componentBytes);
    }

    private static int GetInt32(JsonElement value, int fallback) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var result) ? result : fallback;

    private static long GetInt64(JsonElement value, long fallback) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var result) ? result : fallback;

    private static long EstimateRgba8TextureMemoryBytes(int width, int height, bool includeMipmaps)
    {
        long estimatedBytes = 0;
        var mipWidth = width;
        var mipHeight = height;

        while (true)
        {
            estimatedBytes = checked(estimatedBytes + checked((long)mipWidth * mipHeight * 4));
            if (!includeMipmaps || (mipWidth == 1 && mipHeight == 1))
                return estimatedBytes;

            mipWidth = Math.Max(1, mipWidth / 2);
            mipHeight = Math.Max(1, mipHeight / 2);
        }
    }

    private static bool TryReadImageDimensions(
        FileStream stream,
        long offset,
        long length,
        string? mimeType,
        out int width,
        out int height)
    {
        width = 0;
        height = 0;
        stream.Position = offset;

        if (mimeType == "image/png")
        {
            if (length < 24) return false;
            Span<byte> header = stackalloc byte[24];
            stream.ReadExactly(header);
            ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            if (!header[..8].SequenceEqual(signature) ||
                BinaryPrimitives.ReadUInt32BigEndian(header[8..12]) != 13 ||
                !header[12..16].SequenceEqual("IHDR"u8))
                return false;
            width = checked((int)BinaryPrimitives.ReadUInt32BigEndian(header[16..20]));
            height = checked((int)BinaryPrimitives.ReadUInt32BigEndian(header[20..24]));
            return width > 0 && height > 0;
        }

        if (mimeType != "image/jpeg" || length < 4) return false;
        var end = offset + Math.Min(length, 128 * 1024);
        if (stream.ReadByte() != 0xFF || stream.ReadByte() != 0xD8) return false;

        while (stream.Position < end)
        {
            int prefix;
            do
            {
                prefix = stream.ReadByte();
                if (prefix < 0) return false;
            } while (prefix != 0xFF);

            int marker;
            do
            {
                marker = stream.ReadByte();
                if (marker < 0) return false;
            } while (marker == 0xFF);

            if (marker is 0xD9 or 0xDA) return false;
            if (marker is 0x01 or >= 0xD0 and <= 0xD8) continue;
            var lengthHigh = stream.ReadByte();
            var lengthLow = stream.ReadByte();
            if (lengthHigh < 0 || lengthLow < 0) return false;
            var segmentLength = (lengthHigh << 8) | lengthLow;
            if (segmentLength < 2 || stream.Position + segmentLength - 2 > end) return false;

            if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or
                0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
            {
                if (segmentLength < 7) return false;
                if (stream.ReadByte() < 0) return false;
                var heightHigh = stream.ReadByte();
                var heightLow = stream.ReadByte();
                var widthHigh = stream.ReadByte();
                var widthLow = stream.ReadByte();
                if (heightLow < 0 || heightHigh < 0 || widthHigh < 0 || widthLow < 0) return false;
                height = (heightHigh << 8) | heightLow;
                width = (widthHigh << 8) | widthLow;
                return width > 0 && height > 0;
            }

            stream.Seek(segmentLength - 2, SeekOrigin.Current);
        }

        return false;
    }

    private static GlbInspectionResult Invalid(string message, long size = 0) =>
        new(false, message, size);
}
