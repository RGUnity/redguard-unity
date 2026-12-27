using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

internal readonly struct TextureOptions
{
    internal readonly FilterMode Filter;
    internal readonly TextureWrapMode Wrap;
    internal readonly bool Linear;

    internal TextureOptions(FilterMode filter, TextureWrapMode wrap, bool linear = false)
    {
        Filter = filter;
        Wrap = wrap;
        Linear = linear;
    }

    internal static readonly TextureOptions Surface = new TextureOptions(FilterMode.Point, TextureWrapMode.Repeat);
    internal static readonly TextureOptions Screen = new TextureOptions(FilterMode.Point, TextureWrapMode.Clamp);
}

/// <summary>
/// Decodes and caches images without choosing a shader or creating a material.
/// Owners release the store with their area/UI; live Unity consumers retain their textures.
/// </summary>
internal sealed class TextureStore
{
    internal readonly Dictionary<(IntPtr world, ushort bank, byte image, TextureOptions options), List<Texture2D>> Frames
        = new Dictionary<(IntPtr, ushort, byte, TextureOptions), List<Texture2D>>();
    private readonly Dictionary<(string path, int frame, TextureOptions options), Texture2D> images
        = new Dictionary<(string, int, TextureOptions), Texture2D>();
    private readonly Dictionary<(string path, string palette, TextureOptions options), (Texture2D Texture, float Scale)> bsiImages
        = new Dictionary<(string, string, TextureOptions), (Texture2D, float)>();
    private readonly HashSet<(ushort bank, byte image)> firstTexelKeyedImages
        = new HashSet<(ushort, byte)>();

    internal void Clear()
    {
        Frames.Clear();
        images.Clear();
        bsiImages.Clear();
        firstTexelKeyedImages.Clear();
    }

    internal void SetFirstTexelKeyedImages(byte[] flat)
    {
        firstTexelKeyedImages.Clear();
        firstTexelKeyedImages.UnionWith(ParseFirstTexelKeyedImages(flat));
    }

    internal static HashSet<(ushort bank, byte image)> ParseFirstTexelKeyedImages(byte[] flat)
    {
        var keyed = new HashSet<(ushort, byte)>();
        const int archiveCount = 512;
        const int countTableSize = archiveCount * 2;
        if (flat == null || flat.Length < countTableSize)
            return keyed;

        int record = countTableSize;
        for (int archive = 0; archive < archiveCount; archive++)
        {
            int countOffset = archive * 2;
            int count = flat[countOffset] | (flat[countOffset + 1] << 8);
            var seenImages = new HashSet<byte>();
            for (int i = 0; i < count; i++)
            {
                if (record + 3 > flat.Length)
                    return keyed;

                byte image = flat[record];
                if (seenImages.Add(image) && (flat[record + 1] & 2) != 0)
                    keyed.Add(((ushort)archive, image));
                record += 3;
            }
        }

        return keyed;
    }

    internal static byte[] FirstTexelKey(byte[] rgba, int width, int height)
    {
        if (rgba == null || width <= 0 || height <= 0)
            return null;

        long first = ((long)height - 1) * width * 4;
        if (first + 4 > rgba.Length)
            return null;

        int offset = (int)first;
        return rgba[offset + 3] == 0
            ? new byte[3]
            : new[] { rgba[offset], rgba[offset + 1], rgba[offset + 2] };
    }

