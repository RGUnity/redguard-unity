using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class StandaloneTextureStoreTests
{
    [Test]
    public void StandaloneImagesSeparatePalettesOpacityAndSamplingWithoutChangingSharedTextures()
    {
        string directory = Path.Combine(Path.GetTempPath(), "redguard-textures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "IMAGE.BSI");
        string palettePath = Path.Combine(directory, "FIRST.COL");
        string otherPalettePath = Path.Combine(directory, "SECOND.COL");
        var owned = new HashSet<Texture2D>();
        var store = new TextureStore();
        try
        {
            File.WriteAllBytes(path, Frame());
            File.WriteAllBytes(palettePath, Palette(71));
            File.WriteAllBytes(otherPalettePath, Palette(99));
            var skyOptions = new TextureOptions(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
            var first = store.LoadBsi(path, palettePath, BsiColorMode.Palette, skyOptions);
            owned.Add(first.Texture);
            var again = store.LoadBsi(path, palettePath, BsiColorMode.Palette, skyOptions);
            var otherPalette = store.LoadBsi(path, otherPalettePath, BsiColorMode.Palette, skyOptions);
            owned.Add(otherPalette.Texture);
            var mask = store.LoadBsi(path, null, BsiColorMode.IndexMask, skyOptions);
            owned.Add(mask.Texture);
            var point = store.LoadBsi(path, palettePath, BsiColorMode.Palette, TextureOptions.Screen);
            owned.Add(point.Texture);

            Assert.AreSame(first.Texture, again.Texture);
            Assert.AreNotSame(first.Texture, otherPalette.Texture);
            Assert.AreNotSame(first.Texture, mask.Texture);
            Assert.AreNotSame(first.Texture, point.Texture);
            Assert.AreEqual(TextureFormat.R8, mask.Texture.format);
            Assert.AreEqual(TextureFormat.RGBA32, first.Texture.format);
            Assert.AreEqual(FilterMode.Bilinear, first.Texture.filterMode);
            Assert.AreEqual(FilterMode.Point, point.Texture.filterMode);
            Assert.AreEqual(TextureWrapMode.Clamp, point.Texture.wrapMode);
            Assert.AreEqual(0.5f, first.Scale);

            store.Clear();
            Assert.IsTrue(first.Texture != null);
            var reload = store.LoadBsi(path, palettePath, BsiColorMode.Palette, skyOptions);
            owned.Add(reload.Texture);
            Assert.AreNotSame(first.Texture, reload.Texture);
        }
        finally
        {
            store.Clear();
            foreach (var texture in owned) Object.DestroyImmediate(texture);
            File.Delete(path);
            File.Delete(palettePath);
            File.Delete(otherPalettePath);
            Directory.Delete(directory);
        }
    }

    [Test]
    public void BsiDecoderPreservesOpaquePaletteZeroRawIndicesAndScale()
    {
        var image = new BsiImage(Frame());
        Assert.AreEqual(0.5f, image.Scale);
        CollectionAssert.AreEqual(new byte[] { 0, 1 }, image.Indices);
        CollectionAssert.AreEqual(new[] { new Color32(71, 0, 0, 255), new Color32(0, 90, 0, 255) },
            image.PalettePixels(Palette(71)));
        Assert.Throws<InvalidDataException>(() => image.PalettePixels(new byte[768]));
        var truncated = Frame();
        Array.Resize(ref truncated, truncated.Length - 1);
        Assert.Throws<InvalidDataException>(() => new BsiImage(truncated));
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
        header[22] = 128;
        writer.Write(header);
        writer.Write("DATA".ToCharArray());
        writer.Write(new byte[] { 0, 0, 0, 2, 0, 1 });
        return stream.ToArray();
    }

    private static byte[] Palette(byte red)
    {
        var palette = new byte[776];
        palette[0] = 8;
        palette[1] = 3;
        palette[4] = 0x23;
        palette[5] = 0xB1;
        palette[8] = red;
        palette[12] = 90;
        return palette;
    }
}
