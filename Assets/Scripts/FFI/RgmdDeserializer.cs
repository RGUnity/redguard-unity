using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

public static class RgmdDeserializer
{
    private const int RgmdMagic = 0x444D4752; // "RGMD"
    private static readonly int RobHeaderSize = Marshal.SizeOf<RgpreBindings.RobHeader>();
    private static readonly int RobSegmentHeaderSize = Marshal.SizeOf<RgpreBindings.RobSegmentHeader>();
    private static readonly int RgmdHeaderSize = Marshal.SizeOf<RgpreBindings.RgmdHeader>();
    private static readonly int RgmdSubmeshHeaderSize = Marshal.SizeOf<RgpreBindings.RgmdSubmeshHeader>();
    private static readonly int RgmdVertexSize = Marshal.SizeOf<RgpreBindings.RgmdVertex>();
    private static readonly int RgmdDeltaVertexSize = Marshal.SizeOf<RgpreBindings.RgmdDeltaVertex>();

    public struct SubmeshMaterialInfo
    {
        public bool isSolidColor;
        public Color32 solidColor;  // resolved RGB from native (solid colors only)
        public ushort textureId;
        public byte imageId;
    }

    public static List<(string name, Mesh mesh)> DeserializeRob(IntPtr bufferHandle, out int segmentCount, out int segmentsWithModel)
    {
        var data = DeserializeRobWithMaterials(bufferHandle, out segmentCount, out segmentsWithModel);
        var result = new List<(string name, Mesh mesh)>(data.Count);
        for (int i = 0; i < data.Count; i++)
        {
            result.Add((data[i].name, data[i].mesh));
        }

        return result;
    }

    public static List<(string name, Mesh mesh, SubmeshMaterialInfo[] materials)> DeserializeRobWithMaterials(IntPtr bufferHandle, out int segmentCount, out int segmentsWithModel)
    {
        var result = new List<(string name, Mesh mesh, SubmeshMaterialInfo[] materials)>();
        segmentCount = 0;
        segmentsWithModel = 0;

        RgpreBindings.NativeBuffer buffer = RgpreBindings.ReadBuffer(bufferHandle);
        try
        {
            if (buffer.data == IntPtr.Zero || buffer.len < RobHeaderSize)
            {
                return result;
            }

            IntPtr ptr = buffer.data;
            IntPtr end = buffer.data + buffer.len;
            var robHeader = Marshal.PtrToStructure<RgpreBindings.RobHeader>(ptr);
            segmentCount = robHeader.segmentCount;
            ptr += RobHeaderSize;

            for (int i = 0; i < segmentCount; i++)
            {
                EnsureReadable(ptr, RobSegmentHeaderSize, end, "ROB segment header");
                var segment = Marshal.PtrToStructure<RgpreBindings.RobSegmentHeader>(ptr);
                ptr += RobSegmentHeaderSize;

                string name = DecodeRobSegmentName(segment.segmentName);
                int modelSize = segment.modelDataSize;

                if (segment.hasModel == 0 || modelSize <= 0)
                {
                    continue;
                }

                segmentsWithModel++;
                EnsureReadable(ptr, modelSize, end, $"ROB segment '{name}' RGMD payload");

                var (mesh, materials, _) = ParseRgmdMesh(ptr, ptr + modelSize, name);
                ptr += modelSize;
                if (mesh != null)
                {
                    result.Add((name, mesh, materials));
                }
            }
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }

        return result;
    }

    public static (Mesh mesh, SubmeshMaterialInfo[] materials, int frameCount) DeserializeModel(IntPtr bufferHandle, string name)
    {
        RgpreBindings.NativeBuffer buffer = RgpreBindings.ReadBuffer(bufferHandle);
        try
        {
            if (buffer.data == IntPtr.Zero || buffer.len < RgmdHeaderSize)
            {
                return (null, Array.Empty<SubmeshMaterialInfo>(), 0);
            }

            return ParseRgmdMesh(buffer.data, buffer.data + buffer.len, name);
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }
    }

