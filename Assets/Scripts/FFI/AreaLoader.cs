using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class AreaLoader
{
    private readonly ModelLoader loader;
    private ModelCache Models => loader.Models;

    internal AreaLoader(ModelLoader loader) => this.loader = loader;

    internal void LoadWalkMap()
    {
        RgmData map = loader.Map;
        int nmid = 0;
        foreach (RgmData.RGMWalkMap walkMap in map.WDNM)
        {

            RGPathfinding.NodeMap nodeMap = new RGPathfinding.NodeMap(
                            RedguardSceneTransform.ConvertWdnmMapPosition(walkMap.posX, walkMap.posY, walkMap.posZ),
                            walkMap.radius,
                            walkMap.nodes.Count);

            for(int i=0;i<walkMap.nodes.Count;i++)
            {
                nodeMap.nodes[i].position = RedguardSceneTransform.ConvertWdnmNodePosition(walkMap.nodes[i].posX, walkMap.nodes[i].posY, walkMap.nodes[i].posZ);
                for(int j=0;j<walkMap.nodes[i].routes.Count;j++)
                {
                    nodeMap.nodes[i].AddRoute(walkMap.nodes[i].routes[j].targetNodeId,
                                walkMap.nodes[i].routes[j].cost);
                }
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = ($"N_{nmid:D3}_{i:D3}");
            obj.transform.position = nodeMap.nodes[i].position;
            }
            RGPathfinding.AddNodeMap(nodeMap);
            nmid++;
            // 134 > 461
        }
        RGPathfinding.PathFind(0, 1275, 254);
    }

    internal void LoadActors(List<GameObject> objects)
    {
        var map = loader.Map;

        var placements = new List<RgmData.RGMMPOBItem>(new RgmReader(Models.World, map, Models.Textures).ReadActors());

        // TODO: something magical in here that breaks loadwalkmap when i put it in modelloader
        LoadWalkMap();

        foreach (var marker in map.MPMK.items)
            RGObjectStore.AddMapMarker(RedguardSceneTransform.ConvertMarkerPosition(marker.posX, marker.posY, marker.posZ));

        // Initialize animation and script stores
        try
        {
            RGRGMAnimStore.ReadAnim(map);
            Debug.Log($"[FFI] AnimStore loaded {RGRGMAnimStore.Anims?.Count ?? 0} entries");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[FFI] AnimStore init failed: " + ex.Message + "\n" + ex.StackTrace);
        }

        try
        {
            RGRGMScriptStore.ReadScript(map);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[FFI] ScriptStore init: " + ex.Message);
        }

        int index = 0;
        foreach (var placement in placements)
        {
            var obj = new GameObject($"B_{index++:D3}_{placement.scriptName}");
            try
            {
                var actor = obj.AddComponent<RGScriptedObject>();
                actor.Initialize(placement, loader);
                loader.ScriptedObjects[placement.id] = actor;
                objects.Add(obj);
            }
            catch (Exception ex)
            {
                UnityEngine.Object.Destroy(obj);
                Debug.LogWarning($"Failed to spawn {placement.scriptName}: {ex.Message}");
            }
        }
    }

    internal void PlaceRgplObjects(List<GameObject> objects)
    {
        IntPtr resultPtr = RgpreBindings.GetWorldPlacements(Models.World);
        if (resultPtr == IntPtr.Zero)
        {
            return;
        }

        var placements = RgplDeserializer.Deserialize(resultPtr);

        int skippedEmpty = 0;
        int skippedNoMesh = 0;
        int placed = 0;
        var missingModels = new HashSet<string>();

        foreach (var placement in placements)
        {
            string modelName = placement.modelName;

            // Flat sprite — create a textured quad
            if (placement.textureId > 0 && string.IsNullOrEmpty(modelName))
            {
                GameObject quad = CreateFlatSprite(placement);
                if (quad != null)
                {
                    objects.Add(quad);
                    placed++;
                }
                else
                {
                    skippedNoMesh++;
                }
                continue;
            }

            if (string.IsNullOrEmpty(modelName))
            {
                skippedEmpty++;
                continue;
            }

            var model = Models.Find(modelName);
            if (model == null)
            {
                skippedNoMesh++;
                missingModels.Add(modelName);
                continue;
            }

            string objectName = !string.IsNullOrEmpty(placement.sourceId) ? placement.sourceId : modelName;
            var obj = new GameObject(objectName);
            ModelObject.AttachStaticMesh(obj, model.Mesh, model.Materials);
            obj.AddComponent<MeshCollider>().sharedMesh = model.Mesh;
            ApplyMatrix(obj.transform, placement.transform);
            objects.Add(obj);
            placed++;
        }

        Debug.Log($"[FFI] {placements.Count} placements. Placed: {placed}, Skipped (empty): {skippedEmpty}, Skipped (no mesh): {skippedNoMesh}");
        if (missingModels.Count > 0)
            Debug.Log($"[FFI] Missing models: {string.Join(", ", missingModels)}");
    }

    internal void LoadTerrain(List<GameObject> objects)
    {
        IntPtr resultPtr = RgpreBindings.GetWorldTerrain(Models.World);
        if (resultPtr == IntPtr.Zero)
        {
            Debug.LogWarning("[FFI] Failed to parse WLD terrain: " + RgpreBindings.GetLastErrorMessage());
            return;
        }

        var (mesh, matInfos, _) = RgmdDeserializer.DeserializeModel(resultPtr, "Terrain");
        if (mesh == null)
        {
            return;
        }

        List<Material> materials = Models.CreateMaterials(matInfos, terrain: true);
        GameObject terrainObj = new GameObject("Terrain");
        terrainObj.isStatic = true;

        ModelObject.AttachStaticMesh(terrainObj, mesh, materials);
        MeshCollider collider = terrainObj.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        terrainObj.layer = LayerMask.NameToLayer("Terrain");

        objects.Add(terrainObj);
    }

    private static void ApplyMatrix(Transform transform, Matrix4x4 matrix)
    {
        matrix = RedguardSceneTransform.ReflectPlacementMatrix(matrix);

        transform.position = new Vector3(matrix.m03, matrix.m13, matrix.m23);

        Vector3 basisX = new Vector3(matrix.m00, matrix.m10, matrix.m20);
        Vector3 basisY = new Vector3(matrix.m01, matrix.m11, matrix.m21);
        Vector3 basisZ = new Vector3(matrix.m02, matrix.m12, matrix.m22);

        Vector3 scale = new Vector3(basisX.magnitude, basisY.magnitude, basisZ.magnitude);

        if (scale.x > 0f && scale.y > 0f && scale.z > 0f)
        {
            Vector3 rotX = basisX / scale.x;
            Vector3 rotY = basisY / scale.y;
            Vector3 rotZ = basisZ / scale.z;

            if (Vector3.Dot(Vector3.Cross(rotX, rotY), rotZ) < 0f)
            {
                scale.x = -scale.x;
                rotX = -rotX;
            }

            transform.localScale = scale;

            Matrix4x4 rotMatrix = Matrix4x4.identity;
            rotMatrix.SetColumn(0, new Vector4(rotX.x, rotX.y, rotX.z, 0f));
            rotMatrix.SetColumn(1, new Vector4(rotY.x, rotY.y, rotY.z, 0f));
            rotMatrix.SetColumn(2, new Vector4(rotZ.x, rotZ.y, rotZ.z, 0f));
            transform.rotation = rotMatrix.rotation;
            return;
        }

        transform.localScale = scale;
    }

    private GameObject CreateFlatSprite(RgplDeserializer.Placement placement)
    {
        var flat = Models.Flat(placement.textureId, placement.imageId);
        if (flat == null) return null;
        var tex = flat.Materials[0].mainTexture;
        var obj = new GameObject(string.IsNullOrEmpty(placement.sourceId)
            ? $"Flat_{placement.textureId}_{placement.imageId}" : placement.sourceId);
        ModelObject.AttachStaticMesh(obj, flat.Mesh, flat.Materials);

        ApplyMatrix(obj.transform, placement.transform);

        // Scale quad to match texture aspect ratio
        float aspect = (float)tex.width / tex.height;
        obj.transform.localScale = new Vector3(
            obj.transform.localScale.x * aspect,
            obj.transform.localScale.y,
            obj.transform.localScale.z
        );

        return obj;
    }
}
