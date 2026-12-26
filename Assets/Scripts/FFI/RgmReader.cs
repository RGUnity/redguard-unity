using System;
using System.Collections.Generic;

internal sealed class RgmReader
{
    private readonly IntPtr world;
    private readonly RgmData map;
    private readonly TextureStore textures;

    internal RgmReader(IntPtr world, RgmData map, TextureStore textures)
    {
        this.world = world;
        this.map = map;
        this.textures = textures;
    }

    private static int ReadSignedInt24(MemoryReader reader)
    {
        int value = reader.ReadByte() | (reader.ReadByte() << 8) | (reader.ReadByte() << 16);
        if ((value & 0x00800000) != 0)
        {
            value |= unchecked((int)0xFF000000);
        }

        return value;
    }

    private static int ReadUnsignedInt24(MemoryReader reader)
        => reader.ReadByte() | (reader.ReadByte() << 8) | (reader.ReadByte() << 16);

    private static int ReadLegacyShiftedInt24(MemoryReader reader)
    {
        int b0 = reader.ReadByte();
        int b1 = reader.ReadByte();
        int b2 = reader.ReadByte();
        return (b0 << 8) | (b1 << 16) | (b2 << 24);
    }

    private byte[] GetSection(string tag)
    {
        if (world == IntPtr.Zero)
            return null;

        IntPtr ptr = RgpreBindings.GetRgmSectionWorld(world, tag, 0);
        if (ptr == IntPtr.Zero) return null;
        return RgpreBindings.ExtractBytesAndFree(ptr);
    }

    internal IEnumerable<RgmData.RGMMPOBItem> ReadActors()
    {
        textures.SetFirstTexelKeyedImages(GetSection("FLAT"));
        PopulateRawSections();
        ParseRAHD(GetSection("RAHD"));
        ParseMPMK(GetSection("MPMK"));

        return ReadPlacements(GetSection("MPOB"));
    }

    private void ParseMPMK(byte[] mpmkBytes)
    {
        map.MPMK.items.Clear();

        if (mpmkBytes == null || mpmkBytes.Length < 4)
            return;

        var reader = new MemoryReader(mpmkBytes);
        uint numItems = (uint)reader.ReadInt32();
        for (int i = 0; i < (int)numItems; i++)
        {
            int posX = ReadLegacyShiftedInt24(reader);
            reader.ReadByte();
            int posY = ReadLegacyShiftedInt24(reader);
            reader.ReadByte();
            int posZ = ReadLegacyShiftedInt24(reader);
            reader.ReadByte();

            map.MPMK.items.Add(new RgmData.RGMMPMKItem
            {
                posX = posX,
                posY = posY,
                posZ = posZ,
            });
        }
    }

    private void PopulateRawSections()
    {
        byte[] raatBytes = GetSection("RAAT");
        byte[] ranmBytes = GetSection("RANM");
        byte[] ralcBytes = GetSection("RALC");
        byte[] raanBytes = GetSection("RAAN");
        byte[] ragrBytes = GetSection("RAGR");
        byte[] rastBytes = GetSection("RAST");
        byte[] rasbBytes = GetSection("RASB");
        byte[] ravaBytes = GetSection("RAVA");
        byte[] rascBytes = GetSection("RASC");
        byte[] rahkBytes = GetSection("RAHK");

        if (raatBytes != null) map.RAAT.attributes = raatBytes;
        if (raanBytes != null) map.RAAN.data = raanBytes;
        if (ragrBytes != null) map.RAGR.data = ragrBytes;
        if (rahkBytes != null) map.RAHK.data = rahkBytes;
        if (rascBytes != null) map.RASC.scripts = rascBytes;

        if (ranmBytes != null)
        {
            map.RANM.data = new char[ranmBytes.Length];
            for (int i = 0; i < ranmBytes.Length; i++)
                map.RANM.data[i] = (char)ranmBytes[i];
        }

        if (rastBytes != null)
        {
            map.RAST.text = new char[rastBytes.Length];
            for (int i = 0; i < rastBytes.Length; i++)
                map.RAST.text[i] = (char)rastBytes[i];
        }

        if (rasbBytes != null && rasbBytes.Length >= 4)
        {
            map.RASB.offsets = new int[rasbBytes.Length / 4];
            for (int i = 0; i < map.RASB.offsets.Length; i++)
                map.RASB.offsets[i] = BitConverter.ToInt32(rasbBytes, i * 4);
        }

        if (ravaBytes != null && ravaBytes.Length >= 4)
        {
            map.RAVA.data = new int[ravaBytes.Length / 4];
            for (int i = 0; i < map.RAVA.data.Length; i++)
                map.RAVA.data[i] = BitConverter.ToInt32(ravaBytes, i * 4);
        }

        const int RalcItemSize = 12; // 3x int32
        if (ralcBytes != null && ralcBytes.Length >= RalcItemSize)
        {
            int count = ralcBytes.Length / RalcItemSize;
            map.RALC.items = new List<RgmData.RGMRALCItem>(count);
            for (int i = 0; i < count; i++)
            {
                int off = i * RalcItemSize;
                map.RALC.items.Add(new RgmData.RGMRALCItem
                {
                    offsetX = BitConverter.ToInt32(ralcBytes, off),
                    offsetY = BitConverter.ToInt32(ralcBytes, off + 4),
                    offsetZ = BitConverter.ToInt32(ralcBytes, off + 8)
                });
            }
        }
    }

