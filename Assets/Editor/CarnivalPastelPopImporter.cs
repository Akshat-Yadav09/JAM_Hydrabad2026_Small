using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns the PastelPop UI kit's PNGs into UI sprites with their nine-slice borders.
/// Run from Tools > Carnival > Set Up PastelPop Sprites. Safe to run again.
/// </summary>
public static class CarnivalPastelPopImporter
{
    private const string KitRoot = "Assets/PastelPop_UI_Kit_v1.0/PastelPop_UI_Kit_v1.0";
    private const string MarginsFile = KitRoot + "/Nine_Slice/nine_slice_margins.json";

    // The kit is drawn for a 1280x720 screen and the game's canvases use 1920x1080.
    private const float CanvasScale = 1.5f;

    // Folder, and how many image pixels make one pixel of the kit's 1280x720 design.
    private static readonly (string folder, int scale)[] Folders =
    {
        ("PNG/2x", 2),
        ("Nine_Slice/2x", 2),
        ("Icons/PNG/24px", 1),
        ("Icons/PNG/32px", 1),
        ("Icons/PNG/48px", 2),
        ("Icons/PNG/64px", 2),
        ("Icons/PNG/96px", 3),
        ("Example_Screens", 1),
    };

    [MenuItem("Tools/Carnival/Set Up PastelPop Sprites")]
    public static void SetUp()
    {
        if (!File.Exists(MarginsFile))
        {
            Debug.LogError($"PastelPop kit not found: {MarginsFile} is missing.");
            return;
        }

        Dictionary<string, Vector4> borders = ReadBorders();
        var files = new List<(string path, int scale)>();
        foreach (var (folder, scale) in Folders)
        {
            string fullFolder = $"{KitRoot}/{folder}";
            if (!Directory.Exists(fullFolder))
                continue;

            foreach (string file in Directory.GetFiles(fullFolder, "*.png", SearchOption.AllDirectories))
                files.Add((file.Replace('\\', '/'), scale));
        }

        int changed = 0;
        bool cancelled = false;
        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < files.Count && !cancelled; i++)
            {
                var (path, scale) = files[i];
                cancelled = EditorUtility.DisplayCancelableProgressBar(
                    "Setting up PastelPop sprites", Path.GetFileName(path), (float)i / files.Count);

                borders.TryGetValue(Path.GetFileNameWithoutExtension(path), out Vector4 border);
                if (!cancelled && Apply(path, scale, border * scale))
                    changed++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
        }

        Debug.Log($"PastelPop sprites: {changed} of {files.Count} images changed" +
                  (cancelled ? " before you cancelled. Run it again to finish." : "."));
    }

    private static bool Apply(string path, int scale, Vector4 border)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            return false;

        var before = new TextureImporterSettings();
        importer.ReadTextureSettings(before);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)SpriteImportMode.Single;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spritePixelsPerUnit = 100f * scale / CanvasScale;
        settings.spriteBorder = border;
        settings.mipmapEnabled = false;
        settings.alphaIsTransparency = true;
        settings.wrapMode = TextureWrapMode.Clamp;
        settings.npotScale = TextureImporterNPOTScale.None;

        if (TextureImporterSettings.Equal(before, settings)
            && importer.textureCompression == TextureImporterCompression.Uncompressed
            && importer.maxTextureSize == 4096)
            return false;

        importer.SetTextureSettings(settings);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 4096; // the 2x backgrounds are wider than the 2048 default
        importer.SaveAndReimport();
        return true;
    }

    // Sprite name -> border in 1x pixels, in Unity's order (left, bottom, right, top).
    private static Dictionary<string, Vector4> ReadBorders()
    {
        var borders = new Dictionary<string, Vector4>();
        string json = File.ReadAllText(MarginsFile);

        foreach (Match entry in Regex.Matches(json,
                     "\"(?<name>[^\"]+)\"\\s*:\\s*\\{[^{}]*\"margins_1x\"\\s*:\\s*\\{(?<margins>[^}]*)\\}"))
        {
            string margins = entry.Groups["margins"].Value;
            borders[entry.Groups["name"].Value] = new Vector4(
                Side(margins, "left"), Side(margins, "bottom"), Side(margins, "right"), Side(margins, "top"));
        }

        return borders;
    }

    private static float Side(string margins, string side)
    {
        Match value = Regex.Match(margins, "\"" + side + "\"\\s*:\\s*([0-9.]+)");
        return value.Success ? float.Parse(value.Groups[1].Value, CultureInfo.InvariantCulture) : 0f;
    }
}
