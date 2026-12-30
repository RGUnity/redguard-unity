using System;
using System.IO;
using UnityEngine;

// Glide projection, palette and sun rules:
// https://michidk.github.io/redguard-preservation/engine/sky.html
internal sealed class WorldSky : MonoBehaviour
{
    private static readonly TextureOptions skyOptions = new TextureOptions(FilterMode.Bilinear, TextureWrapMode.Repeat, true);
    private Material previous, material;

    internal static void Apply(GameObject owner, TextureStore textures, int worldId, string rgm, string wld, string col)
    {
        if (worldId < 0 && !FFIWorldStore.TryFindWorldId(rgm, wld, col, out worldId))
            return;
        if (FFIWorldStore.GetWorldList().TryGetValue(worldId, out var world))
            Apply(owner, textures, world);
    }

    internal static void Apply(GameObject owner, TextureStore textures, FFIWorldStore.WorldData world)
    {
        Clear(owner);
        if (SkyDisabled()) return;

        var clouds = Load(textures, world.skyBoxBSI, true).Texture;
        var (sun, sunImageScale) = Load(textures, world.sunImage, false);
        if (clouds == null && sun == null) return;

        var shader = Resources.Load<Shader>("WorldSky");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("Redguard world sky shader unavailable.");
            return;
        }

        var material = new Material(shader) { name = "Redguard world sky" };
        material.SetVector("_FogRgb", (Color)world.fogColor);
        if (clouds != null)
        {
            material.SetTexture("_Clouds", clouds);
            material.SetVector("_Plane", new Vector4(world.skyLevel == 0 ? -3500 : world.skyLevel,
                world.skyScale == 0 ? 2000 : world.skyScale, clouds.width, clouds.height));

            float direction = UnityEngine.Random.Range(0, 2048) * AngleStep;
            float speed = (world.skySpeed & 255) / 16f;
            material.SetVector("_Motion", new Vector4(Mathf.Sin(direction) * speed,
                Mathf.Cos(direction) * speed, Time.time, 0));
        }
        if (sun != null)
        {
            material.SetTexture("_Sun", sun);
            material.SetVector("_SunTint", (Color)world.sunTint);
            float scale = (world.sunScale == 0 ? 12800 : world.sunScale) / 100f * sunImageScale;
            material.SetVector("_SunSize", new Vector4(sun.width * scale, sun.height * scale, 0, 0));
            // The scene transform reverses the engine's downward Y axis.
            material.SetVector("_SunCenter", new Vector3(
                -(int)(16000 * Mathf.Sin(world.sunAngle * AngleStep)),
                (int)(16000 * Mathf.Cos(world.sunAngle * AngleStep)),
                -(int)(16000 * Mathf.Sin(world.sunSkew * AngleStep))));
        }

        if (!owner.TryGetComponent(out WorldSky sky))
            sky = owner.AddComponent<WorldSky>();
        sky.previous = RenderSettings.skybox;
        RenderSettings.skybox = sky.material = material;
    }

    internal static void Clear(GameObject owner)
    {
        if (owner.TryGetComponent(out WorldSky sky))
            sky.OnDestroy();
    }

    // The engine measures angles in 2048 steps per turn.
    private const float AngleStep = 2f * Mathf.PI / 2048f;

    private static bool SkyDisabled()
    {
        string path = Path.Combine(Game.pathManager.GetRootFolder(), "SYSTEM.INI");
        if (!File.Exists(path)) return false;
        bool engine = false;
        foreach (string line in File.ReadLines(path))
        {
            string entry = line.Split(';')[0].Trim();
            if (entry.StartsWith("["))
                engine = entry.Equals("[xngine]", StringComparison.OrdinalIgnoreCase);
            if (!engine) continue;
            int separator = entry.IndexOf('=');
            if (separator > 0 && entry.Substring(0, separator).Trim().Equals("sky_disable", StringComparison.OrdinalIgnoreCase))
                return entry.Substring(separator + 1).Trim() == "1";
        }
        return false;
    }

    // The sky is paletted; the sun's raw indices are its opacity.
    private static (Texture2D Texture, float Scale) Load(TextureStore textures, string stem, bool paletted)
    {
        if (string.IsNullOrEmpty(stem)) return default;
        try
        {
            return textures.LoadBsi(AssetPath(stem, ".BSI"), paletted ? AssetPath(stem, ".COL") : null, skyOptions);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"Cannot load sky image {stem}: {ex.Message}");
            return default;
        }
    }

    private static string AssetPath(string stem, string extension)
        => FFIPathUtils.ResolveFile(Game.pathManager.GetArtFolder(), stem, extension)
            ?? throw new FileNotFoundException(stem + extension);

    // The area's texture store owns the images; only the material is ours.
    private void OnDestroy()
    {
        if (material == null) return;
        if (RenderSettings.skybox == material)
            RenderSettings.skybox = previous;
        Destroy(material);
        previous = material = null;
    }
}
