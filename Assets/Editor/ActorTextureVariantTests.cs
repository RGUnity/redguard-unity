using System;
using System.Collections.Generic;
using NUnit.Framework;
using RGFileImport;
using UnityEngine;
using MaterialInfo = RgmdDeserializer.SubmeshMaterialInfo;
using Object = UnityEngine.Object;

public class ActorTextureVariantTests
{
    private readonly List<Object> owned = new List<Object>();
    private ModelCache cache;

    [SetUp]
    public void SetUp() => cache = new ModelCache();

    [Test]
    public void FlatFlagBitOneSelectsFirstMatchingImageRecord()
    {
        var flat = new byte[1024 + 9];
        flat[357 * 2] = 3;
        flat[357 * 2 + 1] = 0;
        // archive 357: image 0 keyed, image 2 unkeyed, then a later duplicate of image 2 that is ignored
        new byte[] { 0, 2, 0, 2, 1, 0, 2, 3, 0 }.CopyTo(flat, 1024);

        var keyed = RgmReader.ReadFirstTexelKeyedImages(flat);

        CollectionAssert.AreEquivalent(new[] { ((ushort)357, (byte)0) }, keyed);
    }

    [Test]
    public void FirstStoredTexelKeysMatchingColorsOnly()
    {
        // 2x2 bottom-up rows: the first stored texel starts the last row.
        byte[] rgba =
        {
            12, 56, 0, 255,   80, 80, 80, 255,
            12, 56, 0, 255,   90, 90, 90, 255,
        };

        var key = FFITextureLoader.FirstTexelKey(rgba, 2, 2);
        FFITextureLoader.ApplyKey(rgba, key);

        CollectionAssert.AreEqual(new byte[] { 12, 56, 0 }, key);
        CollectionAssert.AreEqual(new byte[] { 0, 255, 0, 255 }, new[] { rgba[3], rgba[7], rgba[11], rgba[15] });
    }

    [TearDown]
    public void TearDown()
    {
        cache.Clear();
        foreach (Object item in owned)
            Object.DestroyImmediate(item);
        owned.Clear();
    }

    [TestCase(2)]
    [TestCase(445)]
    [TestCase(454)]
    public void SkinPreservesSolidColorsReservedBanksAndImageIndices(int skin)
    {
        var source = MakeMesh(6);
        var materials = new[]
        {
            new MaterialInfo { isSolidColor = true, solidColor = new Color32(17, 33, 99, 255) },
            new MaterialInfo { isSolidColor = true, textureId = 453 },
            new MaterialInfo { textureId = 0, imageId = 7 },
            new MaterialInfo { textureId = 1, imageId = 9 },
            new MaterialInfo { textureId = 2, imageId = 11 },
            new MaterialInfo { textureId = 453, imageId = 13 }
        };
        AddTexture(2, 11, 64, 32);
        AddTexture(453, 13, 64, 32);
        AddTexture((ushort)skin, 11, 64, 32);
        AddTexture((ushort)skin, 13, 64, 32);

        var variant = cache.CreateTextureVariant(source, materials, (ushort)skin);
        owned.Add(variant.mesh);

        for (int i = 0; i < 4; i++)
            Assert.AreEqual(materials[i], variant.materials[i]);
        for (int i = 4; i < 6; i++)
        {
            Assert.AreEqual(skin, variant.materials[i].textureId);
            Assert.AreEqual(materials[i].imageId, variant.materials[i].imageId);
        }
        Assert.AreEqual(2, materials[4].textureId);
        Assert.AreEqual(453, materials[5].textureId);
        CollectionAssert.AreEqual(source.uv, variant.mesh.uv);
        AssertGeometryUnchanged(source, variant.mesh);
    }

