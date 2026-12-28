using System.Collections.Generic;

public class RgmData
{
    public enum ObjectType
    {
        object_unknown = 0,
        object_3d = 1,
        object_audio = 2,
        object_flat = 3,
        object_lightobject = 4,
        object_sound = 5,
        object_light = 6,
    }

    public struct RGMRAHDItem
    {
        public int index;
        public int unknown1;
        public string scriptName;
        public int MPOBCount;
        public int unknown2;
        public int RANMLength;
        public int RANMOffset;
        public int RAATOffset;
        public int RAANCount;
        public int RAANLength;
        public int RAANOffset;
        public int RAGRMaxGroup;
        public int RAGROffset;
        public int unknown3;
        public int unknown4;
        public int unknown5;
        public int RASBCount;
        public int RASBLength;
        public int RASBOffset;
        public int RASCLength;
        public int RASCOffset;
        public int RASCThreadStart;
        public int RAHKLength;
        public int RAHKOffset;
        public int RALCCount;
        public int RALCLength;
        public int RALCOffset;
        public int RAEXLength;
        public int RAEXOffset;
        public int RAVACount;
        public int RAVALength;
        public int RAVAOffset;
        public int unknown6;
        public int frameCount;
        public int MPSZNormalId;
        public int MPSZCombatId;
        public int MPSZDeadId;
        public short unknown7;
        public short unknown8;
        public short unknown9;
        public short textureId;
        public int RAVCOffset;
        public int RAVCCount;

        // The engine compares the full signed fields at RAHD offsets 0x2D and 0x85.
        public bool UsesStaticModel => RAANCount == 1 && RAGRMaxGroup == -1 && frameCount < 2;
    }

    public struct RGMMPOBItem
    {
        public uint id;
        public ObjectType type;
        public byte isActive;
        public string scriptName;
        public string modelName;
        public byte isStatic;
        public short unknown1;
        public int posX;
        public int posY;
        public int posZ;
        public int anglex;
        public int angley;
        public int anglez;
        public byte textureId;
        public byte imageId;
        public int intensity;
        public int radius;
        public short modelId;
        public short worldId;
        public int red;
        public int green;
        public int blue;
    }

    public struct RGMRAHDSection
    {
        public uint num_items;
        public uint defChecksum;
        public Dictionary<string, RGMRAHDItem> dict;
    }

    public struct RGMRALCItem
    {
        public int offsetX;
        public int offsetY;
        public int offsetZ;
    }

    public struct RGMRALCSection
    {
        public uint num_items;
        public List<RGMRALCItem> items;
    }

    public struct RGMRAANSection
    {
        public byte[] data;
    }

    public struct RGMRAGRSection
    {
        public byte[] data;
    }

    public struct RGMRASTSection
    {
        public char[] text;
    }

    public struct RGMRASBSection
    {
        public int[] offsets;
    }

    public struct RGMRAVASection
    {
        public int[] data;
    }

    public struct RGMRASCSection
    {
        public byte[] scripts;
    }

    public struct RGMRAATSection
    {
        public byte[] attributes;
    }

    public struct RGMRANMSection
    {
        public char[] data;
    }

    public struct RGMRAVCItem
    {
        public sbyte offsetX;
        public sbyte offsetY;
        public sbyte offsetZ;
        public ushort vertex;
        public uint radius;
    }

    public struct RGMRAVCSection
    {
        public uint num_items;
        public List<RGMRAVCItem> items;
    }

    public struct RGMRAHKSection
    {
        public byte[] data;
    }

    public struct RGMRAEXItem
    {
        public short grip0;
        public short grip1;
        public short scabbard0;
        public short scabbard1;
        public short unknown0;
        public short textureId;
        public short vVertex;
        public short vSize;
        public short tauntId;
        public short unknown1;
        public short unknown2;
        public short unknown3;
        public short rangeMin;
        public short rangeIdeal;
        public short rangeMax;
    }

    public struct RGMRAEXSection
    {
        public uint num_items;
        public List<RGMRAEXItem> items;
    }

