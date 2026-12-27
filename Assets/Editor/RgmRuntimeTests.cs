using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine;

public class RgmRuntimeTests
{
    [Test]
    public void RgrmAbiSizesMatchNativeLayout()
    {
        Assert.AreEqual(48, Marshal.SizeOf<RgpreBindings.RgrmHeader>());
        Assert.AreEqual(28, Marshal.SizeOf<RgpreBindings.RgrmWalkMap>());
        Assert.AreEqual(20, Marshal.SizeOf<RgpreBindings.RgrmWalkNode>());
        Assert.AreEqual(4, Marshal.SizeOf<RgpreBindings.RgrmRoute>());
        Assert.AreEqual(12, Marshal.SizeOf<RgpreBindings.RgrmRavc>());
        Assert.AreEqual(52, Marshal.SizeOf<RgpreBindings.RgrmMpsz>());
        Assert.AreEqual(30, Marshal.SizeOf<RgpreBindings.RgrmRaex>());
        Assert.AreEqual(44, Marshal.SizeOf<RgpreBindings.RgrmLocalLight>());
        Assert.AreEqual(96, Marshal.SizeOf<RgpreBindings.RgrmRope>());
        Assert.AreEqual(20, Marshal.SizeOf<RgpreBindings.RgrmFlat>());
        Assert.AreEqual(12, Marshal.SizeOf<RgpreBindings.RgrmRafs>());
    }

    [Test]
    public void NavigationBuildsRouteThroughAuthoredNodes()
    {
        var first = new RgmData.RGMWalkNode
        {
            posX = 100,
            posY = 0,
            posZ = 100,
            routes = new List<RgmData.RGMWalkRoute>
            {
                new RgmData.RGMWalkRoute { targetNodeId = 1, cost = 7 },
            },
        };
        var second = new RgmData.RGMWalkNode
        {
            posX = 200,
            posY = 0,
            posZ = 100,
            routes = new List<RgmData.RGMWalkRoute>(),
        };
        var graph = new RgmNavigationGraph(new List<RgmData.RGMWalkMap>
        {
            new RgmData.RGMWalkMap
            {
                id = 0,
                nodes = new List<RgmData.RGMWalkNode> { first, second },
            },
        });

        Vector3 start = RedguardSceneTransform.ConvertMarkerPosition(100, 0, 100);
        Vector3 target = RedguardSceneTransform.ConvertMarkerPosition(200, 0, 100);
        Queue<Vector3> path = graph.BuildPath(start, target);

        Assert.AreEqual(1, path.Count);
        Assert.AreEqual(target, path.Dequeue());
    }
}
