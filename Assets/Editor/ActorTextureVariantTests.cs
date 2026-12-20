using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using MaterialInfo = RgmdDeserializer.SubmeshMaterialInfo;
using Object = UnityEngine.Object;

public class ActorTextureVariantTests
{
    private readonly List<Object> owned = new List<Object>();
    private readonly Dictionary<string, List<Texture2D>> previousFrames = new Dictionary<string, List<Texture2D>>();
    private readonly List<string> modelKeys = new List<string>();

    private static Dictionary<string, List<Texture2D>> TextureFrames =>
        (Dictionary<string, List<Texture2D>>)typeof(FFITextureLoader)
            .GetField("allFramesCache", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

    private static Dictionary<string, (Mesh mesh, MaterialInfo[] materials, int frameCount)> Models =>
        (Dictionary<string, (Mesh, MaterialInfo[], int)>)typeof(FFIModelLoader)
            .GetField("meshCache", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

    [TearDown]
    public void TearDown()
    {
        foreach (var entry in previousFrames)
        {
            if (entry.Value == null)
                TextureFrames.Remove(entry.Key);
            else
                TextureFrames[entry.Key] = entry.Value;
        }
        previousFrames.Clear();
        foreach (string key in modelKeys)
            Models.Remove(key);
        modelKeys.Clear();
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

        var variant = RgmdDeserializer.CreateTextureVariant(source, materials, (ushort)skin);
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

        var variant = RgmdDeserializer.CreateTextureVariant(source, materials, 454);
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
        var first = CreateMaterial(surfaces, terrainFirst);
        var second = CreateMaterial(surfaces, !terrainFirst);

        Assert.AreSame(first.mainTexture, second.mainTexture);
        Assert.AreEqual(0.5f, CreateMaterial(surfaces, false).GetFloat("_Cutoff"));
        Assert.AreEqual(0f, CreateMaterial(surfaces, true).GetFloat("_Cutoff"));
    }

    [Test]
    public void FlatFlagBitOneSelectsFirstMatchingImageRecord()
    {
        var flat = new byte[1024 + 9];
        flat[357 * 2] = 3;
        // archive 357: image 0 keyed, image 2 unkeyed, then a later duplicate of image 2 that is ignored
        new byte[] { 0, 2, 0, 2, 1, 0, 2, 3, 0 }.CopyTo(flat, 1024);

        var keyed = FFIModelLoader.ReadFirstTexelKeyedImages(flat);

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

    [Test]
    public void ZeroSkinKeepsOriginalResources()
    {
        var source = MakeMesh(1);
        var materials = new[] { new MaterialInfo { textureId = 453, imageId = 13 } };
        var result = RgmdDeserializer.CreateTextureVariant(source, materials, 0);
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
        string key = string.IsNullOrEmpty(FFIModelLoader.CurrentWorldContextKey)
            ? name : FFIModelLoader.CurrentWorldContextKey + "::" + name;
        Models.Add(key, (source, materials, 2));
        modelKeys.AddRange(new[] { key, key + "::tex:445", key + "::tex:454" });

        // No file exists for this source: ROB-only cached models must work too.
        var first = LoadCached(name, 445);
        owned.Add(first.mesh);
        var second = LoadCached(name, 454);
        owned.Add(second.mesh);
        var again = LoadCached(name.ToLowerInvariant(), 445);
        Assert.AreSame(first.mesh, again.mesh);
        Assert.AreSame(first.materials, again.materials);
        Assert.AreNotSame(first.mesh, second.mesh);
        Assert.AreNotSame(source, first.mesh);
        Assert.AreEqual(445, first.materials[0].textureId);
        Assert.AreEqual(454, second.materials[0].textureId);
        Assert.AreEqual(2, first.frameCount);
        Assert.AreSame(source, LoadCached(name, 0).mesh);
        Assert.AreSame(source, LoadCached(name, -1).mesh);
        AssertGeometryUnchanged(source, first.mesh);
        AssertGeometryUnchanged(source, second.mesh);
    }

    private static (Mesh mesh, MaterialInfo[] materials, int frameCount) LoadCached(string name, short skin)
    {
        return ((Mesh, MaterialInfo[], int))typeof(FFIModelLoader)
            .GetMethod("TryLoadModelFile", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { name, skin });
    }

    private Material CreateMaterial(MaterialInfo[] surfaces, bool terrain)
    {
        var material = ((List<Material>)typeof(FFIModelLoader)
            .GetMethod("CreateMaterials", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { surfaces, "", terrain }))[0];
        owned.Add(material);
        return material;
    }

    private void AddTexture(ushort bank, byte image, int width, int height)
    {
        string key = FFIModelLoader.CurrentWorldContextKey + "_" + bank + "_" + image;
        if (!previousFrames.ContainsKey(key))
        {
            TextureFrames.TryGetValue(key, out var previous);
            previousFrames.Add(key, previous);
        }
        var texture = new Texture2D(width, height);
        owned.Add(texture);
        TextureFrames[key] = new List<Texture2D> { texture };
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
