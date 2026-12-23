using System;
using System.IO;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

// Glide projection, palette and sun rules:
// https://michidk.github.io/redguard-preservation/engine/sky.html
internal sealed class WorldSky : MonoBehaviour
{
    private Material previous, material;
    private Texture2D clouds, sun;
    private TextureStore textures;
    private static readonly TextureOptions skyOptions = new TextureOptions(FilterMode.Bilinear, TextureWrapMode.Repeat, true);

    internal static void Apply(GameObject owner, TextureStore textures, int worldId, string rgm, string wld, string col)
    {
        if (worldId < 0 && !FFIWorldStore.TryFindWorldId(rgm, wld, col, out worldId))
            return;
        if (FFIWorldStore.GetWorldList().TryGetValue(worldId, out var world))
            Apply(owner, textures, world);
    }

    internal static void Apply(GameObject owner, TextureStore textures, FFIWorldStore.WorldData world)
    {
        if (string.IsNullOrEmpty(world.skyBoxBSI) && string.IsNullOrEmpty(world.sunImage))
            return;

        if (SkyDisabled()) return;

        var shader = Resources.Load<Shader>("WorldSky");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("Redguard world sky shader unavailable.");
            return;
        }

        var sky = owner.GetComponent<WorldSky>() ?? owner.AddComponent<WorldSky>();
        sky.Clear();
        sky.textures = textures;
        sky.previous = RenderSettings.skybox;
        sky.material = new Material(shader) { name = "Redguard world sky" };
        try
        {
            if (!string.IsNullOrEmpty(world.skyBoxBSI))
                sky.LoadClouds(world);
            if (!string.IsNullOrEmpty(world.sunImage))
                sky.LoadSun(world);

            if (sky.clouds == null && sky.sun == null)
            {
                sky.Clear();
                return;
            }

            sky.material.SetVector("_FogRgb", (Color)world.fogColor);
            RenderSettings.skybox = sky.material;
        }
        catch
        {
            sky.Clear();
            throw;
        }
    }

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

    private static string AssetPath(string stem, string extension)
    {
        string path = FFIPathUtils.ResolveFile(Game.pathManager.GetArtFolder(), stem, extension);
        if (path == null)
            throw new FileNotFoundException(stem + extension);
        return path;
    }

    private void LoadClouds(FFIWorldStore.WorldData world)
    {
        try
        {
            var image = textures.LoadBsi(AssetPath(world.skyBoxBSI, ".BSI"),
                AssetPath(world.skyBoxBSI, ".COL"), BsiColorMode.Palette, skyOptions);
            clouds = image.Texture;
            material.SetTexture("_Clouds", clouds);
            material.SetVector("_Plane", new Vector4(world.skyLevel == 0 ? -3500 : world.skyLevel,
                world.skyScale == 0 ? 2000 : world.skyScale, clouds.width, clouds.height));

            float direction = new System.Random().Next(2048) * (2f * Mathf.PI / 2048f);
            float speed = (world.skySpeed & 255) / 16f;
            material.SetVector("_Motion", new Vector4(Mathf.Sin(direction) * speed,
                Mathf.Cos(direction) * speed, Time.time, 0));
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"Cannot load sky {world.skyBoxBSI}: {ex.Message}");
        }
    }

    private void LoadSun(FFIWorldStore.WorldData world)
    {
        try
        {
            var image = textures.LoadBsi(AssetPath(world.sunImage, ".BSI"), null,
                BsiColorMode.IndexMask, skyOptions);
            sun = image.Texture;
            material.SetTexture("_Sun", sun);
            material.SetVector("_SunTint", (Color)world.sunTint);
            float scale = (world.sunScale == 0 ? 12800 : world.sunScale) / 100f * image.Scale;
            material.SetVector("_SunSize", new Vector4(sun.width * scale, sun.height * scale, 0, 0));
            material.SetVector("_SunCenter", SunCenter(world.sunAngle, world.sunSkew));
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"Cannot load sun {world.sunImage}: {ex.Message}");
        }
    }

    internal static Vector3 SunCenter(int angle, int skew)
    {
        const float radians = 2f * Mathf.PI / 2048f;
        // The scene transform reverses the engine's downward Y axis.
        return new Vector3(-(int)(16000 * Mathf.Sin(angle * radians)),
            (int)(16000 * Mathf.Cos(angle * radians)), -(int)(16000 * Mathf.Sin(skew * radians)));
    }

    private void OnDestroy() => Clear();

    internal void Clear()
    {
        if (material == null) return;
        if (RenderSettings.skybox == material)
            RenderSettings.skybox = previous;
        Destroy(material);
        // The area's texture store owns these images; other consumers may share them.
        previous = material = null;
        clouds = sun = null;
        textures = null;
    }
}
