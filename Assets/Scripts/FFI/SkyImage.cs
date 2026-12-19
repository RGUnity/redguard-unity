using System;
using System.IO;
using System.Text;
using UnityEngine;

// The pinned rgpre plugin exposes TEXBSI banks only. The standalone Glide
// sky and sun files each contain a single raw indexed frame.
internal sealed class SkyImage
{
    internal readonly int Width, Height;
    internal readonly float Scale;
    private readonly byte[] indices;

    internal SkyImage(byte[] bsi)
    {
        using var reader = new BinaryReader(new MemoryStream(bsi));
        while (reader.BaseStream.Position + 8 <= bsi.Length)
        {
            string tag = Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (tag == "END ") break;
            int length = System.Net.IPAddress.NetworkToHostOrder(reader.ReadInt32());
            long end = reader.BaseStream.Position + length;
            if (length < 0 || end > bsi.Length)
                throw new InvalidDataException("Invalid sky BSI chunk length.");

            if (tag == "BHDR" && length == 26)
            {
                reader.BaseStream.Position += 4;
                Width = reader.ReadInt16();
                Height = reader.ReadInt16();
                reader.BaseStream.Position += 6;
                int frames = reader.ReadInt16();
                reader.BaseStream.Position += 6;
                int scale = reader.ReadUInt16();
                Scale = scale == 0 ? 1f : scale / 256f;
                if (frames != 1 || reader.ReadUInt16() != 0)
                    throw new InvalidDataException("Expected a single uncompressed sky frame.");
            }
            else if (tag == "DATA")
            {
                if (Width <= 0 || Height <= 0 || length != Width * Height)
                    throw new InvalidDataException("Invalid sky BSI dimensions.");
                indices = reader.ReadBytes(length);
                return;
            }
            reader.BaseStream.Position = end;
        }
        throw new InvalidDataException("Missing sky BSI frame.");
    }

    internal Color32[] SkyPixels(byte[] palette)
    {
        if (palette.Length != 776 || BitConverter.ToInt32(palette, 0) != 776 ||
            BitConverter.ToInt32(palette, 4) != 0xB123)
            throw new InvalidDataException("Invalid sky COL palette.");

        var pixels = new Color32[indices.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            int offset = 8 + 3 * indices[i];
            pixels[i] = new Color32(palette[offset], palette[offset + 1], palette[offset + 2], 255);
        }
        return pixels;
    }

    internal Texture2D CreateTexture(string name, byte[] palette = null)
    {
        // Keep encoded sky RGB for Glide filtering. Sun indices are opacity.
        var pixels = palette == null ? null : SkyPixels(palette);
        var texture = new Texture2D(Width, Height, pixels == null ? TextureFormat.R8 : TextureFormat.RGBA32, false, true)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat
        };
        if (pixels == null)
            texture.LoadRawTextureData(indices);
        else
            texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
