using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using RGFileImport;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

/// <summary>
/// Loads one area or a group of models sharing a palette. Keep the loader alive
/// while its objects are in use. Dispose it when the scene or selection closes.
/// </summary>
public sealed class ModelLoader : IDisposable
{
    private IntPtr World => Models.World;
    private string palette;
    private bool disposed;
    internal readonly ModelCache Models = new ModelCache();
    internal readonly Dictionary<uint, RGScriptedObject> ScriptedObjects = new Dictionary<uint, RGScriptedObject>();
    internal RGRGMFile Map { get; private set; }

    public GameObject Load3D(string name, string paletteName) => LoadModel(name, ".3D", paletteName);
    public GameObject Load3DC(string name, string paletteName) => LoadModel(name, ".3DC", paletteName);

    private GameObject LoadModel(string name, string extension, string paletteName)
    {
        EnsurePalette(paletteName);
        var model = Models.Find(name, extension: extension);
        if (model == null)
            throw new IOException($"Could not load {name}{extension}: {RgpreBindings.GetLastErrorMessage()}");
        return ModelObject.CreateViewerObject(extension.Substring(1) + "_" + name, model);
    }

    public List<GameObject> LoadROB(string name, string paletteName)
    {
        EnsurePalette(paletteName);
        var objects = new List<GameObject>();
        foreach (var segment in Models.ReadArchive(name))
            objects.Add(ModelObject.CreateViewerObject(segment.name, segment.model));
        return objects;
    }

    public List<GameObject> LoadArea(string areaName, string paletteName, string terrainName, int worldId = -1)
    {
        EnsureUnused();
        var paths = Game.pathManager;
        string MapPath(string name, string extension) => string.IsNullOrEmpty(name)
            ? string.Empty : Path.Combine(paths.GetMapsFolder(), name + extension);

        Open(worldId >= 0
            ? RgpreBindings.OpenWorld(paths.GetRootFolder(), worldId)
            : RgpreBindings.OpenWorldExplicit(paths.GetRootFolder(), MapPath(areaName, ".RGM"),
                MapPath(terrainName, ".WLD"), PalettePath(paletteName)));

        var objects = new List<GameObject>();
        try
        {
            Map = new RGRGMFile();
            Models.Textures.FirstTexelKeyed = new RgmReader(World, Map).ReadFirstTexelKeyedImages();
            if (File.Exists(Path.Combine(paths.GetArtFolder(), areaName + ".ROB")))
            {
                try
                {
                    Models.ReadArchive(areaName);
                }
                catch (IOException error)
                {
                    // Individual model files may still be available.
                    Debug.LogWarning(error.Message);
                }
            }

            var scene = new AreaLoader(this);
            if (!string.IsNullOrEmpty(areaName))
            {
                scene.LoadActors(objects);
                scene.PlaceRgplObjects(objects);
            }
            if (!string.IsNullOrEmpty(terrainName))
                scene.LoadTerrain(objects);
            return objects;
        }
        catch
        {
            foreach (var obj in objects)
                UnityEngine.Object.Destroy(obj);
            Dispose();
            throw;
        }
    }

    private static string PalettePath(string name) => Path.Combine(Game.pathManager.GetArtFolder(), name + ".COL");

    private void EnsurePalette(string name)
    {
        if (World != IntPtr.Zero && palette != null && string.Equals(palette, name, StringComparison.OrdinalIgnoreCase))
            return;

        EnsureUnused();
        Open(RgpreBindings.OpenWorldExplicit(Game.pathManager.GetRootFolder(), "", "", PalettePath(name)));
        palette = name;
    }

    private void EnsureUnused()
    {
        if (disposed)
            throw new ObjectDisposedException(nameof(ModelLoader));
        if (World != IntPtr.Zero)
            throw new InvalidOperationException("Use a separate loader for each area or palette.");
    }

    private void Open(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            throw new IOException(RgpreBindings.GetLastErrorMessage());
        Models.World = handle;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (World != IntPtr.Zero)
            RgpreBindings.CloseWorld(World);
        ScriptedObjects.Clear();
        Map = null;
        Models.Clear();
    }
}
