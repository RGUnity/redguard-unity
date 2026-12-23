using System.IO;
using NUnit.Framework;
using UnityEngine;

public class WorldSkyTests
{
    [Test]
    public void WorldSkyShaderIsIncludedAndCompiles()
    {
        var shader = Resources.Load<Shader>("WorldSky");
        Assert.IsNotNull(shader);
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
    }

    [Test]
    public void SkyAndDiscAreSelectedPerWorldEvenWithoutTerrain()
    {
        var worlds = FFIWorldStore.ParseWorlds(new[]
        {
            "world_skyfx[14]=sky888.bsi", "world_sunimg[14]=sun001.bsi",
            "world_skylevel[14]=-4500", "world_sunimgrgb[14]=255, 225, 100",
            "world_skyfx[27]=skynit.bsi", "world_fogrgb[27]=0,0,10"
        });

        Assert.AreEqual("SKY888", worlds[14].skyBoxBSI);
        Assert.AreEqual("SUN001", worlds[14].sunImage);
        Assert.AreEqual(-4500, worlds[14].skyLevel);
        Assert.AreEqual(new Color32(255, 225, 100, 255), worlds[14].sunTint);
        Assert.AreEqual("SKYNIT", worlds[27].skyBoxBSI);
        Assert.IsEmpty(worlds[27].sunImage);
        Assert.AreEqual(new Color32(0, 0, 10, 255), worlds[27].fogColor);
    }

    [Test]
    public void IslandSunUsesAngleAndSkewInSceneAxes()
    {
        Assert.AreEqual(new Vector3(-11313, 11313, -16000), WorldSky.SunCenter(256, 512));
    }

    [Test]
    public void SkyUsesExternalPaletteAndKeepsIndexZeroOpaque()
    {
        var image = new BsiImage(Frame());
        var palette = new byte[776];
        palette[0] = 8;
        palette[1] = 3;
        palette[4] = 0x23;
        palette[5] = 0xB1;
        palette[8] = 71;
        palette[12] = 90;

        Assert.AreEqual(1f, image.Scale);
        CollectionAssert.AreEqual(new[] { new Color32(71, 0, 0, 255), new Color32(0, 90, 0, 255) },
            image.PalettePixels(palette));
        Assert.Throws<InvalidDataException>(() => image.PalettePixels(new byte[768]));
    }

    [Test]
    public void TruncatedFrameIsRejected()
    {
        var frame = Frame();
        System.Array.Resize(ref frame, frame.Length - 1);
        Assert.Throws<InvalidDataException>(() => new BsiImage(frame));
    }

    private static byte[] Frame()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("BHDR".ToCharArray());
        writer.Write(new byte[] { 0, 0, 0, 26 });
        var header = new byte[26];
        header[4] = 2;
        header[6] = 1;
        header[14] = 1;
        writer.Write(header);
        writer.Write("DATA".ToCharArray());
        writer.Write(new byte[] { 0, 0, 0, 2, 0, 1 });
        return stream.ToArray();
    }
}
