using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class RgmNavigationGraph
{
    private readonly List<RgmData.RGMWalkMap> maps;

    internal RgmNavigationGraph(List<RgmData.RGMWalkMap> maps)
    {
        this.maps = maps ?? new List<RgmData.RGMWalkMap>();
    }

    internal bool TryFindNearest(Vector3 position, out int mapIndex, out int nodeIndex)
    {
        Vector3Int query = RedguardSceneTransform.InverseMarkerPosition(position);
        long bestDistance = 4096;
        mapIndex = -1;
        nodeIndex = -1;

        for (int currentMap = maps.Count - 1; currentMap >= 0; currentMap--)
        {
            List<RgmData.RGMWalkNode> nodes = maps[currentMap].nodes;
            if (nodes == null) continue;
            for (int currentNode = 0; currentNode < nodes.Count; currentNode++)
            {
                RgmData.RGMWalkNode node = nodes[currentNode];
                long distance = Math.Abs((long)query.x - node.posX)
                    + Math.Abs((long)query.y - node.posY)
                    + Math.Abs((long)query.z - node.posZ);
                if (distance >= bestDistance) continue;

                bestDistance = distance;
                mapIndex = currentMap;
                nodeIndex = currentNode;
                if (distance < 12) return true;
            }
        }

        return nodeIndex >= 0;
    }

    internal Queue<Vector3> BuildPath(Vector3 start, Vector3 target)
    {
        var result = new Queue<Vector3>();
        if (!TryFindNearest(start, out int startMap, out int startNode)
            || !TryFindNearest(target, out int targetMap, out int targetNode)
            || startMap != targetMap)
        {
            result.Enqueue(target);
            return result;
        }

        List<RgmData.RGMWalkNode> nodes = maps[startMap].nodes;
        int count = nodes.Count;
        var distance = new long[count];
        var previous = new int[count];
        var visited = new bool[count];
        for (int i = 0; i < count; i++)
        {
            distance[i] = long.MaxValue;
            previous[i] = -1;
        }
        distance[startNode] = 0;

        for (int step = 0; step < count; step++)
        {
            int current = -1;
            long currentDistance = long.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (!visited[i] && distance[i] < currentDistance)
                {
                    current = i;
                    currentDistance = distance[i];
                }
            }
            if (current < 0 || current == targetNode) break;
            visited[current] = true;

            List<RgmData.RGMWalkRoute> routes = nodes[current].routes;
            if (routes == null) continue;
            foreach (var route in routes)
            {
                int next = route.targetNodeId;
                if (next >= count || visited[next]) continue;
                long candidate = currentDistance + route.cost;
                if (candidate >= distance[next]) continue;
                distance[next] = candidate;
                previous[next] = current;
            }
        }

        if (startNode != targetNode && previous[targetNode] < 0)
        {
            result.Enqueue(target);
            return result;
        }

        var path = new List<int>();
        for (int node = targetNode; node >= 0 && node != startNode; node = previous[node])
            path.Add(node);
        path.Reverse();
        Vector3 lastWaypoint = start;
        foreach (int nodeIndex in path)
        {
            RgmData.RGMWalkNode node = nodes[nodeIndex];
            lastWaypoint = RedguardSceneTransform.ConvertMarkerPosition(node.posX, node.posY, node.posZ);
            result.Enqueue(lastWaypoint);
        }
        if (result.Count == 0 || (lastWaypoint - target).sqrMagnitude > 0.000001f)
            result.Enqueue(target);
        return result;
    }

    internal bool TryReserve(int mapIndex, int nodeIndex, uint actorId)
    {
        if (!TryGetNode(mapIndex, nodeIndex, out RgmData.RGMWalkNode node)) return false;
        byte owner = (byte)actorId;
        if (node.reserved != 0 && node.reserved != owner) return false;
        node.reserved = owner;
        return true;
    }

    internal void Release(int mapIndex, int nodeIndex, uint actorId)
    {
        if (!TryGetNode(mapIndex, nodeIndex, out RgmData.RGMWalkNode node)) return;
        if (node.reserved == (byte)actorId) node.reserved = 0;
    }

    private bool TryGetNode(int mapIndex, int nodeIndex, out RgmData.RGMWalkNode node)
    {
        node = null;
        if (mapIndex < 0 || mapIndex >= maps.Count) return false;
        List<RgmData.RGMWalkNode> nodes = maps[mapIndex].nodes;
        if (nodes == null || nodeIndex < 0 || nodeIndex >= nodes.Count) return false;
        node = nodes[nodeIndex];
        return true;
    }
}
