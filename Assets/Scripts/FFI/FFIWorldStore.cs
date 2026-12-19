using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class FFIWorldStore
{
    public struct WorldData
    {
        public int worldId;
        public string RGM;
        public string WLD;
        public string COL;
        public string skyBoxGXA;
        public string skyBoxBSI;
        public string sunImage;
        public string loadScreen;
        internal int skyLevel, skyScale, skySpeed;
        internal int sunAngle, sunSkew, sunScale;
        internal Color32 fogColor, sunTint;
    }

    private static Dictionary<int, WorldData> cachedWorldList;
    private static string cachedPath;

    public static Dictionary<int, WorldData> GetWorldList()
    {
        string path = Path.Combine(Game.pathManager.GetRootFolder(), "WORLD.INI");
        if (cachedWorldList != null && cachedPath == path)
            return cachedWorldList;

        if (!File.Exists(path))
        {
            Debug.LogWarning("[FFI] WORLD.INI not found: " + path);
            return new Dictionary<int, WorldData>();
        }

        cachedWorldList = ParseWorlds(File.ReadLines(path));
        cachedPath = path;
        return cachedWorldList;
    }

    internal static Dictionary<int, WorldData> ParseWorlds(IEnumerable<string> lines)
    {
        var worlds = new Dictionary<int, WorldData>();
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '[')
                continue;

            int eqIndex = line.IndexOf('=');
            if (eqIndex < 0)
                continue;

            string key = line.Substring(0, eqIndex).Trim();
            string val = line.Substring(eqIndex + 1).Trim();

            // Parse indexed keys like world_map[1]
            int bracketOpen = key.IndexOf('[');
            if (bracketOpen < 0)
                continue;

            int bracketClose = key.IndexOf(']', bracketOpen);
            if (bracketClose < 0)
                continue;

            if (!int.TryParse(key.Substring(bracketOpen + 1, bracketClose - bracketOpen - 1), out int worldIndex))
                continue;

            string memberName = key.Substring(0, bracketOpen).Trim().ToLowerInvariant();

            if (!worlds.TryGetValue(worldIndex, out WorldData w))
            {
                w = new WorldData
                {
                    worldId = worldIndex,
                    RGM = string.Empty,
                    WLD = string.Empty,
                    COL = string.Empty,
                    skyBoxGXA = string.Empty,
                    skyBoxBSI = string.Empty,
                    sunImage = string.Empty,
                    loadScreen = string.Empty,
                    fogColor = new Color32(0, 0, 0, 255),
                    sunTint = new Color32(255, 255, 200, 255)
                };
            }

            switch (memberName)
            {
                case "world_map":
                    w.RGM = ToUpperStem(val);
                    break;
                case "world_world":
                    w.WLD = ToUpperStem(val);
                    break;
                case "world_palette":
                    w.COL = ToUpperStem(val);
                    break;
                case "world_sky":
                    w.skyBoxGXA = ToUpperStem(val);
                    break;
                case "world_skyfx":
                    w.skyBoxBSI = ToUpperStem(val);
                    break;
                case "world_sunimg":
                    w.sunImage = ToUpperStem(val);
                    break;
                case "world_skylevel": int.TryParse(val, out w.skyLevel); break;
                case "world_skyscale": int.TryParse(val, out w.skyScale); break;
                case "world_skyspeed": int.TryParse(val, out w.skySpeed); break;
                case "world_sunangle": int.TryParse(val, out w.sunAngle); break;
                case "world_sunskew": int.TryParse(val, out w.sunSkew); break;
                case "world_sunscale": int.TryParse(val, out w.sunScale); break;
                case "world_sunimgrgb": w.sunTint = ParseRgb(val, w.sunTint); break;
                case "world_fogrgb": w.fogColor = ParseRgb(val, w.fogColor); break;
                case "world_flash_filename":
                    w.loadScreen = ToUpperStem(val);
                    break;
            }

            worlds[worldIndex] = w;
        }

        return worlds;
    }

    private static Color32 ParseRgb(string value, Color32 fallback)
    {
        var parts = value.Split(',');
        return parts.Length == 3 && byte.TryParse(parts[0], out byte r)
            && byte.TryParse(parts[1], out byte g) && byte.TryParse(parts[2], out byte b)
            ? new Color32(r, g, b, 255) : fallback;
    }

    public static void ClearCache()
    {
        cachedWorldList = null;
    }

    public static bool TryFindWorldId(string rgm, string wld, string col, out int worldId)
    {
        foreach (var world in GetWorldList().Values)
        {
            if (string.Equals(world.RGM, rgm, StringComparison.OrdinalIgnoreCase)
                && string.Equals(world.WLD ?? string.Empty, wld ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                && string.Equals(world.COL, col, StringComparison.OrdinalIgnoreCase))
            {
                worldId = world.worldId;
                return true;
            }
        }

        worldId = -1;
        return false;
    }

    public static bool TryFindAnyWorldIdForPalette(string col, out int worldId)
    {
        foreach (var world in GetWorldList().Values)
        {
            if (string.Equals(world.COL, col, StringComparison.OrdinalIgnoreCase))
            {
                worldId = world.worldId;
                return true;
            }
        }

        worldId = -1;
        return false;
    }

    private static string ToUpperStem(string path)
        => FFIPathUtils.NormalizeModelName(path);
}
