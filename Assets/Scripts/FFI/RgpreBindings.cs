using System;
using System.Runtime.InteropServices;
using System.Text;

internal static class RgpreBindings
{
    private static bool worldRgmRuntimeUnavailable;

    [StructLayout(LayoutKind.Sequential)]
    public struct ByteBuffer
    {
        public IntPtr ptr;
        public int len;
    }

    public struct NativeBuffer
    {
        public IntPtr data;
        public int len;
        public IntPtr handle;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TextureHeader
    {
        public int width;
        public int height;
        public int frameCount;
        public int rgbaSize;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct AllFramesHeader
    {
        public int width;
        public int height;
        public int frameCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgmdHeader
    {
        public int magic;
        public int version;
        public int submeshCount;
        public int frameCount;
        public int totalVertexCount;
        public int totalIndexCount;
        public uint radius;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgmdDeltaVertex
    {
        public float dx, dy, dz;
        public float dnx, dny, dnz;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgmdSubmeshHeader
    {
        public byte textured;       // 0 = solid color (color holds resolved RGB), 1 = textured
        public byte colorR;         // resolved RGB red (solid) or 0 (textured)
        public byte colorG;         // resolved RGB green (solid) or 0 (textured)
        public byte colorB;         // resolved RGB blue (solid) or 0 (textured)
        public ushort textureId;    // TEXBSI id (textured) or 0 (solid)
        public byte imageId;        // TEXBSI image (textured) or 0 (solid)
        private byte _pad;
        public int vertexCount;
        public int indexCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgmdVertex
    {
        public float px;
        public float py;
        public float pz;
        public float nx;
        public float ny;
        public float nz;
        public float u;
        public float v;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RobHeader
    {
        public int segmentCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RobSegmentHeader
    {
        public long segmentName;
        public byte hasModel;
        private byte _pad0;
        private byte _pad1;
        private byte _pad2;
        public int modelDataSize;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgplHeader
    {
        public int magic;
        public int placementCount;
        public int lightCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgplPlacement
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] modelName;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] sourceId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public float[] transform;
        public ushort textureId;
        public byte imageId;
        public byte objectType;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgplLight
    {
        public long name0;
        public long name1;
        public long name2;
        public long name3;
        public float r;
        public float g;
        public float b;
        public float posX;
        public float posY;
        public float posZ;
        public float range;
        public byte lightType;
        private byte _pad0;
        private byte _pad1;
        private byte _pad2;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmHeader
    {
        public int magic;
        public uint version;
        public uint walkMapCount;
        public uint walkNodeCount;
        public uint routeCount;
        public uint ravcCount;
        public uint mpszCount;
        public uint raexCount;
        public uint localLightCount;
        public uint ropeCount;
        public uint flatCount;
        public uint rafsCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmWalkMap
    {
        public uint mapId;
        public int posX, posY, posZ;
        public uint radius;
        public uint nodeStart;
        public uint nodeCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmWalkNode
    {
        public uint mapIndex;
        public ushort posX;
        public short posY;
        public ushort posZ;
        public byte reserved;
        private byte _pad;
        public uint routeStart;
        public uint routeCount;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmRoute
    {
        public ushort targetNodeId;
        public ushort cost;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmRavc
    {
        public sbyte offsetX, offsetY, offsetZ;
        private byte _pad0;
        public ushort vertex;
        private ushort _pad1;
        public uint radius;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmMpsz
    {
        public byte flags;
        private byte _pad0, _pad1, _pad2;
        public int totalX, totalY, totalZ;
        public int centerX, centerY, centerZ;
        public int posX, posY, posZ;
        public int negX, negY, negZ;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmRaex
    {
        public short grip0, grip1, scabbard0, scabbard1, unknown08;
        public short textureId, vVertex, vSize, tauntId;
        public short unknown12, unknown14, unknown16;
        public short rangeMin, rangeIdeal, rangeMax;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmLocalLight
    {
        public uint link;
        public uint worldId;
        public int posX, posY, posZ;
        public short radius;
        public short field16;
        public short red, green, blue;
        public byte field1e;
        public byte active;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public byte[] field20;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public byte[] field26;
        private ushort _pad;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmRope
    {
        public uint id;
        public int posX, posY, posZ;
        public int angleY;
        public int ropeType;
        public int swing;
        public int speed;
        public short length;
        public byte unknown0;
        private byte _pad;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] staticModel;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] ropeModel;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 7)] public int[] unknown1;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmFlat
    {
        public uint id;
        public int posX, posY, posZ;
        public ushort textureId;
        public byte imageId;
        private byte _pad;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgrmRafs
    {
        public byte flags;
        private byte _pad;
        public ushort animationGroup;
        public short centerX, centerY, centerZ;
        public short radius;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct RgWorldDescriptor
    {
        public int worldId;
        public byte hasWld;
        private byte _pad0;
        private byte _pad1;
        private byte _pad2;
        public ushort texbsiId;
        private byte _pad3;
        private byte _pad4;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public byte[] rgmPath;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public byte[] wldPath;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public byte[] palettePath;
    }

    // ========== Native imports ==========

    [DllImport("rgpre", EntryPoint = "rg_free_buffer", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FreeBufferNative(IntPtr buffer);

    [DllImport("rgpre", EntryPoint = "rg_last_error", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr LastErrorNative();

    [DllImport("rgpre", EntryPoint = "rg_open_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr OpenWorldNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir,
        int worldId);

    [DllImport("rgpre", EntryPoint = "rg_open_world_explicit", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr OpenWorldExplicitNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string rgmPath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string wldPath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string palettePath);

    [DllImport("rgpre", EntryPoint = "rg_close_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern void CloseWorldNative(IntPtr worldHandle);

    [DllImport("rgpre", EntryPoint = "rg_world_count", CallingConvention = CallingConvention.Cdecl)]
    private static extern int WorldCountNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir);

    [DllImport("rgpre", EntryPoint = "rg_get_world_descriptor", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr GetWorldDescriptorNative(IntPtr worldHandle);

    [DllImport("rgpre", EntryPoint = "rg_get_world_terrain", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr GetWorldTerrainNative(IntPtr worldHandle);

    [DllImport("rgpre", EntryPoint = "rg_get_world_placements", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr GetWorldPlacementsNative(IntPtr worldHandle);

    [DllImport("rgpre", EntryPoint = "rg_get_world_rgm_runtime", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr GetWorldRgmRuntimeNative(IntPtr worldHandle);

    [DllImport("rgpre", EntryPoint = "rg_decode_texture_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr DecodeTextureWorldNative(IntPtr worldHandle, ushort textureId, byte imageId);

    [DllImport("rgpre", EntryPoint = "rg_decode_texture_all_frames_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr DecodeTextureAllFramesWorldNative(IntPtr worldHandle, ushort textureId, byte imageId);

    [DllImport("rgpre", EntryPoint = "rg_rgm_section_count_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern int RgmSectionCountWorldNative(IntPtr worldHandle,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string sectionTag);

    [DllImport("rgpre", EntryPoint = "rg_get_rgm_section_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr GetRgmSectionWorldNative(
        IntPtr worldHandle,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string sectionTag,
        int sectionIndex);

    // --- Scene data (RGMD binary) ---

    [DllImport("rgpre", EntryPoint = "rg_parse_model_data_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ParseModelDataWorldNative(
        IntPtr worldHandle,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath);

    [DllImport("rgpre", EntryPoint = "rg_parse_rob_data_world", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ParseRobDataWorldNative(
        IntPtr worldHandle,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath);

    // --- GLB export ---

    [DllImport("rgpre", EntryPoint = "rg_convert_model_from_path_with_palette", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ConvertModelFromPathWithPaletteNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string palettePath);

    [DllImport("rgpre", EntryPoint = "rg_convert_model_from_path", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ConvertModelFromPathNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir);

    [DllImport("rgpre", EntryPoint = "rg_convert_rgm_from_path", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ConvertRgmFromPathNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir);

    [DllImport("rgpre", EntryPoint = "rg_convert_wld_from_path", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ConvertWldFromPathNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string assetsDir);

    // --- Audio ---

    [DllImport("rgpre", EntryPoint = "rg_sfx_effect_count", CallingConvention = CallingConvention.Cdecl)]
    private static extern int SfxEffectCountNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath);

    [DllImport("rgpre", EntryPoint = "rg_convert_sfx_to_wav", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ConvertSfxToWavNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath,
        int effectIndex);

    [DllImport("rgpre", EntryPoint = "rg_open_rtx", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr OpenRtxNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath);

    [DllImport("rgpre", EntryPoint = "rg_close_rtx", CallingConvention = CallingConvention.Cdecl)]
    private static extern void CloseRtxNative(IntPtr handle);

    [DllImport("rgpre", EntryPoint = "rg_rtx_handle_entry_count", CallingConvention = CallingConvention.Cdecl)]
    private static extern int RtxHandleEntryCountNative(IntPtr handle);

    [DllImport("rgpre", EntryPoint = "rg_rtx_handle_entry_tag", CallingConvention = CallingConvention.Cdecl)]
    private static extern int RtxHandleEntryTagNative(IntPtr handle, int entryIndex);

    [DllImport("rgpre", EntryPoint = "rg_rtx_handle_convert_entry_to_wav", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr RtxHandleConvertEntryToWavNative(IntPtr handle, int entryIndex);

    [DllImport("rgpre", EntryPoint = "rg_rtx_handle_get_subtitle", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr RtxHandleGetSubtitleNative(IntPtr handle, int entryIndex);

    // --- GXA ---

    [DllImport("rgpre", EntryPoint = "rg_gxa_frame_count", CallingConvention = CallingConvention.Cdecl)]
    private static extern int GxaFrameCountNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath);

    [DllImport("rgpre", EntryPoint = "rg_decode_gxa", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr DecodeGxaNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath,
        int frame);

    // --- Font ---

    [DllImport("rgpre", EntryPoint = "rg_convert_fnt_to_ttf", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ConvertFntToTtfNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filePath);

    // ========== Public API ==========

    // --- Scene data ---

    public static IntPtr ParseModelDataWorld(IntPtr worldHandle, string filePath) => ParseModelDataWorldNative(worldHandle, filePath);
    public static IntPtr ParseRobDataWorld(IntPtr worldHandle, string filePath) => ParseRobDataWorldNative(worldHandle, filePath);

    // --- World handles ---

    public static IntPtr OpenWorld(string assetsDir, int worldId) => OpenWorldNative(assetsDir, worldId);
    public static IntPtr OpenWorldExplicit(string assetsDir, string rgmPath, string wldPath, string palettePath)
        => OpenWorldExplicitNative(assetsDir, rgmPath, wldPath, palettePath);
    public static void CloseWorld(IntPtr worldHandle) => CloseWorldNative(worldHandle);
    public static int WorldCount(string assetsDir) => WorldCountNative(assetsDir);
    public static IntPtr GetWorldDescriptor(IntPtr worldHandle) => GetWorldDescriptorNative(worldHandle);
    public static IntPtr GetWorldTerrain(IntPtr worldHandle) => GetWorldTerrainNative(worldHandle);
    public static IntPtr GetWorldPlacements(IntPtr worldHandle) => GetWorldPlacementsNative(worldHandle);
    public static IntPtr GetWorldRgmRuntime(IntPtr worldHandle)
    {
        if (worldHandle == IntPtr.Zero || worldRgmRuntimeUnavailable)
            return IntPtr.Zero;

        try
        {
            return GetWorldRgmRuntimeNative(worldHandle);
        }
        catch (EntryPointNotFoundException)
        {
            worldRgmRuntimeUnavailable = true;
            UnityEngine.Debug.LogWarning(
                "[rgpre] The loaded native plugin does not export rg_get_world_rgm_runtime. " +
                "Continuing with legacy world loading; typed RGM metadata (walk maps, bounds, " +
                "collision volumes, lights, ropes and flats) will be unavailable. " +
                "Install a native rgpre build with RGRM v1 support, then restart Unity. " +
                "Updating the plugin files without restarting does not replace the loaded native library.");
            return IntPtr.Zero;
        }
    }
    public static IntPtr DecodeTextureWorld(IntPtr worldHandle, ushort textureId, byte imageId) => DecodeTextureWorldNative(worldHandle, textureId, imageId);
    public static IntPtr DecodeTextureAllFramesWorld(IntPtr worldHandle, ushort textureId, byte imageId) => DecodeTextureAllFramesWorldNative(worldHandle, textureId, imageId);
    public static int RgmSectionCountWorld(IntPtr worldHandle, string sectionTag) => RgmSectionCountWorldNative(worldHandle, sectionTag);
    public static IntPtr GetRgmSectionWorld(IntPtr worldHandle, string sectionTag, int sectionIndex = 0) => GetRgmSectionWorldNative(worldHandle, sectionTag, sectionIndex);

    // --- GLB export ---

    public static IntPtr ConvertModelFromPath(string filePath, string assetsDir) => ConvertModelFromPathNative(filePath, assetsDir);
    public static IntPtr ConvertModelFromPathWithPalette(string filePath, string assetsDir, string palettePath)
        => ConvertModelFromPathWithPaletteNative(filePath, assetsDir, palettePath);
    public static IntPtr ConvertRgmFromPath(string filePath, string assetsDir) => ConvertRgmFromPathNative(filePath, assetsDir);
    public static IntPtr ConvertWldFromPath(string filePath, string assetsDir) => ConvertWldFromPathNative(filePath, assetsDir);

    // --- Audio ---

    public static int SfxEffectCount(string filePath) => SfxEffectCountNative(filePath);
    public static IntPtr ConvertSfxToWav(string filePath, int effectIndex) => ConvertSfxToWavNative(filePath, effectIndex);
    public static IntPtr OpenRtx(string filePath) => OpenRtxNative(filePath);
    public static void CloseRtx(IntPtr handle) => CloseRtxNative(handle);
    public static int RtxHandleEntryCount(IntPtr handle) => RtxHandleEntryCountNative(handle);
    public static int RtxHandleEntryTag(IntPtr handle, int entryIndex) => RtxHandleEntryTagNative(handle, entryIndex);
    public static IntPtr RtxHandleConvertEntryToWav(IntPtr handle, int entryIndex) => RtxHandleConvertEntryToWavNative(handle, entryIndex);
    public static IntPtr RtxHandleGetSubtitle(IntPtr handle, int entryIndex) => RtxHandleGetSubtitleNative(handle, entryIndex);

    // --- GXA ---

    public static int GxaFrameCount(string filePath) => GxaFrameCountNative(filePath);
    public static IntPtr DecodeGxa(string filePath, int frame) => DecodeGxaNative(filePath, frame);

    // --- Font ---

    public static IntPtr ConvertFntToTtf(string filePath) => ConvertFntToTtfNative(filePath);

    // ========== Utilities ==========

    public static byte[] ExtractBytesAndFree(IntPtr bufferPtr)
    {
        if (bufferPtr == IntPtr.Zero)
            return Array.Empty<byte>();

        ByteBuffer buffer = Marshal.PtrToStructure<ByteBuffer>(bufferPtr);
        byte[] managed = buffer.len > 0 ? new byte[buffer.len] : Array.Empty<byte>();
        if (buffer.len > 0 && buffer.ptr != IntPtr.Zero)
            Marshal.Copy(buffer.ptr, managed, 0, buffer.len);

        FreeBufferNative(bufferPtr);
        return managed;
    }

    public static NativeBuffer ReadBuffer(IntPtr bufferPtr)
    {
        if (bufferPtr == IntPtr.Zero)
        {
            return new NativeBuffer { data = IntPtr.Zero, len = 0, handle = IntPtr.Zero };
        }

        ByteBuffer buffer = Marshal.PtrToStructure<ByteBuffer>(bufferPtr);
        return new NativeBuffer { data = buffer.ptr, len = buffer.len, handle = bufferPtr };
    }

    public static void FreeBuffer(IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            FreeBufferNative(handle);
        }
    }

    public static string GetLastErrorMessage()
    {
        IntPtr errPtr = LastErrorNative();
        if (errPtr == IntPtr.Zero)
            return string.Empty;

        byte[] bytes = ExtractBytesAndFree(errPtr);
        return bytes.Length == 0 ? string.Empty : Encoding.UTF8.GetString(bytes);
    }

    // ========== Shared deserialization helpers ==========

    /// <summary>
    /// Validates that <paramref name="bytesNeeded"/> bytes can be read from <paramref name="ptr"/>
    /// without exceeding <paramref name="end"/>. Throws on failure.
    /// </summary>
    public static void EnsureReadable(IntPtr ptr, int bytesNeeded, IntPtr end, string label)
    {
        if (bytesNeeded < 0)
        {
            throw new System.InvalidOperationException($"Negative byte count for {label}: {bytesNeeded}.");
        }

        long current = ptr.ToInt64();
        long final_ = end.ToInt64();
        if (current < 0 || final_ < current || current + bytesNeeded > final_)
        {
            throw new System.InvalidOperationException($"Unexpected end of data while reading {label}.");
        }
    }
}