    [Test]
    public void DifferentImageDimensionsPreservePixelCoordinatesAndDoNotRescaleRepeatedIndicesTwice()
    {
        var source = MakeMesh(1);
        var materials = new[] { new MaterialInfo { textureId = 453, imageId = 13 } };
        AddTexture(453, 13, 64, 32);
        AddTexture(454, 13, 32, 64);
        var originalUvs = source.uv;

        var variant = cache.CreateTextureVariant(source, materials, 454);
        owned.Add(variant.mesh);

        // Native UVs are (pixelX / width, 1 - pixelY / height), including wrapping.
        Assert.AreEqual(new Vector2(0.5f, 0.875f), variant.mesh.uv[0]);
        Assert.AreEqual(new Vector2(-1f, 1.125f), variant.mesh.uv[1]);
        Assert.AreEqual(new Vector2(3f, 0.25f), variant.mesh.uv[2]);
        CollectionAssert.AreEqual(originalUvs, source.uv);
        AssertGeometryUnchanged(source, variant.mesh);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void PalmTextureClipsOnlyOnModelsRegardlessOfCacheOrder(bool terrainFirst)
    {
        AddTexture(357, 2, 64, 64);
        var surfaces = new[] { new MaterialInfo { textureId = 357, imageId = 2 } };
        var first = cache.CreateMaterials(surfaces, terrain: terrainFirst)[0];
        var second = cache.CreateMaterials(surfaces, terrain: !terrainFirst)[0];
        owned.Add(first);
        owned.Add(second);

        Assert.AreSame(first.mainTexture, second.mainTexture);
        Assert.AreEqual(0.5f, cache.CreateMaterials(surfaces)[0].GetFloat("_Cutoff"));
        Assert.AreEqual(0f, cache.CreateMaterials(surfaces, terrain: true)[0].GetFloat("_Cutoff"));
    }

    [Test]
    public void ZeroSkinKeepsOriginalResources()
    {
        var source = MakeMesh(1);
        var materials = new[] { new MaterialInfo { textureId = 453, imageId = 13 } };
        var result = cache.CreateTextureVariant(source, materials, 0);
        Assert.AreSame(source, result.mesh);
        Assert.AreSame(materials, result.materials);
    }

    [Test]
    public void CachedArchiveModelIsSharedWithinSkinAndIsolatedBetweenSkins()
    {
        var source = MakeMesh(1);
        var materials = new[] { new MaterialInfo { textureId = 453, imageId = 13 } };
        AddTexture(453, 13, 64, 32);
        AddTexture(445, 13, 32, 64);
        AddTexture(454, 13, 128, 16);
        string name = "ACTOR_TEXTURE_TEST_" + Guid.NewGuid().ToString("N");
        cache.AddSegment(name, source, materials);

        // No file exists for this source: ROB-only cached models must work too.
        var first = cache.Find(name, 445);
        owned.Add(first.Mesh);
        var second = cache.Find(name, 454);
        owned.Add(second.Mesh);
        var again = cache.Find(name.ToLowerInvariant(), 445);
        Assert.AreSame(first.Mesh, again.Mesh);
        Assert.AreSame(first.Surfaces, again.Surfaces);
        Assert.AreNotSame(first.Mesh, second.Mesh);
        Assert.AreNotSame(source, first.Mesh);
        Assert.AreEqual(445, first.Surfaces[0].textureId);
        Assert.AreEqual(454, second.Surfaces[0].textureId);
        Assert.AreEqual(2, first.Mesh.blendShapeCount);
        Assert.AreSame(source, cache.Find(name, 0).Mesh);
        Assert.AreSame(source, cache.Find(name, -1).Mesh);
        AssertGeometryUnchanged(source, first.Mesh);
        AssertGeometryUnchanged(source, second.Mesh);
    }

    [TestCase(0, 0, 0, true, false)]   // Direct static placement of a shared animation source
    [TestCase(1, -1, 1, true, false)]  // RAHD static shortcut
    [TestCase(1, -1, 2, true, true)]
    [TestCase(1, 255, 1, true, true)]  // Only the full signed -1 selects the shortcut
    [TestCase(1, 0, 2, false, false)]  // No blend shapes to animate
    public void ActorRendererFollowsModelUse(int count, int prefix, int frames, bool hasShapes, bool animated)
    {
        string name = "RENDER_" + Guid.NewGuid().ToString("N");
        var mesh = MakeMesh(1);
        if (!hasShapes)
            mesh.ClearBlendShapes();
        cache.AddSegment(name, mesh, Array.Empty<MaterialInfo>());

        var go = new GameObject(name);
        owned.Insert(0, go);
        var actor = go.AddComponent<RGScriptedObject>();
        // This isolated actor never registers with the global object store.
        GC.SuppressFinalize(actor);
        actor.RAHDData = new RGRGMFile.RGMRAHDItem
        {
            RAANCount = count, RAGRMaxGroup = prefix, frameCount = frames
        };
        var data = new RGRGMAnimStore.RGMAnim(actor.RAHDData, default, default);
        if (count > 0)
            data.RAANItems.Add(new RGRGMAnimStore.RGMAnim.RGMRAANItem { modelFile = name });

        var previous = RGRGMAnimStore.Anims;
        try
        {
            RGRGMAnimStore.Anims = new Dictionary<string, RGRGMAnimStore.RGMAnim> { [name] = data };
            actor.Models = cache;
            actor.InitializeModel(new RGRGMFile.RGMMPOBItem
            {
                scriptName = name, modelName = count == 0 ? name : string.Empty
            });
        }
        finally
        {
            RGRGMAnimStore.Anims = previous;
        }

        var renderer = go.GetComponent<Renderer>();
        Assert.IsNotNull(renderer);
        owned.AddRange(renderer.sharedMaterials);
        Assert.AreEqual(1, go.GetComponents<Renderer>().Length);
        Assert.AreEqual(animated, renderer is SkinnedMeshRenderer);
        Assert.AreEqual(animated, actor.type == RGScriptedObject.ScriptedObjectType.scriptedobject_animated);
        if (!animated)
        {
            Assert.IsInstanceOf<MeshRenderer>(renderer);
            Assert.AreSame(mesh, go.GetComponent<MeshFilter>().sharedMesh);
        }
        var collider = go.GetComponent<MeshCollider>();
        Assert.AreSame(mesh, collider.sharedMesh);
        actor.HideMe(0, false, Array.Empty<int>());
        Assert.IsFalse(renderer.enabled);
        Assert.IsFalse(collider.enabled);
        actor.ShowMe(0, false, Array.Empty<int>());
        Assert.IsTrue(renderer.enabled);
        Assert.IsTrue(collider.enabled);
    }

    [Test]
    public void DisposingOneLoaderLeavesOtherModelCachesAlone()
    {
        using var first = new ModelLoader();
        using var other = new ModelLoader();
        var mesh = MakeMesh(1);
        var model = other.Models.AddSegment("SHARED", mesh, Array.Empty<MaterialInfo>());
        Assert.IsNull(first.Models.Find("SHARED"));
        first.Dispose();
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.Load3D("SHARED", "TEST"));
        Assert.AreSame(model, other.Models.Find("shared"));
    }

