using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

internal sealed class FFITextureLoader
{
    private readonly Dictionary<(ushort, byte), Texture2D> textureCache = new Dictionary<(ushort, byte), Texture2D>();
    internal readonly Dictionary<(ushort, byte), List<Texture2D>> Frames = new Dictionary<(ushort, byte), List<Texture2D>>();

    internal void Clear()
    {
        textureCache.Clear();
        Frames.Clear();
    }

    internal Texture2D DecodeTexture(IntPtr world, ushort texbsiId, byte imageId)
    {
        var cacheKey = (texbsiId, imageId);
        if (textureCache.TryGetValue(cacheKey, out var cachedTexture))
            return cachedTexture;

        if (world == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Cannot decode texture without an active world context.");
            return null;
        }

        IntPtr resultPtr = RgpreBindings.DecodeTextureWorld(world, texbsiId, imageId);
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

    internal List<Texture2D> DecodeTextureAllFrames(IntPtr world, ushort texbsiId, byte imageId)
    {
        var cacheKey = (texbsiId, imageId);
        if (Frames.TryGetValue(cacheKey, out var cached))
            return cached;

        if (world == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Cannot decode texture frames without an active world context.");
            return null;
        }

        IntPtr resultPtr = RgpreBindings.DecodeTextureAllFramesWorld(world, texbsiId, imageId);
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

        Frames[cacheKey] = frames;
        return frames;
    }
}
