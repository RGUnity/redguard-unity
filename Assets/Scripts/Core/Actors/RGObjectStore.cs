using System;
using System.Collections.Generic;
using UnityEngine;

public class RGObjectStore: MonoBehaviour
{
    public class MasterSlavesStruct
    {
        public RGScriptedObject master;
        public List<RGScriptedObject> slaves;
        public MasterSlavesStruct()
        {
            master = null;
            slaves = new List<RGScriptedObject>();
        }
        public void AddMaster(RGScriptedObject o)
        {
            master = o;
            for(int i=0;i<slaves.Count;i++)
            {
                slaves[i].FamilySetParent(master);
            }
        }
        public void AddSlave(RGScriptedObject o)
        {
            slaves.Add(o);
            Debug.Log($"FAMILY: adding slave {o.scriptName}");
            if(master != null)
            {
                Debug.Log($"FAMILY: {o.scriptName}: master NOT NULL");
                for(int i=0;i<slaves.Count;i++)
                {
                    Debug.Log($"FAMILY: {o.scriptName}: setting parent for {i}:{slaves[i].scriptName}");
                    slaves[i].FamilySetParent(master);
                }
            }

        }

    }
    // level objects
    public static Dictionary<uint, RGScriptedObject> scriptedObjects;
    public static List<Vector3> mapMarkerList;

    // named objects
    public static Dictionary<string , RGScriptedObject> namedScriptedObjects;
    // special objects
    static RGScriptedObject player;
    static RGScriptedObject camera;
    static PlayerInventory playerInventory;

    static GameObject playerRootObject;
    // TODO: camera belongs here
    // groups
    public static Dictionary<uint, List<RGScriptedObject>> scriptedGroups;
    // master/slaves
    public static Dictionary<uint, MasterSlavesStruct> scriptedSlaves;
    // dialog timer
    static long dialogEndTime;

    // ACTIVATE checker so we only get 1 ACTIVATE call active at a time
    static bool activateActive;

    public static void Clear()
    {
        // TODO: clear these decently
        if(scriptedObjects != null)
            scriptedObjects = new Dictionary<uint, RGScriptedObject>();
        if(namedScriptedObjects != null)
            namedScriptedObjects = new Dictionary<string, RGScriptedObject>();
        if(scriptedGroups != null)
            scriptedGroups = new Dictionary<uint, List<RGScriptedObject>>();
        if(scriptedSlaves != null)
            scriptedSlaves = new Dictionary<uint, MasterSlavesStruct>();
        if(mapMarkerList != null)
            mapMarkerList = new List<Vector3>();

//        player = new RGScriptedObject();
//        UnityEngine.Object.Destroy(playerRootObject);
 
    }

    public static int DoObjectTask(uint objectId, string subjectName, int taskId, bool isMultiTask, int[] parameters)
    {
        RGScriptedObject subject = null;
        if(subjectName == "object_me")
        {
            subject = scriptedObjects[objectId];
        }
        else if(subjectName == "object_player")
        {
            subject = GetPlayer();
        }
        else if(subjectName == "object_camera")
        {
            subject = GetCamera();
        }
        else
        {
            subject = namedScriptedObjects[subjectName];
        }
        return subject.functions[taskId](objectId, isMultiTask, parameters);
    }
// level objects
    public static void AddObject(uint id, string objectName, RGScriptedObject o)
    {
        Debug.Log($"Adding item {id} with name {objectName}");
        if(scriptedObjects == null)
            scriptedObjects = new Dictionary<uint, RGScriptedObject>();
        scriptedObjects[id] = o;

        if(objectName != null)
        {
            if(namedScriptedObjects == null)
                namedScriptedObjects = new Dictionary<string, RGScriptedObject>();
            namedScriptedObjects[objectName] = o;
        }
    }
    public static void RemoveObject(uint id, string objectName)
    {
        Debug.Log($"Removing item {id} with name {objectName}");
        scriptedObjects.Remove(id);
        if(objectName != null)
        {
            namedScriptedObjects.Remove(objectName);
        }
    }

    public static void AddMapMarker(Vector3 position)
    {
        if(mapMarkerList == null)
            mapMarkerList = new List<Vector3>();

        mapMarkerList.Add(position);
    }


// special objects
    internal static void AddPlayer(ModelLoader loader, RgmData.RGMMPOBItem cyrus_data)
    {
        GameObject[] playerObjects = GameObject.FindGameObjectsWithTag("PlayerObject");
        player = playerObjects[0].GetComponent<RGScriptedObject>();
        if(player == null)
            player = playerObjects[0].AddComponent<RGScriptedObject>();
        player.Initialize(cyrus_data, loader);
        // player height is configured in the prefab, do not set it here
        player.transform.localPosition = new Vector3(0,2.1f,0);
        player.transform.localRotation = Quaternion.identity;
        // player.GetComponent<MeshCollider>().convex = true;
        GameObject.Destroy(player.GetComponent<MeshCollider>());

        GameObject[] playerRootObjects = GameObject.FindGameObjectsWithTag("Player");
        playerRootObject = playerRootObjects[0];
        playerInventory = new PlayerInventory();

    }
    public static RGScriptedObject GetPlayer()
    {
        if (player == null)
        {
            GameObject[] playerObjects = GameObject.FindGameObjectsWithTag("PlayerObject");
            if (playerObjects != null && playerObjects.Length > 0)
            {
                player = playerObjects[0].GetComponent<RGScriptedObject>();
            }
        }
        return player;
    }
    public static GameObject GetPlayerObject()
    {
        if (playerRootObject == null)
        {
            GameObject[] playerRootObjects = GameObject.FindGameObjectsWithTag("Player");
            if (playerRootObjects != null && playerRootObjects.Length > 0)
            {
                playerRootObject = playerRootObjects[0];
            }
        }
        return playerRootObject;
    }
    public static PlayerMain GetPlayerMain()
    {
        return playerRootObject.GetComponent<PlayerMain>();
    }
    public static PlayerInventory GetInventory()
    {
        return playerInventory;
    }