    private static (Mesh mesh, SubmeshMaterialInfo[] materials, int frameCount) ParseRgmdMesh(IntPtr ptr, IntPtr end, string segmentName)
    {
        EnsureReadable(ptr, RgmdHeaderSize, end, $"RGMD header for '{segmentName}'");
        var rgmdHeader = Marshal.PtrToStructure<RgpreBindings.RgmdHeader>(ptr);
        if (rgmdHeader.magic != RgmdMagic)
        {
            string magicText = Encoding.ASCII.GetString(BitConverter.GetBytes(rgmdHeader.magic));
            throw new InvalidOperationException($"Segment '{segmentName}' has invalid RGMD magic '{magicText}'.");
        }

        int submeshCount = rgmdHeader.submeshCount;
        int frameCount = rgmdHeader.frameCount;
        int totalVertexCount = rgmdHeader.totalVertexCount;
        int totalIndexCount = rgmdHeader.totalIndexCount;

        if (submeshCount <= 0 || totalVertexCount <= 0 || totalIndexCount <= 0)
        {
            return (null, Array.Empty<SubmeshMaterialInfo>(), frameCount);
        }

        var vertices = new List<Vector3>(Math.Max(totalVertexCount, 0));
        var normals = new List<Vector3>(Math.Max(totalVertexCount, 0));
        var uvs = new List<Vector2>(Math.Max(totalVertexCount, 0));
        var allIndices = new List<int>(Math.Max(totalIndexCount, 0));
        var subMeshes = new List<SubMeshDescriptor>(Math.Max(submeshCount, 0));
        var submeshMaterials = new SubmeshMaterialInfo[submeshCount];

        ptr += RgmdHeaderSize;
        for (int submeshIndex = 0; submeshIndex < submeshCount; submeshIndex++)
        {
            EnsureReadable(ptr, RgmdSubmeshHeaderSize, end, $"submesh header {submeshIndex} in '{segmentName}'");
            var submeshHeader = Marshal.PtrToStructure<RgpreBindings.RgmdSubmeshHeader>(ptr);
            ptr += RgmdSubmeshHeaderSize;

            submeshMaterials[submeshIndex] = new SubmeshMaterialInfo
            {
                isSolidColor = submeshHeader.textured == 0,
                solidColor = new Color32(submeshHeader.colorR, submeshHeader.colorG, submeshHeader.colorB, 255),
                textureId = submeshHeader.textureId,
                imageId = submeshHeader.imageId
            };

            int vertexCount = submeshHeader.vertexCount;
            int indexCount = submeshHeader.indexCount;
            if (vertexCount < 0 || indexCount < 0)
            {
                throw new InvalidOperationException($"Segment '{segmentName}' has negative counts in submesh {submeshIndex}.");
            }

            int submeshVertexStart = vertices.Count;
            for (int v = 0; v < vertexCount; v++)
            {
                EnsureReadable(ptr, RgmdVertexSize, end, $"vertex {v} in submesh {submeshIndex} of '{segmentName}'");
                var vertex = Marshal.PtrToStructure<RgpreBindings.RgmdVertex>(ptr);
                ptr += RgmdVertexSize;

                vertices.Add(RedguardSceneTransform.ReflectVertex(new Vector3(vertex.px, vertex.py, vertex.pz)));
                normals.Add(RedguardSceneTransform.ReflectNormal(new Vector3(vertex.nx, vertex.ny, vertex.nz)));
                uvs.Add(new Vector2(vertex.u, vertex.v));
            }

            int submeshIndexStart = allIndices.Count;
            if (indexCount > 0)
            {
                EnsureReadable(ptr, indexCount * sizeof(uint), end, $"indices in submesh {submeshIndex} of '{segmentName}'");
                var indexWords = new int[indexCount];
                Marshal.Copy(ptr, indexWords, 0, indexCount);
                ptr += indexCount * sizeof(uint);

                // Indices come in as triangles (triplets). We reverse winding within each
                // triangle to compensate for the X-axis negation above (flipping one axis
                // changes the handedness of the winding order).
                for (int idx = 0; idx < indexCount; idx += 3)
                {
                    for (int t = 0; t < 3; t++)
                    {
                        // Swap index 1 and 2 within each triangle (0,1,2 → 0,2,1)
                        int src = idx + (t == 1 ? 2 : t == 2 ? 1 : 0);
                        uint raw = unchecked((uint)indexWords[src]);
                        if (raw > int.MaxValue)
                        {
                            throw new InvalidOperationException($"Segment '{segmentName}' has index value too large in submesh {submeshIndex}.");
                        }

                        allIndices.Add(submeshVertexStart + (int)raw);
                    }
                }
            }

            subMeshes.Add(new SubMeshDescriptor(submeshIndexStart, indexCount, MeshTopology.Triangles));
        }

        var mesh = new Mesh
        {
            name = segmentName
        };

        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);

