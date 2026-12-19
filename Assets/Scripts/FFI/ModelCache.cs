using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SubmeshMaterialInfo = RgmdDeserializer.SubmeshMaterialInfo;

internal sealed class ModelData
{
    internal readonly Mesh Mesh;
    internal readonly SubmeshMaterialInfo[] Surfaces;
    private readonly ModelCache cache;
    private List<Material> materials;

    internal ModelData(ModelCache cache, Mesh mesh, SubmeshMaterialInfo[] surfaces)
    {
        this.cache = cache;
        Mesh = mesh;
        Surfaces = surfaces;
    }

    internal ModelData(Mesh mesh, Material material)
    {
        Mesh = mesh;
        materials = new List<Material> { material };
    }

    internal List<Material> Materials => materials ??= cache.CreateMaterials(Surfaces);
}

internal sealed class ModelCache
{
    private static readonly int Cutoff = Shader.PropertyToID("_Cutoff");
    private Mesh flatQuadMesh;
    internal readonly FFITextureLoader Textures = new FFITextureLoader();
    private readonly Dictionary<string, ModelData> entries = new Dictionary<string, ModelData>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<(string name, ModelData model)>> archives =
        new Dictionary<string, List<(string, ModelData)>>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(ushort, byte), ModelData> flats = new Dictionary<(ushort, byte), ModelData>();
    private readonly Dictionary<string, Material> materialCache
        = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

    // Cached Shader.PropertyToID values for "FRAME_0", "FRAME_1", ... — avoids per-frame
    // string-to-id hashing inside Material.SetTexture during animated material setup.
    private static readonly List<int> frameTextureIds = new List<int>();

    private static int FrameTextureId(int frame)
    {
        while (frameTextureIds.Count <= frame)
        {
            frameTextureIds.Add(Shader.PropertyToID("FRAME_" + frameTextureIds.Count));
        }
        return frameTextureIds[frame];
    }

    internal IntPtr World { get; set; }

    internal void Clear()
    {
        // The player can outlive an area and share its meshes and textures. Release
        // all cache references together so Unity unloads only unreferenced assets.
        World = IntPtr.Zero;
        entries.Clear();
        archives.Clear();
        flats.Clear();
        flatQuadMesh = null;
        materialCache.Clear();
        Textures.Clear();
    }

    internal List<(string name, ModelData model)> ReadArchive(string name)
    {
        if (archives.TryGetValue(name, out var cached))
            return cached;

        var path = Path.Combine(Game.pathManager.GetArtFolder(), name + ".ROB");
        var buffer = RgpreBindings.ParseRobDataWorld(World, path);
        if (buffer == IntPtr.Zero)
            throw new IOException($"Could not load {path}: {RgpreBindings.GetLastErrorMessage()}");

        var segments = new List<(string, ModelData)>();
        foreach (var segment in RgmdDeserializer.DeserializeRob(buffer))
        {
            var model = AddSegment(segment.name, segment.mesh, segment.materials);
            segments.Add((segment.name, model));
        }
        archives.Add(name, segments);
        return segments;
    }

    internal ModelData AddSegment(string name, Mesh mesh, SubmeshMaterialInfo[] surfaces)
    {
        var model = new ModelData(this, mesh, surfaces);
        entries.TryAdd(name, model);
        return model;
    }

    internal ModelData Find(string name, short skin = 0, string extension = null)
    {
        string key = skin > 0 ? name + "::tex:" + skin : name + extension;
        if (entries.TryGetValue(key, out var cached))
            return cached;

        if (skin > 0)
        {
            var source = Find(name);
            if (source == null) return null;
            var variant = CreateTextureVariant(source.Mesh, source.Surfaces, (ushort)skin);
            return entries[key] = new ModelData(this, variant.mesh, variant.materials);
        }

        if (World == IntPtr.Zero) return null;
        if (extension == null)
        {
            var model = Find(name, extension: ".3DC") ?? Find(name, extension: ".3D");
            if (model != null) entries[key] = model;
            return model;
        }

        string path = FFIPathUtils.ResolveFile(Game.pathManager.GetArtFolder(), name, extension);
        if (path == null) return null;
        var buffer = RgpreBindings.ParseModelDataWorld(World, path);
        if (buffer == IntPtr.Zero) return null;
        var (mesh, surfaces, _) = RgmdDeserializer.DeserializeModel(buffer, name);
        if (mesh == null) return null;
        return entries[key] = new ModelData(this, mesh, surfaces);
    }

