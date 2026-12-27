using System;
using NUnit.Framework;

public class ScriptAttributeTests
{
    [TestCase(0, 512, 0)]
    [TestCase(1, 0, 15)]
    [TestCase(2, 256, 9)]
    public void AttributesComeFromTheHeaderOffset(int index, int offset, byte collide)
    {
        var map = new RgmData();
        map.RAAT.attributes = new byte[3 * 256];
        for (int i = 0; i < map.RAAT.attributes.Length; i++)
            map.RAAT.attributes[i] = (byte)(i * 17 + 3);
        map.RAAT.attributes[1] = 15;
        map.RAAT.attributes[257] = 9;
        map.RAAT.attributes[513] = 0;

        var header = new RgmData.RGMRAHDItem
        {
            index = index,
            scriptName = "ACTOR",
            RAATOffset = offset,
        };
        var script = new RGRGMScriptStore.RGMScript(index, header, map.RAST,
            map.RASB, map.RAVA, map.RASC, map.RAAT, map.RANM);

        Assert.AreEqual(collide, script.scriptAttributes[attr.collide]);
        var expected = new byte[256];
        Array.Copy(map.RAAT.attributes, offset, expected, 0, expected.Length);
        CollectionAssert.AreEqual(expected, script.scriptAttributes);

        script.scriptAttributes[attr.collide] = 42;
        Assert.AreEqual(collide, map.RAAT.attributes[offset + attr.collide]);
    }
}
