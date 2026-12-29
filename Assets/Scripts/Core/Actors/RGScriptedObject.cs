using System;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public class RGScriptedObject : MonoBehaviour
{
    public enum ScriptedObjectType
    {
        scriptedobject_static       = 0,
        scriptedobject_animated     = 1,
        scriptedobject_light        = 2,
        scriptedobject_sound        = 3,
        scriptedobject_flat         = 4,
    }
    public enum TaskType
    {
        task_idle,
        task_waitingtasks,
        task_waitingdialog,
        task_rotating,
        task_moving,
        task_moving_local,
        task_waiting,
        task_waiting_on_player,
        task_waiting_for_menu,
        task_syncing,
        task_walking,
        task_pathfinding,
        task_facing,
        task_animating,
    }
    // TODO: this is duplicated from runtime transform helper
	const float RGM_MPOB_SCALE = 1/5120.0f;
	const float RGM_SCENE_OFFSET_SCALE = 256.0f * RGM_MPOB_SCALE;

	static Vector3 SceneOffsetPosition(int x, int y, int z)
	{
		return RedguardSceneTransform.ConvertSceneOffset(x, y, z);
	}
	
	public string objectName;
	public uint objectId;
	public string scriptName;
	internal ModelCache Models { get; set; }

    Vector3 originalRotation;

    // used for animations: 3DC files might not have the same vertex count
    // so we're stuck with this
    int currentMesh;
    Mesh[] meshes;
    int[] meshFrameCount;

    public ScriptedObjectType type;

    Renderer modelRenderer;
    SkinnedMeshRenderer skinnedMeshRenderer => modelRenderer as SkinnedMeshRenderer;
    Light light;
    Collider collider;
    AudioSource audioSource;

	GameObject flat;

    public bool playerStanding;
    public RGScriptedObject offsetTarget;
    Vector3 offsetDelta;

    public byte[] attributes;

// animations
	public bool allowAnimation;
	public int animationFrameOffset;
    bool animSetDuringUpdate;
    public AnimData animations;
// scripting
    public bool DEBUGSCRIPTING=true;
	bool allowScripting;
	bool debugScripting;
    public ScriptData script;

    [SerializeField] public List<Vector3> locations;
// tasks
    public class TaskData
    {
        public TaskType type;
        public float timer;
        public float duration;
        // rotating
        public Quaternion rotationTarget;
        public Quaternion rotationStart;
        // moving
        public Vector3 positionTarget;
        public Vector3 positionStart;
        // moving_local
        public Vector3 direction;
        // waiting
        // waiting_on_player
        // waiting_for_menu,
            // nothing here ;)
        // syncing
        public uint syncPoint;
        // moving forward
        public float moveSpeed;
        // facing object
        public RGScriptedObject faceTarget;
        // animating
        public bool animationFinished;
        public Queue<(int animId, int startFrame)> animationQueue;
        public bool animAlwaysExitFcn()
        {
            return true;
        }
        public void animSetFinishedFcn()
        {
            animationFinished = true;
        }
        public TaskData()
        {
            type = TaskType.task_idle;
        }
        // if we are animating in a dialog, we want to wait for dialog too
        public bool dialog;
    }

    public TaskData mainTask = new TaskData();
    List<TaskData> multiTasks = new List<TaskData>();
    static int FUNC_CNT = 367;
    public Func<uint, bool, int[], int>[] functions;

    public RgmData.RGMRAHDItem RAHDData;
    public RgmData.RGMRAEXItem RAEXData;
    public RgmData.RGMMPSZItem? PrimaryBounds { get; private set; }
    public RgmData.RGMMPSZItem? CombatBounds { get; private set; }
    public RgmData.RGMMPSZItem? DeadBounds { get; private set; }
    public List<RgmData.RGMRAVCItem> CollisionVolumes { get; private set; }

    ~RGScriptedObject()
    {
         // remove this object from the object store to prevent leaks
         // Note that meshes will only get cleaned up after calling Resources.UnloadUnusedAssets
         RGObjectStore.RemoveObject(objectId, objectName);
    }

    private void EnablePointLight(int radius)
    {
        if (light == null)
        {
            var child = new GameObject("Light");
            child.transform.SetParent(transform, false);
            light = child.AddComponent<Light>();
            light.type = LightType.Point;
            light.cullingMask &= ~LayerMask.GetMask("Terrain");
        }

        light.enabled = true;
        light.range = radius * RedguardSceneTransform.SceneOffsetScale;
    }

    internal void InitializeModel(RgmData.RGMMPOBItem placement)
    {
        type = ScriptedObjectType.scriptedobject_static;
        animations = null;
        var animationsByScript = RGRGMAnimStore.Anims;
        if (RAHDData.RAANCount == 0 || animationsByScript == null ||
            !animationsByScript.TryGetValue(placement.scriptName, out var actor) || actor.RAANItems.Count == 0)
        {
            string modelName = string.IsNullOrEmpty(placement.modelName) ? placement.scriptName : placement.modelName;
            LoadStaticModel(modelName);
            return;
        }

        var sources = actor.RAANItems;
        var first = Models.Find(sources[0].modelFile, RAHDData.textureId);
        if (first == null) return;

        var mesh = first.Mesh;
        var materials = first.Materials;
        if (RAHDData.UsesStaticModel || (sources.Count == 1 && mesh.blendShapeCount == 0))
        {
            AttachStaticMesh(mesh, materials);
            return;
        }

        meshes = new Mesh[sources.Count];
        meshFrameCount = new int[sources.Count];
        meshes[0] = mesh;
        meshFrameCount[0] = mesh.blendShapeCount;
        for (int j = 1; j < sources.Count; j++)
        {
            var frame = Models.Find(sources[j].modelFile, RAHDData.textureId);
            if (frame == null) continue;
            meshes[j] = frame.Mesh;
            meshFrameCount[j] = frame.Mesh.blendShapeCount;
        }

        if (!Array.Exists(meshes, m => m != null && m.blendShapeCount > 0))
        {
            AttachStaticMesh(mesh, materials);
            return;
        }

        try
        {
            animations = new AnimData(placement.scriptName);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RGScriptedObject] AnimData({placement.scriptName}) failed: {ex.Message}");
            AttachStaticMesh(mesh, materials);
            return;
        }

        type = ScriptedObjectType.scriptedobject_animated;
        currentMesh = 0;
        var skinned = gameObject.AddComponent<SkinnedMeshRenderer>();
        skinned.sharedMesh = mesh;
        skinned.SetMaterials(materials);
        modelRenderer = skinned;
        AttachCollider(mesh);
    }

    private void AttachCollider(Mesh mesh)
    {
        // TODO: these are semi-educated guesses
        // CYRUS has a collider attached to the Player object, skip him
        if(scriptName == "CYRUS")
            ;
        // attr_collide = 0 means static object?
        else if(attributes[attr.collide] == 0)
        {
            // meshcollider for accurate collision box
            MeshCollider meshcollider = gameObject.AddComponent<MeshCollider>();
            meshcollider.sharedMesh = mesh;
            collider = meshcollider;
        }
        // attr_collide = 15 means we have gravity/are an npc?
        else if(attributes[attr.collide] == 15)
        {
            // need a capsule here in order to add the rigidbody
            CapsuleCollider capsulecollider = gameObject.AddComponent<CapsuleCollider>();
            collider = capsulecollider;

            // gravity via rigidbody
            Rigidbody rigidbody = gameObject.AddComponent<Rigidbody>();
            rigidbody.freezeRotation = true;
        }
        // we also see attr_collide being 9 sometimes, no idea whats up with that


    }

    private void AttachStaticMesh(Mesh mesh, List<Material> materials)
    {
        modelRenderer = ModelObject.AttachStaticMesh(gameObject, mesh, materials);
        AttachCollider(mesh);
    }

    private void LoadStaticModel(string modelName)
    {
        var model = Models.Find(modelName, RAHDData.textureId);
        if (model != null)
            AttachStaticMesh(model.Mesh, model.Materials);
    }

    private void InitializeLight(RgmData.RGMMPOBItem placement)
    {
        EnablePointLight(placement.radius);
        if (placement.type == RgmData.ObjectType.object_lightobject)
        {
            type = ScriptedObjectType.scriptedobject_static;
            LoadStaticModel(placement.scriptName);
            light.intensity = placement.intensity / 10f;
        }
        else
        {
            type = ScriptedObjectType.scriptedobject_light;
            light.color = new Color(placement.red / 255f, placement.green / 255f, placement.blue / 255f);
        }
    }

    private void InitializeFlat(RgmData.RGMMPOBItem placement)
    {
        type = ScriptedObjectType.scriptedobject_flat;
        var flatModel = Models.Flat(placement.textureId, placement.imageId);
        if (flatModel != null)
            AttachStaticMesh(flatModel.Mesh, flatModel.Materials);
    }

    private static RgmData.RGMMPSZItem? BoundsAt(RgmData map, int index)
    {
        if (index < 0 || index >= map.MPSZ.items.Count) return null;
        return map.MPSZ.items[index];
    }

    internal void Initialize(RgmData.RGMMPOBItem placement, ModelLoader loader)
    {
        scriptName = placement.scriptName;
        Models = loader.Models;
        var filergm = loader.Map;
        if (!filergm.RAHD.dict.TryGetValue(scriptName, out RAHDData))
        {
            RAHDData = new RgmData.RGMRAHDItem();
        }

        int raexIndex = RAHDData.RAEXOffset / 30;
        if (RAHDData.RAEXOffset >= 0 && RAHDData.RAEXOffset % 30 == 0
            && raexIndex < filergm.RAEX.items.Count)
            RAEXData = filergm.RAEX.items[raexIndex];
        PrimaryBounds = BoundsAt(filergm, RAHDData.MPSZNormalId);
        CombatBounds = BoundsAt(filergm, RAHDData.MPSZCombatId);
        DeadBounds = BoundsAt(filergm, RAHDData.MPSZDeadId);
        CollisionVolumes = new List<RgmData.RGMRAVCItem>();
        if (RAHDData.RAVCOffset >= 0 && RAHDData.RAVCOffset % 9 == 0 && RAHDData.RAVCCount > 0)
        {
            int ravcIndex = RAHDData.RAVCOffset / 9;
            for (int i = 0; i < RAHDData.RAVCCount && ravcIndex + i < filergm.RAVC.items.Count; i++)
                CollisionVolumes.Add(filergm.RAVC.items[ravcIndex + i]);
        }

        Vector3 position = RedguardSceneTransform.ConvertMpobPosition(placement.posX, placement.posY, placement.posZ);
        Vector3 rotation = EulerFromMpobData(placement);
		transform.position = position;
		transform.Rotate(rotation);
        originalRotation = rotation;


        locations = new List<Vector3>();
        locations.Add(position);
        int RALC_offset = RAHDData.RALCOffset/12;
        for(int i=0;i<RAHDData.RALCCount;i++)
        {
            if (RALC_offset + i >= filergm.RALC.items.Count)
                break;
            RgmData.RGMRALCItem RALCData = filergm.RALC.items[RALC_offset+i];
            Vector3 loc = position + SceneOffsetPosition(RALCData.offsetX, RALCData.offsetY, RALCData.offsetZ);
            locations.Add(loc);
        }

		try
		{
			script = new ScriptData(placement.scriptName, placement.id);
		}
		catch
		{
			script = null;
		}
		
        attributes = new byte[256];
        if (filergm.RAAT.attributes != null)
        {
            int attrOffset = RAHDData.RAATOffset;
            if (attrOffset >= 0 && attrOffset <= filergm.RAAT.attributes.Length - 256)
            {
                Array.Copy(filergm.RAAT.attributes, attrOffset, attributes, 0, 256);
            }
        }

        allowAnimation = false;
        animationFrameOffset = 0;

        allowScripting = false;
        debugScripting = false;
        SetupFunctions();

        playerStanding = false;
        offsetTarget = null;

        switch(placement.type)
        {
            case RgmData.ObjectType.object_3d:
                InitializeModel(placement);
                break;
            case RgmData.ObjectType.object_lightobject:
            case RgmData.ObjectType.object_light:
                InitializeLight(placement);
                break;
            case RgmData.ObjectType.object_flat:
                InitializeFlat(placement);
                break;
            case RgmData.ObjectType.object_audio:
            default:
                Debug.Log($"unhandled type: {placement.type} for object {placement.scriptName} with model {placement.modelName}");
                break;
        }

        objectName = null;
        objectId = placement.id;
        if(RAHDData.RANMLength > 0 && filergm.RANM.data != null)
        {
            int maxLen = Math.Min(RAHDData.RANMLength, filergm.RANM.data.Length - RAHDData.RANMOffset);
            if (RAHDData.RANMOffset >= 0 && maxLen > 1)
            {
                objectName = new string(filergm.RANM.data, RAHDData.RANMOffset, maxLen - 1);
            }
        }

        // TODO: when to add audio source?
        audioSource = gameObject.AddComponent<AudioSource>();
        if (scriptName != null && scriptName.StartsWith("SEAGULL", StringComparison.OrdinalIgnoreCase))
        {
            audioSource.spatialBlend = 1f;
        }
        if (scriptName != null && scriptName.StartsWith("DOLPHIN", StringComparison.OrdinalIgnoreCase))
        {
            audioSource.spatialBlend = 1f;
        }


        // DO THIS AFTER SETTING POSITION AND ROTATION
        //EnableScripting();

	}

    void makeFlat()
    {
        flat = new GameObject($"{objectName}_FLAT");
        flat.AddComponent<MeshRenderer>();
        flat.AddComponent<MeshFilter>();

        Vector3 parentPosition;
        Quaternion parentRotation;
        this.transform.GetPositionAndRotation(out parentPosition, out parentRotation);
        flat.transform.SetPositionAndRotation(parentPosition, parentRotation);

        flat.transform.SetParent(this.transform);
    }
    void enableFlat(bool en)
    {
        if(flat == null)
            makeFlat();
        flat.GetComponent<MeshRenderer>().enabled = en;
    }
    void setFlatMaterial(List<Material> materials)
    {
        if(flat == null)
            makeFlat();
        flat.GetComponent<MeshRenderer>().SetMaterials(materials);
    }
    void setFlatMesh(Mesh mesh)
    {
        if(flat == null)
            makeFlat();
        flat.GetComponent<MeshFilter>().sharedMesh = mesh;
    }
    
    public void EnableScripting(bool debug = false)
    {
        allowScripting = true;
        debugScripting = debug;
        // administration for RGObjectstore

        /*
        if(attributes[24] != 0) // attr_player_align
            gameObject.tag = "PLAYER_ALIGN";
        */
        if(attributes[attr.master] != 0)
            RGObjectStore.AddMaster(attributes[attr.master], this);
        if(attributes[attr.slave] != 0)
            RGObjectStore.AddSlave(attributes[attr.slave], this);
        if(attributes[attr.group] != 0)
            RGObjectStore.AddToGroup(attributes[attr.group], this);

         RGObjectStore.AddObject(objectId, objectName, this);
    }
    public void ClearAnim()
    {
        animations.running = false;
        allowAnimation = false;
        animationFrameOffset = 0;
    }
    public int SetAnim(int animId, int firstFrame)
    {
        if(type == ScriptedObjectType.scriptedobject_animated)
        {
            if(animations == null)
            {
                Debug.LogWarning($"{scriptName}: SetAnim({animId}) called but animations is null");
                return 0;
            }
            if(animations.SetAnimation((RGRGMAnimStore.AnimGroup)animId,firstFrame) == 0)
            {
                for(int i=0;i<skinnedMeshRenderer.sharedMesh.blendShapeCount;i++)
                    skinnedMeshRenderer.SetBlendShapeWeight(i, 0.0f);
                allowAnimation = true;
                animSetDuringUpdate = true;
                int globalFrame = animations.getCurrentFrame();
                int localFrame = GlobalToLocalFrame(globalFrame);
                if(localFrame >= 0 && localFrame < skinnedMeshRenderer.sharedMesh.blendShapeCount)
                    skinnedMeshRenderer.SetBlendShapeWeight(localFrame, 100.0f);
                return 1;
            }
            else
                Debug.Log($"{scriptName}: animation {(RGRGMAnimStore.AnimGroup)animId} requested but doesnt exist");
        }
        else
            Debug.Log($"{scriptName}: tried to set animation but object type is not animated");
        return 0;
    }

    private static Vector3 EulerFromMpobData(RgmData.RGMMPOBItem item)
    {
        const float da2dg = 180.0f / 1024.0f;
        Vector3 eulers = new Vector3(item.anglex % 2048, item.angley % 2048, item.anglez % 2048);
        eulers *= da2dg;
        // Match the old redguard-unity-main MPOB convention: (+X, -Y, +Z).
        return Vector3.Scale(eulers, new Vector3(1f, -1f, 1f));
    }

    int GlobalToLocalFrame(int globalFrame)
    {
        int cnt_tot = 0;
        for(int i = 0; i < meshFrameCount.Length; i++)
        {
            if(globalFrame < cnt_tot + meshFrameCount[i])
            {
                if(i != currentMesh)
                {
                    for(int j = 0; j < skinnedMeshRenderer.sharedMesh.blendShapeCount; j++)
                        skinnedMeshRenderer.SetBlendShapeWeight(j, 0.0f);
                    currentMesh = i;
                    skinnedMeshRenderer.sharedMesh = meshes[currentMesh];
                }
                animationFrameOffset = cnt_tot;
                return globalFrame - cnt_tot;
            }
            cnt_tot += meshFrameCount[i];
        }
        Debug.LogWarning($"{scriptName}: global frame {globalFrame} out of range (total: {cnt_tot})");
        return 0;
    }
    void UpdateAnimations()
	{
		if (allowAnimation && animations != null)
		{
            int oldGlobal = animations.getCurrentFrame();
            int oldMesh = currentMesh;

            animSetDuringUpdate = false;
            animations.runAnimation(Time.deltaTime);

            if(animSetDuringUpdate)
                return;

            if(!allowAnimation)
                return;

            int newGlobal = animations.getCurrentFrame();
            if(newGlobal == oldGlobal)
                return;

            int oldLocal = oldGlobal - animationFrameOffset;
            if(oldMesh == currentMesh && oldLocal >= 0 && oldLocal < skinnedMeshRenderer.sharedMesh.blendShapeCount)
                skinnedMeshRenderer.SetBlendShapeWeight(oldLocal, 0.0f);

            int newLocal = GlobalToLocalFrame(newGlobal);
            if(newLocal >= 0 && newLocal < skinnedMeshRenderer.sharedMesh.blendShapeCount)
                skinnedMeshRenderer.SetBlendShapeWeight(newLocal, 100.0f);
		}
	}
	void FixedUpdate()
    {
        UpdateTasks();
        UpdateAnimations();
        if(offsetTarget != null)
        {
            Vector3 offsetDeltaTransformed = offsetTarget.transform.position
                                            -(offsetTarget.transform.rotation*offsetDelta);
            transform.position = offsetDeltaTransformed;
        }
    }

    public void FamilySetParent(RGScriptedObject parent)
    {
        this.transform.SetParent(parent.transform);
    }
    void UpdateTasks()
    {
        if(!allowScripting)
            return;

        UpdateTask(mainTask);
        if(mainTask.type == TaskType.task_idle && script != null)
        {
            try {
            script.tickScript();
            }
            catch(Exception ex)
            {
                Exception ex2 = ex; 
                while(ex2.InnerException != null)
                {
                    Console.WriteLine($"ex: {ex2.Message}");
                    ex2 = ex2.InnerException;
                }
                throw new Exception($"Script for object {scriptName} failed with error:\n{ex.Message}\nStackTrace:\n${ex.StackTrace}");

            }
        }
        for(int i=multiTasks.Count-1;i>=0;i--)
        {
            UpdateTask(multiTasks[i]);
            if(multiTasks[i].type == TaskType.task_idle)
                multiTasks.RemoveAt(i);
        }
    }
    // LERP a quaternion without forcing it the short way around
    public static Quaternion LerpAbsolute(Quaternion p, Quaternion q, float t)
    {
        Quaternion r = Quaternion.identity;
        r.x = p.x * (1f - t) + q.x * (t);
        r.y = p.y * (1f - t) + q.y * (t);
        r.z = p.z * (1f - t) + q.z * (t);
        r.w = p.w * (1f - t) + q.w * (t);
        return r;
    }
    void UpdateTask(TaskData taskData)
    {
        float frameTime = Time.deltaTime;
        Quaternion newRotation;
        Vector3 newPosition;

        float faceSpeed;
        Vector3 targetDirection;
        Quaternion targetRotation;
        float desiredRotation;
        float currentRotation;
        switch(taskData.type)
        {
            case TaskType.task_idle:
                break;
            case TaskType.task_waitingtasks:
                if(multiTasks.Count == 0)
                    taskData.type = TaskType.task_idle;
                break;
            case TaskType.task_waitingdialog:
                if(RGObjectStore.IsDialogDone())
                    taskData.type = TaskType.task_idle;
                break;
            case TaskType.task_rotating:
                taskData.timer += frameTime;
                if(taskData.timer < taskData.duration)
                {
                    newRotation = LerpAbsolute(taskData.rotationStart, taskData.rotationTarget,taskData.timer/taskData.duration);
                }
                else
                {
                    newRotation = taskData.rotationTarget;
                    taskData.type = TaskType.task_idle;
                }
                transform.localRotation = newRotation;
                break;
            case TaskType.task_moving:
                taskData.timer += frameTime;
                if(taskData.timer < taskData.duration)
                {
                    newPosition = Vector3.Lerp(taskData.positionStart, taskData.positionTarget,taskData.timer/taskData.duration);
                }
                else
                {
                    newPosition = taskData.positionTarget;
                    taskData.type = TaskType.task_idle;
                }
                transform.position = newPosition;
                break;
            case TaskType.task_moving_local:
                taskData.timer += frameTime;
                newPosition = Vector3.zero;
                if(taskData.timer < taskData.duration)
                {
                    newPosition = taskData.direction*frameTime;
                    newPosition = transform.TransformDirection(newPosition);
                }
                else
                    taskData.type = TaskType.task_idle;
                transform.localPosition += newPosition;
                break;
            case TaskType.task_waiting:
                taskData.timer += frameTime;
                if(taskData.timer > taskData.duration)
                {
                    taskData.type = TaskType.task_idle;
                }
                break;
            case TaskType.task_waiting_on_player:
                if(RGObjectStore.GetPlayer().mainTask.type == TaskType.task_idle)
                    taskData.type = TaskType.task_idle;
                break;
            case TaskType.task_waiting_for_menu:
                if(Game.uiManager.DialogPicked())
                    taskData.type = TaskType.task_idle;
                break;
            case TaskType.task_syncing:
                // RGObjectStore sets this to 0 when all members are done
                if(taskData.syncPoint == 0)
                {
                    taskData.type = TaskType.task_idle;
                }
                break;
            case TaskType.task_walking:
                taskData.timer += frameTime;
                if(taskData.timer < taskData.duration)
                {
                    newPosition = transform.localPosition + (transform.forward*(taskData.moveSpeed*frameTime));
                    transform.localPosition = newPosition;
                }
                else
                {
                    taskData.type = TaskType.task_idle;
                }
                break;
            case TaskType.task_pathfinding:
                // TODO: actual pathfinding :D
                taskData.timer += frameTime;
                Vector3 twd = Vector3.MoveTowards(transform.position,
                                                  taskData.positionTarget,
                                                  taskData.moveSpeed*frameTime);
                transform.position = twd;
                if(twd == taskData.positionTarget)
                {
                    taskData.type = TaskType.task_idle;
                }
                break;
            case TaskType.task_facing:
                taskData.timer += frameTime;
                // TODO: scaling?
                faceSpeed = frameTime * (-(float)attributes[attr.turn_speed]*10)*DA2DG;
                targetDirection = taskData.faceTarget.transform.position-transform.position;
                targetRotation = Quaternion.LookRotation(targetDirection, Vector3.up);
                desiredRotation = Mathf.RoundToInt(targetRotation.eulerAngles.y);
                currentRotation = Mathf.RoundToInt(transform.localRotation.eulerAngles.y);

                if (desiredRotation < currentRotation - faceSpeed ||
                    desiredRotation > currentRotation + faceSpeed)
                {
                    transform.localRotation = Quaternion.RotateTowards(transform.localRotation, targetRotation, faceSpeed);
                }
                else
                {
                    taskData.type = TaskType.task_idle;
                }
                break;
            case TaskType.task_animating:
                taskData.timer += frameTime;
                if(taskData.animationFinished == true)
                {
                    if(taskData.animationQueue.Count == 0)
                    {
                        if(taskData.dialog)
                        {
                            if(taskData.timer > taskData.duration)
                            {
                                taskData.type = TaskType.task_idle;
                            }
                        }
                        else
                            taskData.type = TaskType.task_idle;
                    }
                    else
                    {
                        taskData.animationFinished = false;

                        (int animId, int startFrame) nextAnim = taskData.animationQueue.Dequeue();
                        if(SetAnim(nextAnim.animId, nextAnim.startFrame) == 0)
                            taskData.animationFinished = true;
                            
                    }
                }
                break;

            default:
                break;
        }
    }
    void SetupFunctions()
    {
        functions = new Func<uint, bool, int[], int>[FUNC_CNT];
        functions[17] = WaitOnTasks;
        functions[21] = showObj;
        functions[22] = showObjLoc;
        functions[26] = showPlayer;
        functions[30] = showCyrusLoc;
        functions[33] = PlayAnimation;
        functions[34] = lockoutPlayer;
        functions[35] = menuNew;
        functions[36] = menuProc;
        functions[37] = menuAddItem;
        functions[38] = menuSelection;
        functions[39] = RTX;
        functions[40] = rtxAnim;
        functions[41] = RTXpAnim;
        functions[42] = RTXp;
        functions[44] = RotateByAxis;
        functions[45] = RotateToAxis;
        functions[46] = WalkForward;
        functions[47] = WalkBackward;
        functions[53] = MoveByAxis;
        functions[55] = MoveObjectAxis;
        functions[56] = MoveToLocation;
        functions[60] = Wait;
        functions[62] = Light;
        functions[63] = LightRadius;
        functions[64] = LightIntensity;
        functions[65] = LightOff;
        functions[66] = LightOffset;
        functions[77] = FlatSetTexture;
        functions[78] = FlatOff;
        functions[79] = FlatOffset;
        functions[83] = SetAttribute;
        functions[84] = GetAttribute;
        functions[88] = FacePlayer;
        functions[93] = Sound;
        functions[94] = FlatSound;
        functions[95] = AmbientSound;
        functions[96] = AmbientRtx;
        functions[99] = WaitOnDialog;
        functions[100] = HideMe;
        functions[101] = ShowMe;
        functions[103] = QuickRnd;
        functions[107] = LoadWorld;
        functions[127] = ACTIVATE;
        functions[136] = PushAnimation;
        functions[156] = Offset;
        functions[174] = isFighting;
        functions[200] = ResetRotation;
        functions[224] = PlayerStand;
        functions[227] = PlayerInSight;
        functions[228] = PlayerDistance;
        functions[232] = PlayerArc;
        functions[233] = PlayerLooking;
        functions[243] = PlayerFaceObj;
        functions[271] = SyncWithGroup;
        functions[292] = MoveMarker;
        functions[303] = HaveItem;
        functions[308] = AddItem;
        functions[310] = DropItem;
        functions[314] = ActiveItem;
        functions[317] = DropAllItems;
        functions[318] = SelectItem;
        functions[320] = IsHoldingWeapon;

        // overwrite all non-implemented functions with a NIMPL error
        for(int i=0;i<FUNC_CNT;i++)
        {
            if(functions[i] == null)
                functions[i] = soupdeffcn_nimpl.getNIMPL(i);
        }
        
    }
    void AddTask(bool multitask, TaskData data)
    {
        if(multitask == false)
            mainTask = data;
        else
            multiTasks.Add(data);
    }

    void ScriptingDBG(string s)
    {
        if(debugScripting)
        {
            Debug.Log(s);
        }
    }