    public struct RGMMPOBSection
    {
        public uint num_items;
        public List<RGMMPOBItem> items;
    }

    public struct RGMMPSZItem
    {
        public byte flags;
        public int sizeX;
        public int sizeY;
        public int sizeZ;
        public int posX;
        public int posY;
        public int posZ;
        public int pSizeX;
        public int pSizeY;
        public int pSizeZ;
        public int mSizeX;
        public int mSizeY;
        public int mSizeZ;
    }

    public struct RGMMPSZSection
    {
        public uint num_items;
        public List<RGMMPSZItem> items;
    }

    public struct RGMMPMKItem
    {
        public int posX;
        public int posY;
        public int posZ;
    }

    public struct RGMMPMKSection
    {
        public uint num_items;
        public List<RGMMPMKItem> items;
    }

    public struct RGMWalkRoute
    {
        public ushort targetNodeId;
        public ushort cost;
    }

    public class RGMWalkNode
    {
        public ushort posX;
        public short posY;
        public ushort posZ;
        public byte reserved;
        public List<RGMWalkRoute> routes;
    }

    public struct RGMWalkMap
    {
        public uint id;
        public int posX;
        public int posY;
        public int posZ;
        public uint radius;
        public List<RGMWalkNode> nodes;
    }

    public struct RGMLocalLight
    {
        public uint link;
        public uint worldId;
        public int posX, posY, posZ;
        public short radius;
        public short field16;
        public short red, green, blue;
        public byte field1e;
        public byte active;
        public byte[] field20;
        public byte[] field26;
    }

    public struct RGMRope
    {
        public uint id;
        public int posX, posY, posZ;
        public int angleY;
        public int ropeType;
        public int swing;
        public int speed;
        public short length;
        public byte unknown0;
        public string staticModel;
        public string ropeModel;
        public int[] unknown1;
    }

    public struct RGMFlat
    {
        public uint id;
        public int posX, posY, posZ;
        public ushort textureId;
        public byte imageId;
    }

    public struct RGMRAFSItem
    {
        public byte flags;
        public ushort animationGroup;
        public short centerX, centerY, centerZ;
        public short radius;
    }

    public RGMRAHDSection RAHD;
    public RGMRASTSection RAST;
    public RGMRASBSection RASB;
    public RGMRAVASection RAVA;
    public RGMRASCSection RASC;
    public RGMRAHKSection RAHK;
    public RGMRALCSection RALC;
    public RGMRAEXSection RAEX;
    public RGMRAATSection RAAT;
    public RGMRAANSection RAAN;
    public RGMRAGRSection RAGR;
    public RGMRANMSection RANM;
    public RGMRAVCSection RAVC;
    public RGMMPOBSection MPOB;
    public RGMMPMKSection MPMK;
    public RGMMPSZSection MPSZ;
    public List<RGMWalkMap> WDNM;
    public List<RGMLocalLight> MPSL;
    public List<RGMRope> MPRP;
    public List<RGMFlat> MPSF;
    public List<RGMRAFSItem> RAFS;
    public long fileSize;

    public RgmData()
    {
        RAHD.dict = new Dictionary<string, RGMRAHDItem>();
        RAAT.attributes = new byte[0];
        RAST.text = new char[0];
        RASB.offsets = new int[0];
        RAVA.data = new int[0];
        RASC.scripts = new byte[0];
        RAHK.data = new byte[0];
        RAEX.items = new List<RGMRAEXItem>();
        RAAN.data = new byte[0];
        RAGR.data = new byte[0];
        RANM.data = new char[0];
        RAVC.items = new List<RGMRAVCItem>();
        RALC.items = new List<RGMRALCItem>();
        MPOB.items = new List<RGMMPOBItem>();
        MPMK.items = new List<RGMMPMKItem>();
        MPSZ.items = new List<RGMMPSZItem>();
        WDNM = new List<RGMWalkMap>();
        MPSL = new List<RGMLocalLight>();
        MPRP = new List<RGMRope>();
        MPSF = new List<RGMFlat>();
        RAFS = new List<RGMRAFSItem>();
    }
}
