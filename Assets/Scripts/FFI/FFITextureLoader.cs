using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

public static class FFITextureLoader
{
    private const int PaletteHeaderSize = 8;
    private const int PaletteColorCount = 256;
    private const int PaletteStride = 3;

    private static readonly Dictionary<string, Texture2D> textureCache = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<string, List<Texture2D>> allFramesCache = new Dictionary<string, List<Texture2D>>();
    private static readonly Dictionary<string, Color32[]> paletteCache = new Dictionary<string, Color32[]>();

    /// <summary>Images whose RGM FLAT record sets flag bit 1, keyed by their first stored texel.</summary>
    public static HashSet<(ushort, byte)> FirstTexelKeyed = new HashSet<(ushort, byte)>();

    /// <summary>
    /// The engine keys a FLAT-flagged image by the colour of its first stored texel instead of
    /// palette entry zero, e.g. the dark gaps between palm leaflets. Rows arrive bottom-up, so
    /// that texel starts the last row.
    /// </summary>
    public static byte[] FirstTexelKey(byte[] rgba, int width, int height)
    {
        int first = (height - 1) * width * 4;
        if (height <= 0 || width <= 0 || rgba.Length < first + 4) return null;
        // Entry zero already decodes transparent; its uploaded colour is black.
        return rgba[first + 3] == 0
            ? new byte[3]
            : new[] { rgba[first], rgba[first + 1], rgba[first + 2] };
    }

