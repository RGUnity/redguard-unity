using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
[Serializable]
public class InventoryData
{
    //public InventoryObject activeObject = new();
    //public Dictionary<string, InventoryObject> objects = new();

    // Or just a direct dictionary?
    [SerializeField] public string activeObject;
    [SerializeField] public Dictionary<string, int> objects = new();
}