// SOUPDEF function implementations
// ASSUMPTIONS:
// time is in seconds/10 < probably about right?
// axis 0,1,2 are local X,Y,Z < dont quite know
    const float TIME_VAL = 0.1f;
    const float DA2DG = -(180.0f/1024.0f); // negative angles?
    /*task 17*/
    public int WaitOnTasks(uint caller, bool multitask, int[] i /*0*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_WaitOnTasks({string.Join(",",i)})");
        // Wait for all multitasks to be completed
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waitingtasks;

        AddTask(multitask, newTask);
        return 0;
    }

    public Vector3 RGAxisToVector3(int RGAxis)
    {
        Vector3 axis;
        switch(RGAxis)
        {
            case 0:
                axis = Vector3.right;
                break;
            case 1:
                axis = Vector3.up;
                break;
            case 2:
                axis = Vector3.forward;
                break;
            default: 
                axis = Vector3.forward;
                break;
        }
        return Vector3.Scale(axis, new Vector3(1.0f, 1.0f,-1.0f));
    }
    /*task 21*/
    public int showObj(uint caller, bool multitask, int[] i /*3*/)
    {
        // Targets the camera to show the object, settings its position
        // i[0]: camera XYZ-axis offset (not sure which)
        // i[1]: camera up-axis offset
        // i[2]: camera XYZ-axis offset (not sure which)
        Vector3 offsetPos = new Vector3(((float)i[0])*RGM_MPOB_SCALE,
                                       -((float)i[1])*RGM_MPOB_SCALE,
                                        ((float)i[2])*RGM_MPOB_SCALE);
        ScriptingDBG($"{multitask}_{scriptName}_showObj({string.Join(",",i)}) : {offsetPos}");
        CameraMain.ShowObj(this, offsetPos, Vector3.zero, true);
        //return CameraMain.mainCamera;
        return 0;
    }

Vector3 ofsmulVec(Vector3 i)
{
    return new Vector3(i.x*256f,
                       i.z*256f*-1.0f,
                       i.y*256f);
}
Vector3 ofsvec_tst(int ix, int iy, int iz)
{
    ix = ix*256;
    iy = iy*256;
    iz = iz*256;
    Vector3 o = new Vector3(-((float)ix)*RGM_MPOB_SCALE,
                             (float)((float)iz*RGM_MPOB_SCALE),
                             (float)((float)(iy)*RGM_MPOB_SCALE));
    return o;
}
    /*task 22*/
    public int showObjLoc(uint caller, bool multitask, int[] i /*3*/)	
    {
        ScriptingDBG($"{multitask}_{scriptName}_showObjLoc({string.Join(",",i)})");
        // Targets the camera to show the object, settings its position
        // TODO: is this correct?
        // i[0]: camera XYZ-axis offset (not sure which)
        // i[1]: camera up-axis offset
        // i[2]: camera XYZ-axis offset (not sure which)
        // TODO: find a system in this tangle of magic numbers
        int x = i[0];
        int y = i[1];
        int z = i[2];

        int at_cox = attributes[attr.camera_offset_x];
        int at_coy = attributes[attr.camera_offset_y];
        int at_coz = attributes[attr.camera_offset_z];

        int at_ctox = attributes[attr.camera_target_offset_x];
        int at_ctoy = attributes[attr.camera_target_offset_y];
        int at_ctoz = attributes[attr.camera_target_offset_z];

        Vector3 ofs =  ofsvec_tst(x,y,z);
        Vector3 co =  ofsvec_tst(at_cox,at_coy,at_coz);
        Vector3 cto =  ofsvec_tst(at_ctox,at_ctoy,at_ctoz);
//        Vector3 tco =  ofs+co;
        Vector3 tco =  co;

        Debug.Log($"OBJ {ofs} + {co} = {tco} /{cto}");

        CameraMain.ShowLocation(this.transform, tco, cto);
        return 0;
    }

    /*task 26*/
    public int showPlayer(uint caller, bool multitask, int[] i /*0*/)	
    {
        ScriptingDBG($"{multitask}_{scriptName}_showPlayer()");
        // Targets the camera to show Cyrus, using the default camera offset
        RGScriptedObject player = RGObjectStore.GetPlayer();
        Vector3 offsetPos = new Vector3(0.0f,
                                        5.06f,
                                      -10.48f);
        CameraMain.ShowObj(player, offsetPos, Vector3.zero, true);
        return 0;
    }

    /*task 30*/
    public int showCyrusLoc(uint caller, bool multitask, int[] i /*3*/)	
    {
        ScriptingDBG($"{multitask}_{scriptName}_showCyrusLoc({string.Join(",",i)})");
        // Targets the camera to show Cyrus, settings its position
        // TODO: is this correct?
        // i[0]: camera XYZ-axis offset (not sure which)
        // i[1]: camera up-axis offset
        // i[2]: camera XYZ-axis offset (not sure which)
        RGScriptedObject player = RGObjectStore.GetPlayer();
        Debug.Log($"OBJCYR");
        player.showObjLoc(caller, multitask, i);
 
        return 0;
    }
    /*function 33*/
    public int PlayAnimation(uint caller, bool multitask, int[] i /*2*/)	
    {
        ScriptingDBG($"{multitask}_{scriptName}_PlayAnimation({string.Join(",",i)})");
        // Plays an animation
        // i[0]: animation ID
        // i[1]: first frame
        return SetAnim(i[0], i[1]);
    }


    /*function 34*/
    public int lockoutPlayer(uint caller, bool multitask, int[] i /*1*/)	
    {
        ScriptingDBG($"{multitask}_{scriptName}_lockoutPlayer({string.Join(",",i)})");
        // Locks the player control
        // i[0]: 1 = lock the player, 0 = unlock
        RGObjectStore.GetPlayerMain().setLocked(i[0] == 1);
        return 0;
    }

    /*function 35*/
    public int menuNew(uint caller, bool multitask, int[] i /*0*/)	
    {
        // Clears existing menu, prepares for new content
        Game.uiManager.ClearDialogueOption();
        return 0;
    }

    /*task 36*/
    public int menuProc(uint caller, bool multitask, int[] i /*0*/)	
    {
        // Display the dialog menu and wait for a selection
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waiting_for_menu;

        AddTask(multitask, newTask);
        return 0;
    }

    /*function 37*/
    public int menuAddItem(uint caller, bool multitask, int[] i /*3*/)	
    {
        // add a menu item to the dialog menu
        // i[0]: string index into the RTX file
        // i[1]: 1 grays out the item
        // i[2]: the item index (? not 100% sequential, might miss some in-between)

        string displayText = FFISoundStore.GetRTX(i[0]).subtitle;
        Game.uiManager.AddDialogueOption(displayText, (i[1] == 1), i[2]);
        return 0;
    }

    /*function 38*/
    public int menuSelection(uint caller, bool multitask, int[] i /*0*/)	
    {
        int selection = Game.uiManager.getSelectedItem();
        Game.uiManager.ClearDialogueOption();
        return selection;
    }

    /*task 39*/
    public int RTX(uint caller, bool multitask, int[] i /*1*/)	
    {
        // Play a sound from RTX and display subtitles
        // i[0]: index of the RTX data
        FFISoundStore.RTXEntry rtx = FFISoundStore.GetRTX(i[0]);
        float duration = 0f;

        if(rtx.audio)
        {
            audioSource.clip = rtx.audio;
            audioSource.Play();
            duration = audioSource.clip.length;
        }

        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waiting;
        newTask.duration = duration;
        newTask.timer = 0;

        string displayText = rtx.subtitle;
        Game.uiManager.ShowSubtitleText(displayText, duration);

        AddTask(multitask, newTask);

        return 0;
    }

    /*task 40*/
    public int rtxAnim(uint caller, bool multitask, int[] i /*4*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_rtxAnim({string.Join(",",i)})");
        // Play a sound from RTX, display subtitles and play animations
        // i[0]: index of the RTX data
        // i[1]: 1st animation to play
        // i[2]: 2nd animation to play
        // i[3]: 3rd animation to play // TODO: this sometimes is a non-existing animation

        FFISoundStore.RTXEntry rtx = FFISoundStore.GetRTX(i[0]);
        TaskData newTask = new TaskData();
        float duration = 0f;
 
        if(rtx.audio)
        {
            audioSource.clip = rtx.audio;
            audioSource.Play();
            duration = audioSource.clip.length;
            newTask.dialog = true;
        }
        newTask.duration = duration;
        string displayText = rtx.subtitle;
        Game.uiManager.ShowSubtitleText(displayText, duration);

        newTask.type = TaskType.task_animating;
        newTask.timer = 0;
        newTask.animationFinished = true;
        newTask.animationQueue = new Queue<(int animId, int startFrame)>();

        if (animations != null)
        {
            animations.shouldExitFcn = newTask.animAlwaysExitFcn;
            animations.doExitFcn= newTask.animSetFinishedFcn;
        }

        for(int j=1;j<4;j++)
        {
            (int animId, int startFrame) nextAnim = (i[j], 0);
            newTask.animationQueue.Enqueue(nextAnim);
        }

        AddTask(multitask, newTask);

        RGObjectStore.SetDialogTimer(newTask.duration);

        return 0;
    }

    /*task 41*/
    public int RTXpAnim(uint caller, bool multitask, int[] i /*4*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_RTXpAnim({string.Join(",",i)})");
        // Play a sound from RTX, display subtitles and play animations on the player
        // i[0]: index of the RTX data
        // i[1]: 1st animation to play
        // i[2]: 2nd animation to play
        // i[3]: 3rd animation to play
        // TODO: player animations get overwritten by player controller

        RGScriptedObject player = RGObjectStore.GetPlayer();
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waiting_on_player;
        AddTask(false, newTask);

        return player.rtxAnim(caller, multitask, i);
    }

    /*task 42*/
    public int RTXp(uint caller, bool multitask, int[] i /*1*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_RTXp({string.Join(",",i)})");
        // Play a sound from RTX and display subtitles from the player object
        // i[0]: index of the RTX data
        RGScriptedObject player = RGObjectStore.GetPlayer();
        return player.RTX(caller, multitask, i);
    }



    /*task 44*/
    public int RotateByAxis(uint caller, bool multitask, int[] i /*3*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_RotateByAxis({string.Join(",",i)})");
        // rotates X degrees around local axis
        // i[0]: axis (0/1/2)
        // i[1]: amount
        // i[2]: time to complete
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_rotating;
        newTask.duration = ((float)i[2])*TIME_VAL;;
        newTask.timer = 0;

        Vector3 axis = RGAxisToVector3(i[0]);
        Quaternion rotationDelta = Quaternion.AngleAxis(((float)i[1])*DA2DG, axis);
        Quaternion localRotation = transform.localRotation;

        newTask.rotationTarget = rotationDelta*localRotation;
        newTask.rotationStart = localRotation;
        AddTask(multitask, newTask);

        return 0;
    }
    /*task 45*/
    public int RotateToAxis(uint caller, bool multitask, int[] i /*3*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_RotateToAxis({string.Join(",",i)})");
        // Rotate until rotation is X degrees around local axis
        // i[0]: axis (0/1/2)
        // i[1]: amount
        // i[2]: time to complete
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_rotating;
        newTask.duration = ((float)i[2])*TIME_VAL;;
        newTask.timer = 0;

        Vector3 axis = RGAxisToVector3(i[0]);
        Quaternion rotationDelta = Quaternion.AngleAxis(((float)i[1])/DA2DG, axis);
        Quaternion localRotation = transform.localRotation;

        newTask.rotationTarget = rotationDelta*localRotation;
        newTask.rotationStart = localRotation;
        AddTask(multitask, newTask);

        return 0;
    }
    /*task 46*/
    public int WalkForward(uint caller, bool multitask, int[] i /*1*/)	
    {
        // Moves forward TODO: do we need to play animations?
        // i[0]: time to complete (TODO: may be something else)
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_walking;
        newTask.duration = ((float)i[0])*TIME_VAL;;
        newTask.timer = 0;

        // TODO: scaling?
        newTask.moveSpeed = ((float)attributes[attr.forward_walk]);
        AddTask(multitask, newTask);
        return 0;
    }
    /*task 47*/
    public int WalkBackward(uint caller, bool multitask, int[] i /*1*/)	
    {
        // Moves forward TODO: do we need to play animations?
        // i[0]: time to complete (TODO: may be something else)
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_walking;
        newTask.duration = ((float)i[0])*TIME_VAL;;
        newTask.timer = 0;

        // TODO: scaling?
        newTask.moveSpeed = -((float)attributes[attr.backward_walk]);
        AddTask(multitask, newTask);
        return 0;
    }
    /*task 53*/
    public int MoveByAxis(uint caller, bool multitask, int[] i /*3*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_MoveByAxis({string.Join(",",i)})");
        // Moves along global axis
        // i[0]: axis (0/1/2)
        // i[1]: amount
        // i[2]: time to complete
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_moving;
        newTask.duration = ((float)i[2])*TIME_VAL;;
        newTask.timer = 0;

        Vector3 mt;
        switch(i[0])
        {
            case 0:
                mt = new Vector3(((float)i[1])*RGM_MPOB_SCALE, 0.0f, 0.0f);
                break;
            case 1:
                mt = new Vector3(0,-(float)((float)i[1]*RGM_MPOB_SCALE),0);
                break;
            case 2:
                mt = new Vector3(0,0,(float)(i[1])*RGM_MPOB_SCALE);
                break;
            default:
                mt = new Vector3(0,0,0);
                break;
        }
        newTask.positionTarget = transform.position + mt;
        newTask.positionStart = transform.position;
        AddTask(multitask, newTask);
        return 0;
    }
    /*task 55*/
    public int MoveObjectAxis(uint caller, bool multitask, int[] i /*3*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_MoveObjectAxis({string.Join(",",i)})");
        // Moves along local axis
        // i[0]: axis (0/1/2)
        // i[1]: amount
        // i[2]: time to complete
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_moving_local;
        newTask.duration = ((float)i[2])*TIME_VAL;;
        newTask.timer = 0;

        Vector3 mt;
        switch(i[0])
        {
            case 0:
                mt = new Vector3(((float)i[1])*RGM_MPOB_SCALE, 0.0f, 0.0f);
                break;
            case 1:
                mt = new Vector3(0,-(float)((float)i[1]*RGM_MPOB_SCALE),0);
                break;
            case 2:
                mt = new Vector3(0,0,(float)(i[1])*RGM_MPOB_SCALE);
                break;
            default:
                mt = new Vector3(0,0,0);
                break;
        }
        newTask.direction = mt/newTask.duration;
        AddTask(multitask, newTask);
        return 0;
    }

    /*task 56*/
    public int MoveToLocation(uint caller, bool multitask, int[] i /*2*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_MoveToLocation({string.Join(",",i)})");
        // Moves to a location
        // i[0]: location ID
        // i[1]: time to complete
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_moving;
        newTask.duration = ((float)i[1])*TIME_VAL;
        newTask.timer = 0;

        newTask.positionTarget = locations[i[0]];
        newTask.positionStart = transform.position;
        AddTask(multitask, newTask);
        return 0;

    }
 
    /*task 60*/
    public int Wait(uint caller, bool multitask, int[] i /*1*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_Wait({string.Join(",",i)})");
        // Wait some time
        // i[0]: time to wait
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waiting;
        newTask.duration = ((float)i[0])*TIME_VAL;;
        newTask.timer = 0;

        AddTask(multitask, newTask);
        return 0;
    }
    /*function 62*/
    public int Light(uint caller, bool multitask, int[] i /*2*/)
    {
        // Turns on a light
        // i[0]: light radius
        // i[1]: light intensity

        EnablePointLight(i[0]);
        light.intensity = i[1];
        return 0;
    }
    /*function 63*/
    public int LightRadius(uint caller, bool multitask, int[] i /*1*/)
    {
        // Sets the light's range/radius
        // i[0]: light radius

        if (light == null)
            return 0;
        light.range = i[0] * RedguardSceneTransform.SceneOffsetScale;
        return 0;
    }
    /*function 64*/
    public int LightIntensity(uint caller, bool multitask, int[] i /*1*/)
    {
        // Sets the light's intensity to something
        // i[0]: light intensity

        if(light == null)
            return 0;
        light.intensity = (float)(i[0]);
        return 0;
    }

    /*function 65*/
    public int LightOff(uint caller, bool multitask, int[] i /*0*/)
    {
        // Turns off a light

        if(light != null)
            light.enabled = false;
        return 0;
    }
    /*function 66*/
    public int LightOffset(uint caller, bool multitask, int[] i /*3*/)
    {
        // Offsets the light along local axis
        // i[0]: offset x
        // i[1]: offset y
        // i[2]: offset z
         
        ScriptingDBG($"{multitask}_{scriptName}_LightOffset({string.Join(",",i)})");
        if(light != null)
        {

            Vector3 ofs = new Vector3(((float)i[0])*RGM_MPOB_SCALE,
                                       -(float)((float)i[1]*RGM_MPOB_SCALE),
                                       0.0f);
                                        
            if(i[2] != 0)
                ofs.z = -(float)((float)(0xFFFFFF-i[2])*RGM_MPOB_SCALE);
            light.gameObject.transform.localPosition = ofs;
        }
        return 0;
    }
    /*function 77*/
    public int FlatSetTexture(uint caller, bool multitask, int[] i /*2*/)
    {
        // Sets the texture of the attached flat and enables it
        // i[0]: the TEXBSI # to load
        // i[1]: the image # to load (probably, always 0)
        ScriptingDBG($"{multitask}_{scriptName}_FlatSetTexture({string.Join(",",i)})");

        var flatModel = Models.Flat((ushort)i[0], (byte)i[1]);
        if (flatModel != null)
        {
            setFlatMesh(flatModel.Mesh);
            setFlatMaterial(flatModel.Materials);
            enableFlat(true);
        }
 
        return 0;

    }
    /*function 78*/
    public int FlatOff(uint caller, bool multitask, int[] i /*0*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_FlatOff({string.Join(",",i)})");
        // Disabled the attached flat
        enableFlat(false);
        return 0;
    }
     /*function 79*/
    public int FlatOffset(uint caller, bool multitask, int[] i /*3*/)
    {
        // Offsets the flatalong local axis
        // i[0]: offset x
        // i[1]: offset y
        // i[2]: offset z
         
        ScriptingDBG($"{multitask}_{scriptName}_FlatOffset({string.Join(",",i)})");
        if(flat == null)
            makeFlat();

        Vector3 ofs = new Vector3(((float)i[0])*RGM_MPOB_SCALE,
                                   -(float)((float)i[1]*RGM_MPOB_SCALE),
                                   0.0f);
                                    
        if(i[2] != 0)
            ofs.z = -(float)((float)(0xFFFFFF-i[2])*RGM_MPOB_SCALE);
        flat.transform.localPosition = ofs;
        return 0;
    }

    /*function 93*/
    public int Sound(uint caller, bool multitask, int[] i /*3*/)	
    {
        // plays a sound from SFX store
        // i[0]: sound id
        // i[1]: TODO: UNKNOWN, volume?
        // i[2]: TODO: UNKNOWN, falloff?

        audioSource.clip = FFISoundStore.GetSFX(i[0]);
        if (audioSource.clip != null)
            audioSource.Play();
        return 0;
    }
    /*function 94*/
    public int FlatSound(uint caller, bool multitask, int[] i /*3*/)	
    {
        // plays a sound from SFX store (TODO: why Flatsound?)
        // i[0]: sound id
        // i[1]: TODO: UNKNOWN, volume?
        // i[2]: TODO: UNKNOWN, falloff?

        audioSource.clip = FFISoundStore.GetSFX(i[0]);
        if (audioSource.clip != null)
            audioSource.Play();
        return 0;
    }

    /*multitask 95*/
    public int AmbientSound(uint caller, bool multitask, int[] i /*3*/)	
    {
        // plays a sound from SFX store (TODO: what is ambience?)
        // i[0]: sound id
        // i[1]: TODO: UNKNOWN, volume?
        // i[2]: TODO: UNKNOWN, falloff?
        audioSource.clip = FFISoundStore.GetSFX(i[0]);
        if (audioSource.clip != null)
            audioSource.Play();

        // wait until playback is done
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waiting;
        newTask.duration = audioSource.clip != null ? audioSource.clip.length : 0f;
        newTask.timer = 0;

        AddTask(multitask, newTask);
        return 0;
    }
    /*multitask 96*/
    public int AmbientRtx(uint caller, bool multitask, int[] i /*3*/)
    {
        // plays RTX audio and displays subtitles as ambient dialogue
        // i[0]: index of the RTX data
        // i[1]: TODO: UNKNOWN, volume?
        // i[2]: TODO: UNKNOWN, falloff?
        FFISoundStore.RTXEntry rtx = FFISoundStore.GetRTX(i[0]);

        if (rtx.audio)
        {
            audioSource.clip = rtx.audio;
            audioSource.Play();
        }

        // wait until playback is done
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waiting;
        newTask.duration = rtx.audio != null ? rtx.audio.length : 0f;
        newTask.timer = 0;

        AddTask(multitask, newTask);
        return 0;
    }
    /*function 83*/
    public int SetAttribute(uint caller, bool multitask, int[] i /*2*/)
    {
        // Sets the value of an attribute to something
        // i[0]: ID of attribute to set
        // i[1]: Value to set to

        ScriptingDBG($"{multitask}_{scriptName}_SetAttribute({string.Join(",", i)})");
        attributes[i[0]] = (byte)i[1];
        // TODO: for some attributes we need to do stuff, eg health, collide etc
        return 0;
    }

    /*function 84*/
    public int GetAttribute(uint caller, bool multitask, int[] i /*1*/)
    {
        // Gets the value of an attribute
        // i[0]: ID of attribute to get the value of

        ScriptingDBG($"{multitask}_{scriptName}_GetAttribute({string.Join(",", i)})");
        return attributes[i[0]];
    }
    /*task 88*/
    public int FacePlayer(uint caller, bool multitask, int[] i /*1*/)	
    {
        // Makes the object face the player
        // i[0]: TODO: UNKNOWN
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_facing;
//        newTask.duration = 
        newTask.timer = 0;
        newTask.faceTarget = RGObjectStore.GetPlayer();

        AddTask(multitask, newTask);

        return 0;
    }
    /*task 99*/
    public int WaitOnDialog(uint caller, bool multitask, int[] i /*0*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_WaitOnDialog({string.Join(",",i)})");
        // waits for dialog playback to end
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_waitingdialog;

        AddTask(multitask, newTask);
        return 0;
    }

    /*function 100*/
    public int HideMe(uint caller, bool multitask, int[] i /*0*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_HideMe({string.Join(",",i)})");
        // Hides this object
        if (modelRenderer != null)
            modelRenderer.enabled = false;
        if(collider != null)
            collider.enabled = false;
        return 0;
    }
    /*function 101*/
    public int ShowMe(uint caller, bool multitask, int[] i /*0*/)
    {
        ScriptingDBG($"{multitask}_{scriptName}_ShowMe({string.Join(",",i)})");
        // Unhides this object
        if (modelRenderer != null)
            modelRenderer.enabled = true;
        if(collider != null)
            collider.enabled = true;
        return 0;
    }
    /*function 103*/
    public int QuickRnd(uint caller, bool multitask, int[] i /*1*/)	
    {
        ScriptingDBG($"{multitask}_{scriptName}_QuickRnd({string.Join(",",i)})");
        // returns a random number, including 0 and the max.
        // i[0]: the max value of the random number
        return Random.Range(0, i[0]+1);
    }


    /*function 107*/
    public int LoadWorld(uint caller, bool multitask, int[] i /*3*/)	
    {
        // loads a new world
        // i[0]: the ID of the world to load
        // i[1]: the map marker to start the player at
        // i[2]: the player rotation when he loads in
        Debug.Log($"{scriptName}_LoadWorld: worldId={i[0]}, spawnMarker={i[1]}, rotation={i[2]}");
        WorldLoader.RequestLoadWorld(i[0], i[1], i[2]);
        return 0;
    }


    /*function 127*/
    public int ACTIVATE(uint caller, bool multitask, int[] i /*1*/)
    {
        // True if player activates an item
        // i[0]: Stringid shown on screen when looking at the item
        // TODO: we only want a single activatable item to return 1 on this
        // testable by walking to the cave in the jungle and picking up all the potions in 1 go
        string displayText = FFISoundStore.GetRTX(i[0]).subtitle;
        Game.uiManager.ShowInteractionText(displayText);
        if(Game.Input.activate)
        {
            // we only want 1 activate per frame
            if(RGObjectStore.isActivateCalled())
                return 0;
            else
            {
                RGObjectStore.setActivateCalled();
                return 1;
             }
        }
        else
            return 0;
    }
    /*task 136*/
    public int PushAnimation(uint caller, bool multitask, int[] i /*2*/)
    {
        Debug.Log($"{multitask}_{scriptName}_PushAnimation({string.Join(",",i)})");
        // Plays an animation starting at a frame
        // i[0]: animationId
        // i[1]: firstFrame
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_animating;
        newTask.timer = 0;
        newTask.dialog = false;
        newTask.animationFinished = true;
        newTask.animationQueue = new Queue<(int animId, int startFrame)>();

        if (animations != null)
        {
            animations.shouldExitFcn = newTask.animAlwaysExitFcn;
            animations.doExitFcn= newTask.animSetFinishedFcn;
        }

        (int animId, int startFrame) nextAnim = (i[0], i[1]);
        newTask.animationQueue.Enqueue(nextAnim);

        AddTask(multitask, newTask);
        return 0;
    }


    /*task 156*/
    public int Offset(uint caller, bool multitask, int[] i /*3*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_Offset({string.Join(",",i)})");
        // Offsets the caller's location to this object's location
        // continuously until UnOffset is called
        // i[0]: offset x
        // i[1]: offset y
        // i[2]: offset z
        RGScriptedObject offsetObject = RGObjectStore.scriptedObjects[caller];
        Vector3 offsetPos = new Vector3(((float)i[0])*RGM_MPOB_SCALE,
                                        -(float)((float)i[1]*RGM_MPOB_SCALE),
                                        0.0f);
        if(i[2] != 0)
            offsetPos.z = -(float)((float)(0xFFFFFF-i[2])*RGM_MPOB_SCALE);

        offsetObject.offsetTarget = this;
        offsetObject.offsetDelta = offsetPos;
        return 0;
    }
    /*function 174*/
    public int isFighting(uint caller, bool multitask, int[] i /*0*/)    
    {
        // returns 1 if the object is fighting
        // TODO: implement this
        return 0;
    }

     /*function 200*/
    public int ResetRotation(uint caller, bool multitask, int[] i /*3*/)	
    {
        // resets the rotation to the original value
        // i[0]: reset X value
        // i[1]: reset Y value
        // i[2]: reset Z value
        // TODO: are the parameters correct?
        Vector3 targetRot = new Vector3(
                                        i[0]*originalRotation.x,
                                        i[1]*originalRotation.y,
                                        i[2]*originalRotation.z);
		transform.Rotate(targetRot);
        return 0;
    }


    /*task 224*/
    public int PlayerStand(uint caller, bool multitask, int[] i /*0*/)    
    {
        // returns 1 if the player is standing on the object
        if(playerStanding)
            return 1;
        else
            return 0;
    }
    /*task 227*/
    public int PlayerInSight(uint caller, bool multitask, int[] i /*0*/)    
    {
        // returns 1 if the player is in LOS from the object
        // TODO: do the LOS calculation
        return 1;
    }

    /*function 228*/
    public int PlayerDistance(uint caller, bool multitask, int[] i /*0*/)
    {
        // returns the distance to the player object
        RGScriptedObject player = RGObjectStore.GetPlayer();
        float distance = Vector3.Distance (player.transform.position, this.transform.position);
        int rgDistance = (int)(distance*(float)(1.0f/RGM_MPOB_SCALE));
        // scale back to RG units
        ScriptingDBG($"PLAYERDIST: {rgDistance}");
        return rgDistance;
    }
    /*function 232*/
    public int PlayerArc(uint caller, bool multitask, int[] i /*2*/)
    {
        // returns 1 if the player rotation is in the defined arc
        // i[0]: degrees negative
        // i[1]: degrees positive
        // TODO: this is definately broken, check with parrot
        RGScriptedObject player = RGObjectStore.GetPlayer();
        float angleNeg = -((float)i[0])*DA2DG;
        float anglePos = ((float)i[1])*DA2DG;

        Vector3 fwd = this.transform.forward;
        Vector3 relPos = player.transform.position-this.transform.position;

        fwd.y = 0.0f;
        relPos.y = 0.0f;
        float angle = Vector3.Angle(fwd, relPos);
        if(angle <= 0.0f && angle>angleNeg)
            return 1;
        if(angle >= 0.0f && angle<anglePos)
            return 1;

        return 0;
    }
 
    /*function 233*/
    public int PlayerLooking(uint caller, bool multitask, int[] i /*1*/)
    {
        // Returns 1 if the player is looking at the object
        // i[0]: max degrees (DA angles) to check < ASSUMPTION
//        Quaternion rotationDelta = Quaternion.AngleAxis(((float)i[1])/DA2DG, axis);
        RGScriptedObject player = RGObjectStore.GetPlayer();
        Vector3 playerFwd = player.transform.forward;
        Vector3 relPos = this.transform.position-player.transform.position;

        playerFwd.y = 0.0f;
        relPos.y = 0.0f;

        float angle = Vector3.Angle(playerFwd, relPos);
        float maxAngle = -((float)i[0])*DA2DG;
        ScriptingDBG($"PLAYERLOOKING: {angle}/{maxAngle}");
        if(angle < maxAngle)
        {
            // check player LOS to prevent activating through walls
            Ray ray = new Ray(this.transform.position, (player.transform.position-this.transform.position));
            RaycastHit hit;
            bool rayhit =  Physics.Raycast(ray, out hit);
            Debug.DrawRay(this.transform.position, (player.transform.position-this.transform.position));
            Debug.Log($"rayhit: {rayhit}, obj: {hit.transform.gameObject}");
            if(rayhit && hit.transform.gameObject == RGObjectStore.GetPlayerObject())
                return 1;
            return 0;
        }
        else
            return 0;
    }
    /*task 243*/
    public int PlayerFaceObj(uint caller, bool multitask, int[] i /*0*/)
    {
        // Turns the player horizontally to face the object
        RGScriptedObject player = RGObjectStore.GetPlayer();
        Vector3 playerPosition = new Vector3(player.transform.position.x, this.transform.position.y, player.transform.position.z);
        transform.LookAt(playerPosition);

        return 0;
    }
    /*task 271*/
    public int SyncWithGroup(uint caller, bool multitask, int[] i /*1*/)    
    {
        ScriptingDBG($"{multitask}_{scriptName}_SyncWithGroup({string.Join(",",i)})");
        // Sync with group to a sync point
        // i[0]: sync point to wait for
        mainTask.type = TaskType.task_syncing;
        mainTask.syncPoint = (uint)i[0];

        // unsets the sync point when the whole group is ready
        RGObjectStore.DoGroupSync(attributes[attr.group], mainTask.syncPoint);
        return 0;
    }
    /*task 292*/
    public int MoveMarker(uint caller, bool multitask, int[] i /*2*/)	
    {
        // pathfinds toward marker TODO: do we need to play animations?
        // i[0]: map marker to move towards
        // i[1]: TODO: UNKNOWN, maybe facing to end up at?
        TaskData newTask = new TaskData();
        newTask.type = TaskType.task_pathfinding;
        newTask.duration = ((float)i[0])*TIME_VAL;;
        newTask.timer = 0;

        newTask.positionTarget = RGObjectStore.mapMarkerList[i[0]];

        // TODO: scaling?
        newTask.moveSpeed = ((float)attributes[attr.forward_walk]);
        AddTask(multitask, newTask);
        return 0;

    }
    /*function 303*/
    public int HaveItem(uint caller, bool multitask, int[] i /*1*/)	
    {
        // Returns 1 if the player has the item
        // i[0]: the item Id
        PlayerInventory inventory = RGObjectStore.GetInventory();
        return inventory.HaveItem(i[0]);
    }

    /*function 308*/
    public int AddItem(uint caller, bool multitask, int[] i /*2*/)	
    {
        // Adds items to the player inventory
        // i[0]: the item Id
        // i[1]: the amount to add
        PlayerInventory inventory = RGObjectStore.GetInventory();
        inventory.AddItem(i[0], i[1]);
        return 1;
    }

    /*function 310*/
    public int DropItem(uint caller, bool multitask, int[] i /*2*/)	
    {
        // Removes items from the player inventory
        // i[0]: the item Id
        // i[1]: the amount to add
        PlayerInventory inventory = RGObjectStore.GetInventory();
        inventory.DropItem(i[0], i[1]);
        return 1;
    }


    /*function 314*/
    public int ActiveItem(uint caller, bool multitask, int[] i /*0*/)	
    {
        // Returns the id of the player's active item
        PlayerInventory inventory = RGObjectStore.GetInventory();
        return inventory.ActiveItem();
    }

    /*function 317*/
    public int DropAllItems(uint caller, bool multitask, int[] i /*0*/)	
    {
        // Removes all items from the player's inventory
        PlayerInventory inventory = RGObjectStore.GetInventory();
        inventory.DropAllItems();
        return 1;
    }

    /*function 318*/
    public int SelectItem(uint caller, bool multitask, int[] i /*1*/)	
    {
        // Sets the player's active item
        // i[0]: the item id
        PlayerInventory inventory = RGObjectStore.GetInventory();
        inventory.SelectItem(i[0]);
        return 1;
    }



    /*function 320*/
    public int IsHoldingWeapon(uint caller, bool multitask, int[] i /*0*/)	
    {
        // Returns 1 if the object is holding a weapon
        // TODO: implement
        return 0;
    }
    public bool IsSyncPointSet(uint i)
    {
        if(mainTask.syncPoint == i)
            return true;
        else
            return false;
    }
    public void clearSyncPoint()
    {
        mainTask.syncPoint = 0;
    }
}
