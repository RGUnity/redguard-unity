using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(PlayerMain), typeof(CharacterController))]
public class StandalonePlayerLoader : MonoBehaviour
{
    [SerializeField] private string animationRgmName = "START";
    [SerializeField] private string paletteName = "ISLAND";

    private PlayerMain playerMain;
    private ModelLoader loader;
    private IntPtr metadataWorld;
    private string rgmPath;
    private string palettePath;
    private readonly List<Component> ownedManagers = new List<Component>();

    private void Awake()
    {
        playerMain = GetComponent<PlayerMain>();
        playerMain.enabled = false;
    }

    private void Start()
    {
        if (!PrepareManagersAndPaths())
            return;

        try
        {
            loader = new ModelLoader();
            loader.LoadArea(string.Empty, paletteName, string.Empty);
            LoadAnimationMetadata();
            var cyrusData = new RgmData.RGMMPOBItem
            {
                id = 0x1337,
                type = RgmData.ObjectType.object_3d,
                isActive = 1,
                scriptName = "CYRUS",
                modelName = "CYRUS"
            };

            RGObjectStore.AddPlayer(loader, cyrusData);
            var cyrus = RGObjectStore.GetPlayer();
            if (cyrus == null || cyrus.animations == null
                || cyrus.GetComponent<SkinnedMeshRenderer>()?.sharedMesh == null)
                throw new InvalidOperationException("Cyrus mesh or animation data could not be loaded.");

            playerMain.enabled = true;
            Debug.Log("Cyrus ready. No area actors or terrain were loaded.");
        }
        catch (Exception exception)
        {
            Debug.LogError("[PlayerAnimationTest] Could not load Cyrus: " + exception.Message);
            CloseMetadataContext();
            loader?.Dispose();
            loader = null;
        }
    }

    private bool PrepareManagersAndPaths()
    {
        Game.configManager = GetOrAdd(Game.configManager);
        Game.pathManager = GetOrAdd(Game.pathManager);
        Game.inputManager = GetOrAdd(Game.inputManager);

        if (string.IsNullOrWhiteSpace(Game.Config.redguardPath))
            Game.configManager.InitializeConfig();

        if (string.IsNullOrWhiteSpace(Game.Config.redguardPath)
            || !Game.pathManager.ValidatePath(Game.Config.redguardPath))
        {
            Debug.LogError("[PlayerAnimationTest] Configure Game.Config.redguardPath first.");
            return false;
        }

        rgmPath = Path.Combine(Game.pathManager.GetMapsFolder(), animationRgmName + ".RGM");
        palettePath = Path.Combine(Game.pathManager.GetArtFolder(), paletteName + ".COL");
        if (!File.Exists(rgmPath) || !File.Exists(palettePath))
        {
            Debug.LogError("[PlayerAnimationTest] Missing animation RGM or palette: " + rgmPath + " / " + palettePath);
            return false;
        }

        return true;
    }

    private T GetOrAdd<T>(T manager) where T : Component
    {
        if (manager == null)
            manager = FindAnyObjectByType<T>();
        if (manager != null)
            return manager;

        manager = gameObject.AddComponent<T>();
        ownedManagers.Add(manager);
        return manager;
    }

    private void LoadAnimationMetadata()
    {
        metadataWorld = RgpreBindings.OpenWorldExplicit(
            Game.pathManager.GetRootFolder(), rgmPath, string.Empty, palettePath);
        if (metadataWorld == IntPtr.Zero)
            throw new IOException("Could not open the animation RGM: " + RgpreBindings.GetLastErrorMessage());

        try
        {
            var rgmData = loader.Map;
            new RgmReader(metadataWorld, rgmData, loader.Models.Textures).ReadActors();
            if (!rgmData.RAHD.dict.ContainsKey("CYRUS"))
                throw new InvalidOperationException("The RGM does not contain Cyrus animation metadata.");

            RGRGMAnimStore.ReadAnim(rgmData);
            if (!RGRGMAnimStore.Anims.TryGetValue("CYRUS", out var animations)
                || animations.RAANItems.Count == 0 || animations.RAGRItems.Count == 0)
                throw new InvalidOperationException("Cyrus animation metadata is incomplete.");
        }
        finally
        {
            CloseMetadataContext();
        }
    }

    private void OnDestroy()
    {
        if (playerMain != null)
            playerMain.enabled = false;
        CloseMetadataContext();
        loader?.Dispose();

        if (ownedManagers.Contains(Game.configManager))
            Game.configManager = null;
        if (ownedManagers.Contains(Game.pathManager))
            Game.pathManager = null;
        if (ownedManagers.Contains(Game.inputManager))
            Game.inputManager = null;
        foreach (var manager in ownedManagers)
            Destroy(manager);
    }

    private void CloseMetadataContext()
    {
        if (metadataWorld != IntPtr.Zero)
        {
            RgpreBindings.CloseWorld(metadataWorld);
            metadataWorld = IntPtr.Zero;
        }
    }
}