    internal ModelData Flat(ushort bank, byte image)
    {
        if (flats.TryGetValue((bank, image), out var cached)) return cached;
        var texture = Textures.DecodeTexture(World, bank, image);
        if (texture == null) return null;
        var material = new Material(FFIShaders.GetDefaultLit()) { mainTexture = texture };
        material.SetFloat(Cutoff, 0.5f);
        return flats[(bank, image)] = new ModelData(EnsureFlatQuadMesh(), material);
    }

    private Mesh EnsureFlatQuadMesh()
    {
        if (flatQuadMesh != null)
        {
            return flatQuadMesh;
        }

        flatQuadMesh = new Mesh { name = "FlatQuad" };
        flatQuadMesh.vertices = new Vector3[]
        {
            new Vector3(-0.5f, 0f, 0f),
            new Vector3( 0.5f, 0f, 0f),
            new Vector3( 0.5f, 1f, 0f),
            new Vector3(-0.5f, 1f, 0f)
        };
        flatQuadMesh.uv = new Vector2[]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(1, 1),
            new Vector2(0, 1)
        };
        flatQuadMesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
        flatQuadMesh.normals = new Vector3[]
        {
            Vector3.back, Vector3.back, Vector3.back, Vector3.back
        };

        return flatQuadMesh;
    }

    internal List<Material> CreateMaterials(SubmeshMaterialInfo[] materialInfos, bool terrain = false)
    {
        int materialCount = materialInfos != null ? materialInfos.Length : 0;
        var materials = new List<Material>(Math.Max(materialCount, 1));

        if (materialCount == 0)
        {
            var fallback = new Material(FFIShaders.GetDefaultLit());
            fallback.color = Color.magenta;
            materials.Add(fallback);
            return materials;
        }

        for (int i = 0; i < materialInfos.Length; i++)
        {
            var info = materialInfos[i];
            string matKey;
            if (info.isSolidColor)
                matKey = "solid_" + info.solidColor.r + "_" + info.solidColor.g + "_" + info.solidColor.b;
            else
                matKey = (terrain ? "terrain_" : "tex_") + info.textureId + "_" + info.imageId;

            if (materialCache.TryGetValue(matKey, out Material cachedMat))
            {
                materials.Add(cachedMat);
                continue;
            }

            var material = new Material(FFIShaders.GetDefaultLit());

            if (info.isSolidColor)
            {
                material.color = info.solidColor;
            }
            else
            {
                List<Texture2D> frames = Textures.DecodeTextureAllFrames(World, info.textureId, info.imageId);
                if (frames != null && frames.Count > 0)
                {
                    material.mainTexture = frames[0];
                    // Terrain draws palette index zero as a solid color.
                    if (!terrain)
                        material.SetFloat(Cutoff, 0.5f);

                    for (int f = 0; f < frames.Count; f++)
                    {
                        material.SetTexture(FrameTextureId(f), frames[f]);
                    }
                }
                else
                {
                    material.color = Color.magenta;
                }
            }

            materialCache[matKey] = material;
            materials.Add(material);
        }

        return materials;
    }

    internal (Mesh mesh, SubmeshMaterialInfo[] materials) CreateTextureVariant(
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

    private Vector2 TextureSize(ushort textureId, byte imageId)
    {
        // Reuse the same decoded frames that CreateMaterials will bind. Native
        // mesh serialization uses 1x1 when a texture's dimensions are unavailable.
        var frames = Textures.DecodeTextureAllFrames(World, textureId, imageId);
        return frames != null && frames.Count > 0
            ? new Vector2(frames[0].width, frames[0].height)
            : Vector2.one;
    }
}