    private void ParseRAHD(byte[] rahdBytes)
    {
        if (rahdBytes == null || rahdBytes.Length <= 4)
        {
            return;
        }

        var reader = new MemoryReader(rahdBytes);
        uint numItems = (uint)reader.ReadInt32();
        for (int i = 0; i < (int)numItems; i++)
        {
            var item = new RgmData.RGMRAHDItem();
            item.index = i;
            item.unknown0 = reader.ReadInt32();
            item.unknown1 = reader.ReadInt32();
            char[] nameChars = reader.ReadChars(9);
            item.scriptName = new string(nameChars).Split('\0')[0];
            item.MPOBCount = reader.ReadInt32();
            item.unknown2 = reader.ReadInt32();
            item.RANMLength = reader.ReadInt32();
            item.RANMOffset = reader.ReadInt32();
            item.RAATOffset = reader.ReadInt32();
            item.RAANCount = reader.ReadInt32();
            item.RAANLength = reader.ReadInt32();
            item.RAANOffset = reader.ReadInt32();
            item.RAGRMaxGroup = reader.ReadInt32();
            item.RAGROffset = reader.ReadInt32();
            item.unknown3 = reader.ReadInt32();
            item.unknown4 = reader.ReadInt32();
            item.unknown5 = reader.ReadInt32();
            item.RASBCount = reader.ReadInt32();
            item.RASBLength = reader.ReadInt32();
            item.RASBOffset = reader.ReadInt32();
            item.RASCLength = reader.ReadInt32();
            item.RASCOffset = reader.ReadInt32();
            item.RASCThreadStart = reader.ReadInt32();
            item.RAHKLength = reader.ReadInt32();
            item.RAHKOffset = reader.ReadInt32();
            item.RALCCount = reader.ReadInt32();
            item.RALCLength = reader.ReadInt32();
            item.RALCOffset = reader.ReadInt32();
            item.RAEXLength = reader.ReadInt32();
            item.RAEXOffset = reader.ReadInt32();
            item.RAVACount = reader.ReadInt32();
            item.RAVALength = reader.ReadInt32();
            item.RAVAOffset = reader.ReadInt32();
            item.unknown6 = reader.ReadInt32();
            item.frameCount = reader.ReadInt32();
            item.MPSZNormalId = reader.ReadInt32();
            item.MPSZCombatId = reader.ReadInt32();
            item.MPSZDeadId = reader.ReadInt32();
            item.unknown7 = reader.ReadInt16();
            item.unknown8 = reader.ReadInt16();
            item.unknown9 = reader.ReadInt16();
            item.textureId = reader.ReadInt16();
            item.RAVCOffset = reader.ReadInt32();

            map.RAHD.dict[item.scriptName] = item;
        }
    }

    private static IEnumerable<RgmData.RGMMPOBItem> ReadPlacements(byte[] mpobBytes)
    {
        if (mpobBytes == null || mpobBytes.Length <= 4)
        {
            yield break;
        }

        var reader = new MemoryReader(mpobBytes);
        uint numItems = (uint)reader.ReadInt32();
        for (int i = 0; i < (int)numItems; i++)
        {
            var mpob = new RgmData.RGMMPOBItem();
            mpob.id = (uint)reader.ReadInt32();                     // 4 bytes
            mpob.type = (RgmData.ObjectType)reader.ReadByte();    // 1 byte
            mpob.isActive = reader.ReadByte();                      // isActive 1 byte

            char[] scriptChars = reader.ReadChars(9);               // 9 bytes
            mpob.scriptName = new string(scriptChars).Split('\0')[0];

            char[] modelChars = reader.ReadChars(9);                // 9 bytes
            string rawModel = new string(modelChars).Split('\0')[0];
            mpob.modelName = FFIPathUtils.NormalizeModelName(rawModel);

            mpob.isStatic = reader.ReadByte();                      // isStatic 1 byte
            mpob.unknown1 = reader.ReadInt16();                     // unknown1 2 bytes

            // positions are 24-bit + 1 padding byte each
            mpob.posX = ReadSignedInt24(reader);
            reader.ReadByte();
            mpob.posY = ReadSignedInt24(reader);
            reader.ReadByte();
            mpob.posZ = ReadUnsignedInt24(reader);

            mpob.anglex = reader.ReadInt32();                       // 4 bytes
            mpob.angley = reader.ReadInt32();                       // 4 bytes
            mpob.anglez = reader.ReadInt32();                       // 4 bytes

            ushort textureData = reader.ReadUInt16();               // 2 bytes
            mpob.textureId = (byte)(textureData >> 7);
            mpob.imageId = (byte)(textureData & 0x7F);
            mpob.intensity = reader.ReadInt16();                    // 2 bytes
            mpob.radius = reader.ReadInt16();                       // 2 bytes
            mpob.modelId = reader.ReadInt16();                      // modelId 2 bytes
            mpob.worldId = reader.ReadInt16();                      // worldId 2 bytes
            mpob.red = reader.ReadInt16();                          // 2 bytes
            mpob.green = reader.ReadInt16();                        // 2 bytes
            mpob.blue = reader.ReadInt16();                         // 2 bytes

            yield return mpob;
        }
    }
}
