using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class TextureStoreTests
{
    private readonly List<Texture2D> owned = new List<Texture2D>();

    [TearDown]
    public void TearDown()
    {
        foreach (var texture in owned) Object.DestroyImmediate(texture);
        owned.Clear();
    }

    [Test]
    public void SingleFrameAndAnimationShareDecodedTextures()
    {
        var store = new TextureStore();
        var frames = new List<Texture2D> { Texture(), Texture() };
        var world = new IntPtr(123);
        store.Frames.Add((world, 357, 0, TextureOptions.Surface), frames);

        Assert.AreSame(frames, store.DecodeTextureAllFrames(world, 357, 0));
        Assert.AreSame(frames[0], store.DecodeTexture(world, 357, 0));
    }

    [Test]
    public void WorldAndTextureOptionsHaveIndependentCacheEntries()
    {
        var store = new TextureStore();
        var world = new IntPtr(123);
        var otherWorld = new IntPtr(456);
        var surface = Texture();
        var otherPalette = Texture();
        var screen = Texture();
        var linear = Texture();
        var linearOptions = new TextureOptions(FilterMode.Point, TextureWrapMode.Repeat, true);
        store.Frames.Add((world, 2, 0, TextureOptions.Surface), new List<Texture2D> { surface });
        store.Frames.Add((otherWorld, 2, 0, TextureOptions.Surface), new List<Texture2D> { otherPalette });
        store.Frames.Add((world, 2, 0, TextureOptions.Screen), new List<Texture2D> { screen });
        store.Frames.Add((world, 2, 0, linearOptions), new List<Texture2D> { linear });

        Assert.AreSame(surface, store.DecodeTexture(world, 2, 0));
        Assert.AreSame(otherPalette, store.DecodeTexture(otherWorld, 2, 0));
        Assert.AreSame(screen, store.DecodeTexture(world, 2, 0, TextureOptions.Screen));
        Assert.AreSame(linear, store.DecodeTexture(world, 2, 0, linearOptions));
    }

    [Test]
    public void ClearingStorePreservesTexturesRetainedByLiveConsumers()
    {
        var store = new TextureStore();
        var texture = Texture();
        store.Frames.Add((IntPtr.Zero, 2, 0, TextureOptions.Surface), new List<Texture2D> { texture });

        store.Clear();

        Assert.IsTrue(texture != null);
        Assert.IsNull(store.DecodeTexture(IntPtr.Zero, 2, 0));
    }

    private Texture2D Texture()
    {
        var texture = new Texture2D(2, 2);
        owned.Add(texture);
        return texture;
    }
}