    internal static void ApplyKey(byte[] rgba, byte[] key)
    {
        if (rgba == null || key == null || key.Length < 3)
            return;

        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            if (rgba[i] == key[0] && rgba[i + 1] == key[1] && rgba[i + 2] == key[2])
                rgba[i + 3] = 0;
        }
    }

    internal static byte[] ApplyFirstTexelKey(byte[] rgba, int width, int height, byte[] key)
    {
        key ??= FirstTexelKey(rgba, width, height);
        if (key != null)
            ApplyKey(rgba, key);
        return key;
    }

    internal Texture2D DecodeTexture(IntPtr world, ushort bank, byte image, TextureOptions? options = null)
    {
        var frames = DecodeTextureAllFrames(world, bank, image, options);
        return frames != null && frames.Count > 0 ? frames[0] : null;
    }

    internal List<Texture2D> DecodeTextureAllFrames(IntPtr world, ushort bank, byte image, TextureOptions? options = null)
    {
        var settings = options ?? TextureOptions.Surface;
        var cacheKey = (world, bank, image, settings);
        if (Frames.TryGetValue(cacheKey, out var cached)) return cached;
        if (world == IntPtr.Zero) return null;

        IntPtr decoded = RgpreBindings.DecodeTextureAllFramesWorld(world, bank, image);
        if (decoded == IntPtr.Zero)
        {
            Debug.LogWarning($"Cannot decode TEXBSI.{bank:D3}/{image}: {RgpreBindings.GetLastErrorMessage()}");
            return null;
        }

        var buffer = RgpreBindings.ReadBuffer(decoded);
        try
        {
            int headerSize = Marshal.SizeOf<RgpreBindings.AllFramesHeader>();
            if (buffer.data == IntPtr.Zero || buffer.len < headerSize) return null;
            var header = Marshal.PtrToStructure<RgpreBindings.AllFramesHeader>(buffer.data);
            int imageSize = RgbaSize(header.width, header.height);
            if (imageSize == 0 || header.frameCount <= 0 ||
                (imageSize + 4L) * header.frameCount > buffer.len - headerSize)
                return null;

            // Validate every frame before allocating Unity objects or caching a partial decode.
            IntPtr ptr = buffer.data + headerSize;
            for (int i = 0; i < header.frameCount; i++)
            {
                if (Marshal.ReadInt32(ptr) != imageSize) return null;
                ptr += 4 + (int)imageSize;
            }

            var frames = new List<Texture2D>(header.frameCount);
            ptr = buffer.data + headerSize;
            bool keyed = firstTexelKeyedImages.Contains((bank, image));
            byte[] key = null;
            for (int i = 0; i < header.frameCount; i++)
            {
                ptr += 4;
                var rgba = new byte[(int)imageSize];
                Marshal.Copy(ptr, rgba, 0, rgba.Length);
                if (keyed)
                    key = ApplyFirstTexelKey(rgba, header.width, header.height, key);

                frames.Add(CreateRgbaTexture(rgba, header.width, header.height,
                    $"TEXBSI_{bank}_{image}_F{i}", settings));
                ptr += (int)imageSize;
            }
            Frames.Add(cacheKey, frames);
            return frames;
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }
    }

    internal Texture2D LoadGxa(string path, int frame, TextureOptions? options = null)
    {
        if (string.IsNullOrEmpty(path)) return null;
        path = Path.GetFullPath(path);
        var settings = options ?? TextureOptions.Screen;
        var key = (path, frame, settings);
        if (images.TryGetValue(key, out var cached)) return cached;

        IntPtr decoded = RgpreBindings.DecodeGxa(path, frame);
        if (decoded == IntPtr.Zero)
        {
            Debug.LogWarning($"Cannot decode {path} frame {frame}: {RgpreBindings.GetLastErrorMessage()}");
            return null;
        }

        var buffer = RgpreBindings.ReadBuffer(decoded);
        try
        {
            int headerSize = Marshal.SizeOf<RgpreBindings.TextureHeader>();
            if (buffer.data == IntPtr.Zero || buffer.len < headerSize) return null;
            var header = Marshal.PtrToStructure<RgpreBindings.TextureHeader>(buffer.data);
            int imageSize = RgbaSize(header.width, header.height);
            if (imageSize == 0 ||
                header.rgbaSize != imageSize || imageSize > buffer.len - headerSize)
                return null;

            var texture = CreateRgbaTexture(buffer.data + headerSize, (int)imageSize,
                header.width, header.height, $"GXA_{Path.GetFileNameWithoutExtension(path)}_{frame}", settings);
            images.Add(key, texture);
            return texture;
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }
    }

    // Standalone BSI file. Without a palette the raw indices become an R8 mask.
    internal (Texture2D Texture, float Scale) LoadBsi(string path, string palettePath, TextureOptions options)
    {
        var key = (path, palettePath, options);
        if (bsiImages.TryGetValue(key, out var cached)) return cached;

        var image = new BsiImage(File.ReadAllBytes(path));
        var pixels = palettePath == null ? null : image.PalettePixels(File.ReadAllBytes(palettePath));
        var texture = new Texture2D(image.Width, image.Height,
            pixels == null ? TextureFormat.R8 : TextureFormat.RGBA32, false, options.Linear)
        {
            name = Path.GetFileNameWithoutExtension(path),
            filterMode = options.Filter,
            wrapMode = options.Wrap
        };
        if (pixels == null)
            texture.LoadRawTextureData(image.Indices);
        else
            texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return bsiImages[key] = (texture, image.Scale);
    }

    private static int RgbaSize(int width, int height)
    {
        long pixels = (long)width * height;
        return width > 0 && height > 0 && pixels <= int.MaxValue / 4 ? (int)pixels * 4 : 0;
    }

    private static Texture2D CreateRgbaTexture(IntPtr data, int length, int width, int height,
        string name, TextureOptions options)
    {
        var rgba = new byte[length];
        Marshal.Copy(data, rgba, 0, length);
        return CreateRgbaTexture(rgba, width, height, name, options);
    }

    private static Texture2D CreateRgbaTexture(byte[] rgba, int width, int height,
        string name, TextureOptions options)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, options.Linear)
        {
            name = name,
            filterMode = options.Filter,
            wrapMode = options.Wrap
        };
        texture.LoadRawTextureData(rgba);
        texture.Apply();
        return texture;
    }
}