    public static void SetCamera(RGScriptedObject newCamera)
    {
        camera = newCamera;
    }
    public static RGScriptedObject GetCamera()
    {
        return camera;
    }


// groups
    public static void AddToGroup(uint groupId, RGScriptedObject o)
    {
        if(scriptedGroups == null)
            scriptedGroups = new Dictionary<uint, List<RGScriptedObject>>();

        Debug.Log($"FAMILY: added to group {groupId}");
        if( groupId!= 0)
        {
            List<RGScriptedObject> groupMembers;
            if(scriptedGroups.TryGetValue(groupId, out groupMembers))
            {
                groupMembers.Add(o);
            }
            else
            {
                scriptedGroups.Add(groupId, new List<RGScriptedObject>());
                scriptedGroups[groupId].Add(o);
            }
        }
    }
    public static bool DoGroupSync(uint groupId, uint sync_point)
    {
        for(int i=0;i<scriptedGroups[groupId].Count;i++)
        {
            if(!scriptedGroups[groupId][i].IsSyncPointSet(sync_point))
            {
                return false;
            }
        }
        // none out of sync, set to 0
        for(int i=0;i<scriptedGroups[groupId].Count;i++)
        {
            scriptedGroups[groupId][i].clearSyncPoint();
        }
        return true;
    }
// master/slaves
    public static void AddMaster(uint masterId, RGScriptedObject o)
    {
        if(scriptedSlaves == null)
            scriptedSlaves = new Dictionary<uint, MasterSlavesStruct>();
        if(masterId != 0)
        {
            MasterSlavesStruct masterSlaves;
            if(scriptedSlaves.TryGetValue(masterId, out masterSlaves))
            {
                masterSlaves.AddMaster(o);
                Debug.Log($"added master {o.scriptName} to existing master {masterId}");
            }
            else
            {
                masterSlaves = new MasterSlavesStruct();
                masterSlaves.AddMaster(o);
                scriptedSlaves.Add(masterId, masterSlaves);
                Debug.Log($"added master {o.scriptName} to new master {masterId}");
            }
        }
    }

    public static void AddSlave(uint slaveId, RGScriptedObject o)
    {
        if(scriptedSlaves == null)
            scriptedSlaves = new Dictionary<uint, MasterSlavesStruct>();
        if(slaveId != 0)
        {
            MasterSlavesStruct masterSlaves;
            if(scriptedSlaves.TryGetValue(slaveId, out masterSlaves))
            {
                masterSlaves.AddSlave(o);
                Debug.Log($"added slave {o.scriptName} to existing master {slaveId}");
            }
            else
            {
                masterSlaves = new MasterSlavesStruct();
                masterSlaves.AddSlave(o);
                scriptedSlaves.Add(slaveId, masterSlaves);
                Debug.Log($"added slave {o.scriptName} to new master {slaveId}");
            }
        }
    }
    public static void SetDialogTimer(float duration)
    {
        dialogEndTime = DateTimeOffset.Now.ToUnixTimeSeconds()+(long)(duration);
    }
    public static bool IsDialogDone()
    {
        return DateTimeOffset.Now.ToUnixTimeSeconds()>dialogEndTime;
    }

    public static void setActivateCalled()
    {
        activateActive = true;
    }
    public static bool isActivateCalled()
    {
        return activateActive;
    }
    // called after all other updates
    void LateUpdate()
    {
        activateActive = false;
    }
}

// player inventory
public class PlayerInventory
{
    int activeItem;
    int[] items;

    public PlayerInventory(int itemCount=86)
    {
        activeItem = -1;
        items = new int[itemCount];
        // TODO: set starting items from game data source
    }
    public int HaveItem(int id)
    {
        if(items[id] > 0)
            return 1;
        return 0;
    }
    public void AddItem(int id, int amount)
    {
        items[id] += amount;
    }
    public int ActiveItem()
    {
        return activeItem;
    }
    public void SelectItem(int id)
    {
        activeItem = id;
    }
    public void DropItem(int id, int amount)
    {
        items[id] -= amount;
    }
    public void DropAllItems()
    {
        for(int i=0;i<items.Length;i++)
            items[i] = 0;
    }
    public void UseItem(int id)
    {
        // TODO: this
    }
}
