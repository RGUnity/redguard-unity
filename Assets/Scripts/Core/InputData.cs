using System;
using UnityEngine;

[Serializable]
public struct InputData
{
    // Public game input variables
    public Vector2 move;
    public bool moveModifier;
    public bool use;
    public bool jump;
    public bool toggleInventory;
    public bool toggleMap;
    public bool quickSave;
    public bool quickLoad;
    public bool togglePauseMenu;
    public bool dropDown;
    public bool climbUp;

    public bool moveForward;
    public bool moveBackward;
    public bool stepLeft;
    public bool stepRight;
    public bool turnLeft;
    public bool turnRight;

    public bool activate;
}
