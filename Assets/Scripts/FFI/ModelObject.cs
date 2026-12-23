using UnityEngine;
using System.Collections.Generic;

internal static class ModelObject
{
    internal static MeshRenderer AttachStaticMesh(GameObject obj, Mesh mesh, List<Material> materials)
    {
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.SetMaterials(materials);
        return renderer;
    }

    internal static GameObject CreateViewerObject(string name, ModelData model)
    {
        var mesh = model.Mesh;
        var materials = model.Materials;
        var obj = new GameObject(name);

        if (mesh.blendShapeCount > 1)
        {
            SkinnedMeshRenderer smr = obj.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.SetMaterials(materials);

            BlendShapeAnimator animator = obj.AddComponent<BlendShapeAnimator>();
            animator.Initialize(smr);
        }
        else
        {
            AttachStaticMesh(obj, mesh, materials);
        }

        MeshCollider meshCollider = obj.AddComponent<MeshCollider>();
        meshCollider.sharedMesh = mesh;
        return obj;
    }
}
