using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

internal static class RgmRuntimeDeserializer
{
    private const int RgrmMagic = 0x4D524752; // "RGRM"

    private static T Read<T>(ref IntPtr ptr, IntPtr end, string name) where T : struct
    {
        int size = Marshal.SizeOf<T>();
        RgpreBindings.EnsureReadable(ptr, size, end, name);
        T value = Marshal.PtrToStructure<T>(ptr);
        ptr += size;
        return value;
    }

    private static List<T> ReadList<T>(ref IntPtr ptr, IntPtr end, uint count, string name) where T : struct
    {
        int capacity = checked((int)count);
        var values = new List<T>(capacity);
        for (int i = 0; i < capacity; i++)
            values.Add(Read<T>(ref ptr, end, name));
        return values;
    }

    private static string ReadFixedString(byte[] raw)
    {
        if (raw == null) return string.Empty;
        int end = Array.IndexOf(raw, (byte)0);
        if (end < 0) end = raw.Length;
        return Encoding.ASCII.GetString(raw, 0, end);
    }

    internal static void Populate(IntPtr bufferHandle, RgmData map)
    {
        if (bufferHandle == IntPtr.Zero) return;

        RgpreBindings.NativeBuffer buffer = RgpreBindings.ReadBuffer(bufferHandle);
        try
        {
            IntPtr ptr = buffer.data;
            IntPtr end = buffer.data + buffer.len;
            var header = Read<RgpreBindings.RgrmHeader>(ref ptr, end, "RGRM header");
            if (header.magic != RgrmMagic)
                throw new InvalidOperationException("Invalid RGRM magic");
            if (header.version != 1)
                throw new InvalidOperationException("Unsupported RGRM version: " + header.version);

            var sourceMaps = ReadList<RgpreBindings.RgrmWalkMap>(ref ptr, end, header.walkMapCount, "RGRM walk map");
            var sourceNodes = ReadList<RgpreBindings.RgrmWalkNode>(ref ptr, end, header.walkNodeCount, "RGRM walk node");
            var sourceRoutes = ReadList<RgpreBindings.RgrmRoute>(ref ptr, end, header.routeCount, "RGRM route");
            var sourceRavc = ReadList<RgpreBindings.RgrmRavc>(ref ptr, end, header.ravcCount, "RGRM RAVC");
            var sourceMpsz = ReadList<RgpreBindings.RgrmMpsz>(ref ptr, end, header.mpszCount, "RGRM MPSZ");
            var sourceRaex = ReadList<RgpreBindings.RgrmRaex>(ref ptr, end, header.raexCount, "RGRM RAEX");
            var sourceLights = ReadList<RgpreBindings.RgrmLocalLight>(ref ptr, end, header.localLightCount, "RGRM local light");
            var sourceRopes = ReadList<RgpreBindings.RgrmRope>(ref ptr, end, header.ropeCount, "RGRM rope");
            var sourceFlats = ReadList<RgpreBindings.RgrmFlat>(ref ptr, end, header.flatCount, "RGRM flat");
            var sourceRafs = ReadList<RgpreBindings.RgrmRafs>(ref ptr, end, header.rafsCount, "RGRM RAFS");

            map.WDNM.Clear();
            foreach (var sourceMap in sourceMaps)
            {
                int nodeStart = checked((int)sourceMap.nodeStart);
                int nodeCount = checked((int)sourceMap.nodeCount);
                if (nodeStart < 0 || nodeCount < 0 || nodeStart + nodeCount > sourceNodes.Count)
                    throw new InvalidOperationException("RGRM walk-map node range is invalid");

                var nodes = new List<RgmData.RGMWalkNode>(nodeCount);
                for (int nodeIndex = nodeStart; nodeIndex < nodeStart + nodeCount; nodeIndex++)
                {
                    var sourceNode = sourceNodes[nodeIndex];
                    int routeStart = checked((int)sourceNode.routeStart);
                    int routeCount = checked((int)sourceNode.routeCount);
                    if (routeStart < 0 || routeCount < 0 || routeStart + routeCount > sourceRoutes.Count)
                        throw new InvalidOperationException("RGRM walk-node route range is invalid");

                    var routes = new List<RgmData.RGMWalkRoute>(routeCount);
                    for (int routeIndex = routeStart; routeIndex < routeStart + routeCount; routeIndex++)
                    {
                        var sourceRoute = sourceRoutes[routeIndex];
                        routes.Add(new RgmData.RGMWalkRoute
                        {
                            targetNodeId = sourceRoute.targetNodeId,
                            cost = sourceRoute.cost,
                        });
                    }

                    nodes.Add(new RgmData.RGMWalkNode
                    {
                        posX = sourceNode.posX,
                        posY = sourceNode.posY,
                        posZ = sourceNode.posZ,
                        reserved = sourceNode.reserved,
                        routes = routes,
                    });
                }

                map.WDNM.Add(new RgmData.RGMWalkMap
                {
                    id = sourceMap.mapId,
                    posX = sourceMap.posX,
                    posY = sourceMap.posY,
                    posZ = sourceMap.posZ,
                    radius = sourceMap.radius,
                    nodes = nodes,
                });
            }

            map.RAVC.items.Clear();
            foreach (var value in sourceRavc)
            {
                map.RAVC.items.Add(new RgmData.RGMRAVCItem
                {
                    offsetX = value.offsetX,
                    offsetY = value.offsetY,
                    offsetZ = value.offsetZ,
                    vertex = value.vertex,
                    radius = value.radius,
                });
            }
            map.RAVC.num_items = (uint)map.RAVC.items.Count;

            map.MPSZ.items.Clear();
            foreach (var value in sourceMpsz)
            {
                map.MPSZ.items.Add(new RgmData.RGMMPSZItem
                {
                    flags = value.flags,
                    sizeX = value.totalX,
                    sizeY = value.totalY,
                    sizeZ = value.totalZ,
                    posX = value.centerX,
                    posY = value.centerY,
                    posZ = value.centerZ,
                    pSizeX = value.posX,
                    pSizeY = value.posY,
                    pSizeZ = value.posZ,
                    mSizeX = value.negX,
                    mSizeY = value.negY,
                    mSizeZ = value.negZ,
                });
            }
            map.MPSZ.num_items = (uint)map.MPSZ.items.Count;

            map.RAEX.items.Clear();
            foreach (var value in sourceRaex)
            {
                map.RAEX.items.Add(new RgmData.RGMRAEXItem
                {
                    grip0 = value.grip0,
                    grip1 = value.grip1,
                    scabbard0 = value.scabbard0,
                    scabbard1 = value.scabbard1,
                    unknown0 = value.unknown08,
                    textureId = value.textureId,
                    vVertex = value.vVertex,
                    vSize = value.vSize,
                    tauntId = value.tauntId,
                    unknown1 = value.unknown12,
                    unknown2 = value.unknown14,
                    unknown3 = value.unknown16,
                    rangeMin = value.rangeMin,
                    rangeIdeal = value.rangeIdeal,
                    rangeMax = value.rangeMax,
                });
            }
            map.RAEX.num_items = (uint)map.RAEX.items.Count;

            map.MPSL.Clear();
            foreach (var value in sourceLights)
            {
                map.MPSL.Add(new RgmData.RGMLocalLight
                {
                    link = value.link,
                    worldId = value.worldId,
                    posX = value.posX,
                    posY = value.posY,
                    posZ = value.posZ,
                    radius = value.radius,
                    field16 = value.field16,
                    red = value.red,
                    green = value.green,
                    blue = value.blue,
                    field1e = value.field1e,
                    active = value.active,
                    field20 = value.field20,
                    field26 = value.field26,
                });
            }

            map.MPRP.Clear();
            foreach (var value in sourceRopes)
            {
                map.MPRP.Add(new RgmData.RGMRope
                {
                    id = value.id,
                    posX = value.posX,
                    posY = value.posY,
                    posZ = value.posZ,
                    angleY = value.angleY,
                    ropeType = value.ropeType,
                    swing = value.swing,
                    speed = value.speed,
                    length = value.length,
                    unknown0 = value.unknown0,
                    staticModel = ReadFixedString(value.staticModel),
                    ropeModel = ReadFixedString(value.ropeModel),
                    unknown1 = value.unknown1,
                });
            }

            map.MPSF.Clear();
            foreach (var value in sourceFlats)
            {
                map.MPSF.Add(new RgmData.RGMFlat
                {
                    id = value.id,
                    posX = value.posX,
                    posY = value.posY,
                    posZ = value.posZ,
                    textureId = value.textureId,
                    imageId = value.imageId,
                });
            }

            map.RAFS.Clear();
            foreach (var value in sourceRafs)
            {
                map.RAFS.Add(new RgmData.RGMRAFSItem
                {
                    flags = value.flags,
                    animationGroup = value.animationGroup,
                    centerX = value.centerX,
                    centerY = value.centerY,
                    centerZ = value.centerZ,
                    radius = value.radius,
                });
            }
        }
        finally
        {
            RgpreBindings.FreeBuffer(buffer.handle);
        }
    }
}