        mesh.SetIndexBufferParams(allIndices.Count, mesh.indexFormat);
        if (mesh.indexFormat == IndexFormat.UInt16)
        {
            var indices16 = new ushort[allIndices.Count];
            for (int i = 0; i < allIndices.Count; i++)
            {
                indices16[i] = (ushort)allIndices[i];
            }

            mesh.SetIndexBufferData(indices16, 0, 0, indices16.Length);
        }
        else
        {
            mesh.SetIndexBufferData(allIndices, 0, 0, allIndices.Count);
        }

        mesh.subMeshCount = subMeshes.Count;
        for (int i = 0; i < subMeshes.Count; i++)
        {
            mesh.SetSubMesh(i, subMeshes[i], MeshUpdateFlags.DontRecalculateBounds);
        }

        mesh.RecalculateBounds();

        // Build blendshapes from per-frame delta blocks, matching rgunity-main LoadMesh_3DStore logic
        if (frameCount > 0)
        {
            int totalVerts = mesh.vertexCount;

            // Read all frame deltas first
            var allDeltaPos = new Vector3[frameCount][];
            var allDeltaNorm = new Vector3[frameCount][];

            for (int frame = 0; frame < frameCount; frame++)
            {
                allDeltaPos[frame] = new Vector3[totalVerts];
                allDeltaNorm[frame] = new Vector3[totalVerts];

                if (ptr.ToInt64() >= end.ToInt64()) break;

                int vertOffset = 0;
                for (int si = 0; si < submeshCount; si++)
                {
                    if (ptr.ToInt64() + 4 > end.ToInt64()) break;
                    int deltaCount = Marshal.ReadInt32(ptr);
                    ptr += 4;

                    if (ptr.ToInt64() + (long)deltaCount * RgmdDeltaVertexSize > end.ToInt64()) break;
                    for (int v = 0; v < deltaCount && vertOffset + v < totalVerts; v++)
                    {
                        var d = Marshal.PtrToStructure<RgpreBindings.RgmdDeltaVertex>(
                            ptr + v * RgmdDeltaVertexSize);
                        allDeltaPos[frame][vertOffset + v] = new Vector3(-d.dx, d.dy, d.dz);
                        allDeltaNorm[frame][vertOffset + v] = new Vector3(-d.dnx, d.dny, d.dnz);
                    }
                    ptr += deltaCount * RgmdDeltaVertexSize;
                    vertOffset += deltaCount;
                }
            }

            // Rebase to frame 1 (first real animation pose) so default appearance is not T-pose
            // matches rgunity-main RGMeshStore.cs:210
            Vector3[] rebaseDeltaV = null;
            Vector3[] rebaseDeltaN = null;
            if (frameCount > 1)
            {
                rebaseDeltaV = allDeltaPos[1];
                rebaseDeltaN = allDeltaNorm[1];
                var baseVerts = mesh.vertices;
                var baseNorms = mesh.normals;
                for (int v = 0; v < totalVerts; v++)
                {
                    baseVerts[v] += rebaseDeltaV[v];
                    baseNorms[v] += rebaseDeltaN[v];
                }
                mesh.vertices = baseVerts;
                mesh.normals = baseNorms;
                mesh.RecalculateBounds();
            }

            // Add all frames as blendshapes, subtracting the rebase delta into a
            // pair of reusable buffers. AddBlendShapeFrame copies the input arrays
            // internally, so reusing the same buffer across frames is safe and
            // avoids allocating 2*frameCount Vector3[totalVerts] arrays.
            Vector3[] frameDeltaV = rebaseDeltaV != null ? new Vector3[totalVerts] : null;
            Vector3[] frameDeltaN = rebaseDeltaN != null ? new Vector3[totalVerts] : null;

            for (int frame = 0; frame < frameCount; frame++)
            {
                Vector3[] deltaV;
                Vector3[] deltaN;
                if (rebaseDeltaV != null)
                {
                    var srcV = allDeltaPos[frame];
                    var srcN = allDeltaNorm[frame];
                    for (int v = 0; v < totalVerts; v++)
                    {
                        frameDeltaV[v] = srcV[v] - rebaseDeltaV[v];
                        frameDeltaN[v] = srcN[v] - rebaseDeltaN[v];
                    }
                    deltaV = frameDeltaV;
                    deltaN = frameDeltaN;
                }
                else
                {
                    deltaV = allDeltaPos[frame];
                    deltaN = allDeltaNorm[frame];
                }
                mesh.AddBlendShapeFrame($"FRAME_{frame}", 100.0f, deltaV, deltaN, null);
            }
        }

