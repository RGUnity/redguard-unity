using System;
using NUnit.Framework;
using UnityEngine;

public class ScriptedLightTests
{
    [Test]
    public void ReenablingLightReusesTheChildAndPreservesItsOffset()
    {
        var obj = new GameObject("Light owner");
        try
        {
            var actor = obj.AddComponent<RGScriptedObject>();
            GC.SuppressFinalize(actor); // This actor never enters the global object store.
            actor.Light(0, false, new[] { 40, 3 });
            var light = obj.GetComponentInChildren<Light>();
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(2f, light.range);
            Assert.AreEqual(3f, light.intensity);
            Assert.AreEqual(0, light.cullingMask & LayerMask.GetMask("Terrain"));

            actor.LightOffset(0, false, new[] { 5120, 0, 0 });
            actor.LightOff(0, false, Array.Empty<int>());
            Assert.IsFalse(light.enabled);
            actor.Light(0, false, new[] { 60, 4 });

            Assert.AreEqual(1, obj.GetComponentsInChildren<Light>(true).Length);
            Assert.IsTrue(light.enabled);
            Assert.AreEqual(Vector3.right, light.transform.localPosition);
            Assert.AreEqual(3f, light.range);
            Assert.AreEqual(4f, light.intensity);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