    /// <summary>Clears the alpha of every texel matching the key colour.</summary>
    public static void ApplyKey(byte[] rgba, byte[] key)
    {
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            if (rgba[i] == key[0] && rgba[i + 1] == key[1] && rgba[i + 2] == key[2])
                rgba[i + 3] = 0;
        }
    }

    public static void ClearCache()
    {
        foreach (var tex in textureCache.Values)
        {
            if (tex != null)
                UnityEngine.Object.Destroy(tex);
        }
        foreach (var frames in allFramesCache.Values)
        {
            foreach (var tex in frames)
            {
                if (tex != null)
                    UnityEngine.Object.Destroy(tex);
            }
        }
        textureCache.Clear();
        allFramesCache.Clear();
        paletteCache.Clear();
    }

    public static Texture2D DecodeTexture(ushort texbsiId, byte imageId)
    {
        string cacheKey = FFIModelLoader.CurrentWorldContextKey + "_" + texbsiId + "_" + imageId;
        if (textureCache.TryGetValue(cacheKey, out var cachedTexture))
            return cachedTexture;

        if (FFIModelLoader.CurrentWorldHandle == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Cannot decode texture without an active world context.");
            return null;
        }

        IntPtr resultPtr = RgpreBindings.DecodeTextureWorld(FFIModelLoader.CurrentWorldHandle, texbsiId, imageId);
        if (resultPtr == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Failed to decode texture TEXBSI." + texbsiId.ToString("D3") +
                " image " + imageId + ": " + RgpreBindings.GetLastErrorMessage());
            return null;
        }

        RgpreBindings.NativeBuffer buffer = RgpreBindings.ReadBuffer(resultPtr);
        byte[] rgbaData;
        int width;
        int height;
        try
        {
            int headerSize = Marshal.SizeOf<RgpreBindings.TextureHeader>();
            if (buffer.data == IntPtr.Zero || buffer.len < headerSize)
            {
                return null;
            }

            var header = Marshal.PtrToStructure<RgpreBindings.TextureHeader>(buffer.data);
            width = header.width;
            height = header.height;
            int rgbaSize = header.rgbaSize;
            if (width <= 0 || height <= 0 || rgbaSize <= 0 || buffer.len < headerSize + rgbaSize)
            {
                return null;
            }

            rgbaData = new byte[rgbaSize];
            Marshal.Copy(buffer.data + headerSize, rgbaData, 0, rgbaSize);
            if (FirstTexelKeyed.Contains((texbsiId, imageId)) && FirstTexelKey(rgbaData, width, height) is { } key)
                ApplyKey(rgbaData, key);
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "TEXBSI_" + texbsiId + "_" + imageId,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };

        texture.LoadRawTextureData(rgbaData);
        texture.Apply();

        textureCache[cacheKey] = texture;
        return texture;
    }

    public static List<Texture2D> DecodeTextureAllFrames(ushort texbsiId, byte imageId)
    {
        string cacheKey = FFIModelLoader.CurrentWorldContextKey + "_" + texbsiId + "_" + imageId;
        if (allFramesCache.TryGetValue(cacheKey, out var cached))
            return cached;

        if (FFIModelLoader.CurrentWorldHandle == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Cannot decode texture frames without an active world context.");
            return null;
        }

        IntPtr resultPtr = RgpreBindings.DecodeTextureAllFramesWorld(FFIModelLoader.CurrentWorldHandle, texbsiId, imageId);
        if (resultPtr == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Failed to decode all frames for TEXBSI." + texbsiId.ToString("D3") +
                " image " + imageId + ": " + RgpreBindings.GetLastErrorMessage());
            return null;
        }

        RgpreBindings.NativeBuffer buffer = RgpreBindings.ReadBuffer(resultPtr);
        var frames = new List<Texture2D>();
        try
        {
            int headerSize = Marshal.SizeOf<RgpreBindings.AllFramesHeader>();
            if (buffer.data == IntPtr.Zero || buffer.len < headerSize)
                return null;

            var header = Marshal.PtrToStructure<RgpreBindings.AllFramesHeader>(buffer.data);
            if (header.width <= 0 || header.height <= 0 || header.frameCount <= 0)
                return null;

            IntPtr ptr = buffer.data + headerSize;
            IntPtr end = buffer.data + buffer.len;
            bool keyed = FirstTexelKeyed.Contains((texbsiId, imageId));
            byte[] key = null;

            for (int i = 0; i < header.frameCount; i++)
            {
                if ((end.ToInt64() - ptr.ToInt64()) < 4)
                    break;

                int rgbaSize = Marshal.ReadInt32(ptr);
                ptr += 4;

                if (rgbaSize <= 0 || (end.ToInt64() - ptr.ToInt64()) < rgbaSize)
                    break;

                byte[] rgbaData = new byte[rgbaSize];
                Marshal.Copy(ptr, rgbaData, 0, rgbaSize);
                ptr += rgbaSize;
                if (keyed)
                {
                    // Every frame uses the key of the first frame's first texel.
                    key ??= FirstTexelKey(rgbaData, header.width, header.height);
                    if (key != null) ApplyKey(rgbaData, key);
                }

                var texture = new Texture2D(header.width, header.height, TextureFormat.RGBA32, false)
                {
                    name = "TEXBSI_" + texbsiId + "_" + imageId + "_F" + i,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Repeat
                };
                texture.LoadRawTextureData(rgbaData);
                texture.Apply();
                frames.Add(texture);
            }
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }

        allFramesCache[cacheKey] = frames;
        return frames;
    }

    public static Color GetPaletteColor(byte colorIndex, string paletteName)
    {
        if (TryGetPalette(paletteName, out Color32[] colors) && colorIndex < colors.Length)
            return colors[colorIndex];

        return Color.magenta;
    }

    private static bool TryGetPalette(string paletteName, out Color32[] colors)
    {
        if (paletteCache.TryGetValue(paletteName, out colors))
            return true;

        string artFolder = Game.pathManager.GetArtFolder();
        string palettePath = ResolvePalettePath(artFolder, paletteName);
        if (string.IsNullOrEmpty(palettePath))
        {
            colors = null;
            return false;
        }

        byte[] bytes = File.ReadAllBytes(palettePath);
        int dataOffset = bytes.Length >= PaletteHeaderSize + PaletteColorCount * PaletteStride ? PaletteHeaderSize : 0;
        if (bytes.Length < dataOffset + PaletteColorCount * PaletteStride)
        {
            colors = null;
            return false;
        }

        colors = new Color32[PaletteColorCount];
        for (int i = 0; i < PaletteColorCount; i++)
        {
            int start = dataOffset + i * PaletteStride;
            colors[i] = new Color32(bytes[start], bytes[start + 1], bytes[start + 2], 255);
        }

        paletteCache[paletteName] = colors;
        return true;
    }

    private static string ResolvePalettePath(string artFolder, string paletteName)
        => FFIPathUtils.ResolveFile(artFolder, paletteName, ".COL");
}