        return (mesh, submeshMaterials, frameCount);
    }

    public static (Mesh mesh, SubmeshMaterialInfo[] materials) CreateTextureVariant(
        Mesh source, SubmeshMaterialInfo[] sourceMaterials, ushort textureOverride)
    {
        if (textureOverride == 0)
            return (source, sourceMaterials);

        // Clone the decoded source, including its blendshapes. This also supports
        // animation sources embedded in ROB archives without a standalone file.
        Mesh mesh = UnityEngine.Object.Instantiate(source);
        mesh.name = source.name + ":tex" + textureOverride;
        var materials = (SubmeshMaterialInfo[])sourceMaterials.Clone();
        var uvs = mesh.uv;
        var updated = new bool[uvs.Length];

        for (int i = 0; i < materials.Length; i++)
        {
            var info = materials[i];
            // Match rgpre's apply_texture_override: banks 0/1 and solid colors
            // retain their source appearance; all other banks keep the image index.
            if (info.isSolidColor || info.textureId < 2 || info.textureId == textureOverride)
                continue;

            Vector2 sourceSize = TextureSize(info.textureId, info.imageId);
            Vector2 targetSize = TextureSize(textureOverride, info.imageId);
            materials[i].textureId = textureOverride;
            if (sourceSize == targetSize)
                continue;

            Vector2 scale = new Vector2(sourceSize.x / targetSize.x, sourceSize.y / targetSize.y);
            // RGMD submeshes have disjoint vertex ranges. Triangle indices can
            // repeat a vertex, which must be rescaled only once.
            foreach (int vertex in mesh.GetIndices(i))
            {
                if (updated[vertex])
                    continue;

                // Native UVs are normalized and V-flipped: undo that normalization
                // before using the replacement image's dimensions.
                Vector2 uv = uvs[vertex];
                uvs[vertex] = new Vector2(uv.x * scale.x, 1f - (1f - uv.y) * scale.y);
                updated[vertex] = true;
            }
        }

        mesh.uv = uvs;
        return (mesh, materials);
    }

    private static Vector2 TextureSize(ushort textureId, byte imageId)
    {
        // Reuse the same decoded frames that CreateMaterials will bind. Native
        // mesh serialization uses 1x1 when a texture's dimensions are unavailable.
        var frames = FFITextureLoader.DecodeTextureAllFrames(textureId, imageId);
        return frames != null && frames.Count > 0
            ? new Vector2(frames[0].width, frames[0].height)
            : Vector2.one;
    }

    private static string DecodeRobSegmentName(long rawName)
    {
        byte[] nameBytes = BitConverter.GetBytes(rawName);
        return Encoding.ASCII.GetString(nameBytes).TrimEnd('\0').Trim();
    }

    private static void EnsureReadable(IntPtr ptr, int bytesNeeded, IntPtr end, string label)
        => RgpreBindings.EnsureReadable(ptr, bytesNeeded, end, label);
}
