using System;
using System.Collections.Generic;
using UnityEngine;

public class RGPathfinding
{
    // TODO: this is duplicated from RGObjectStore, move it here permanently
    // pathfinding node stuff
    public class Route
    {
        public uint target;
        public uint cost;

        public Route(uint target, uint cost)
        {
            this.target = target;
            this.cost = cost;
        }
    }

    public class Node
    {
        public Vector3 position;
        public List<Route> routes;

        public Node()
        {
            routes = new List<Route>();
        }
        public void AddRoute(uint target, uint cost)
        {
            routes.Add(new Route(target,cost));
        }
    }

    public class NodeMap
    {
        public Vector3 position;
        public uint radius;
        public Node[] nodes;

        public NodeMap(Vector3 position, uint radius, int nodeCount)
        {
            this.position = position;
            this.radius = radius;

            nodes = new Node[nodeCount];
            for(int i=0;i<nodeCount;i++)
                nodes[i] = new Node();
        }
    }

    // pathfinding stuff
    public static List<NodeMap> nodeMapList;

    public static void AddNodeMap(NodeMap nodeMap)
    {
        if(nodeMapList == null)
            nodeMapList = new List<NodeMap>();

        nodeMapList.Add(nodeMap);
    }

// outline:
// SECOND ATTEMPT:
// make array of all nodes in map with cost = INTMAX, prev = NULL
// make list of unvisited node IDs, put in start node with cost 0
//
// while unvisited nodes >= 0:
//      cur = first unvisited
//      for route nodes:
//          if arr[target].cost > cur.cost+route cost
//              arr[target].cost = cur.cost+route cost
//              arr[target].prev = cur
//  
// output: list of nodes to follow from start to end
        public class NodeItem
        {
            public uint previous;
            public uint cost;

            public NodeItem()
            {
                cost = 0xFFFFFF;
            }
        }


    public static void PathFind(int nodeMapId, uint start, uint end)
    {
        NodeMap nodeMap = nodeMapList[nodeMapId];
        NodeItem[] nodeItemList = new NodeItem[nodeMap.nodes.Length];
        for(int i=0;i<nodeMap.nodes.Length;i++)
        {
            nodeItemList[i] = new NodeItem();
        }
        Queue<uint> workQueue= new Queue<uint>();
        workQueue.Enqueue(start);
        nodeItemList[start].cost = 0;

        while(workQueue.Count > 0)
        {
            uint currentNodeId = workQueue.Dequeue();
            Node currentNode = nodeMap.nodes[currentNodeId];
            for(int i=0;i<currentNode.routes.Count;i++)
            {
                uint cost = nodeItemList[currentNodeId].cost + currentNode.routes[i].cost;
                uint oldcost = nodeItemList[currentNode.routes[i].target].cost;

                if(oldcost > cost)
                {
                    nodeItemList[currentNode.routes[i].target].cost = cost;
                    nodeItemList[currentNode.routes[i].target].previous = currentNodeId;

                    workQueue.Enqueue(currentNode.routes[i].target);
                }
            }
        }

        List<Node> path = new List<Node>();
        uint walkbackNodeId = end;

        while(walkbackNodeId!= start)
        {
            Debug.LogError($"PATHNODE {walkbackNodeId:D3}");
            path.Add(nodeMap.nodes[walkbackNodeId]);
            walkbackNodeId = nodeItemList[walkbackNodeId].previous;
        }
        path.Add(nodeMap.nodes[start]);
        Debug.LogError($"PATHNODE {start:D3}");
        for(int i=0;i<path.Count-1;i++)
        {
            Debug.DrawLine(path[i].position, path[i+1].position, Color.lawnGreen,0xFFFFFFFF);
        }
    }

}