    private void AddTexture(ushort bank, byte image, int width, int height)
    {
        var texture = new Texture2D(width, height);
        owned.Add(texture);
        cache.Textures.Frames[(bank, image)] = new List<Texture2D> { texture };
    }

    private Mesh MakeMesh(int submeshes)
    {
        var mesh = new Mesh { name = "ActorSource" };
        owned.Add(mesh);
        var vertices = new Vector3[submeshes * 3];
        var normals = new Vector3[vertices.Length];
        var uvs = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = new Vector3(i % 3, i / 3, i % 2);
            normals[i] = Vector3.up;
            uvs[i] = new[] { new Vector2(0.25f, 0.75f), new Vector2(-0.5f, 1.25f), new Vector2(1.5f, -0.5f) }[i % 3];
        }
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.subMeshCount = submeshes;
        for (int i = 0; i < submeshes; i++)
        {
            int v = i * 3;
            mesh.SetTriangles(new[] { v, v + 1, v + 2, v, v + 2, v + 1 }, i);
        }
        mesh.AddBlendShapeFrame("FRAME_0", 100, new Vector3[vertices.Length], new Vector3[vertices.Length], null);
        var deltas = new Vector3[vertices.Length];
        deltas[0] = new Vector3(1, 2, 3);
        mesh.AddBlendShapeFrame("FRAME_1", 100, deltas, normals, null);
        return mesh;
    }

    private static void AssertGeometryUnchanged(Mesh source, Mesh variant)
    {
        CollectionAssert.AreEqual(source.vertices, variant.vertices);
        CollectionAssert.AreEqual(source.normals, variant.normals);
        CollectionAssert.AreEqual(source.triangles, variant.triangles);
        Assert.AreEqual(source.bounds, variant.bounds);
        Assert.AreEqual(source.subMeshCount, variant.subMeshCount);
        Assert.AreEqual(source.blendShapeCount, variant.blendShapeCount);
        for (int i = 0; i < source.blendShapeCount; i++)
        {
            var sourcePositions = new Vector3[source.vertexCount];
            var sourceNormals = new Vector3[source.vertexCount];
            var variantPositions = new Vector3[source.vertexCount];
            var variantNormals = new Vector3[source.vertexCount];
            source.GetBlendShapeFrameVertices(i, 0, sourcePositions, sourceNormals, null);
            variant.GetBlendShapeFrameVertices(i, 0, variantPositions, variantNormals, null);
            CollectionAssert.AreEqual(sourcePositions, variantPositions);
            CollectionAssert.AreEqual(sourceNormals, variantNormals);
            Assert.AreEqual(source.GetBlendShapeName(i), variant.GetBlendShapeName(i));
        }
    }
}
