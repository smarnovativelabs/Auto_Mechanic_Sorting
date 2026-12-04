using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>Creates persistent, dynamic TMP assets with matching SDF materials from the supplied font family.</summary>
public static class GameFontAssetBuilder
{
    public const string FontRoot = "Assets/_Auto_Mechanic_Sort/Art/UI/New UI/Font";

    [MenuItem("Auto Mechanic/UI/Apply Fonts to Main Menu")]
    public static void ApplyMenuFonts()
    {
        const string menuPath = "Assets/_Auto_Mechanic_Sort/Scenes/MainMenu.unity";
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (scene.path != menuPath || scene.isDirty)
        {
            Debug.LogWarning("[GameFonts] Open and save MainMenu before applying its fonts.");
            return;
        }
        int count = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
        {
            if (text.font != null && AssetDatabase.GetAssetPath(text.font).StartsWith(FontRoot + "/")) continue;
            string oldName = text.font != null ? text.font.name : "";
            string weight = oldName.Contains("Black") ? "Black" : oldName.Contains("SemiBold") ? "SemiBold" :
                oldName.Contains("Bold") || (text.fontStyle & FontStyle.Bold) != 0 ? "Bold" : "Regular";
            Undo.RecordObject(text, "Use Roboto Condensed in Main Menu");
            text.font = AssetDatabase.LoadAssetAtPath<Font>(FontRoot + "/RobotoCondensed-" + weight + ".ttf");
            if (weight != "Regular") text.fontStyle &= FontStyle.Italic;
            PrefabUtility.RecordPrefabInstancePropertyModifications(text);
            EditorUtility.SetDirty(text);
            count++;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        int total = scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length);
        File.WriteAllText("Library/GameFonts.validation.txt", $"MainMenu: {total} text components; {count} prefab-instance font overrides updated. Other scenes and prefabs untouched.");
        Debug.Log("[GameFonts] MainMenu fonts applied, including prefab instance overrides.");
    }

    [Serializable] class Entry { public string weight; public string font; public string material; }
    [Serializable] class Manifest { public List<Entry> entries = new List<Entry>(); }

    [MenuItem("Auto Mechanic/UI/Build Roboto Condensed Font Assets")]
    public static void Build()
    {
        try
        {
            if (!AssetDatabase.IsValidFolder(FontRoot + "/TMP")) AssetDatabase.CreateFolder(FontRoot, "TMP");
            var assets = new Dictionary<string, TMP_FontAsset>();
            var manifest = new Manifest();
            foreach (string sourcePath in Directory.GetFiles(FontRoot, "*.ttf"))
            {
                string name = Path.GetFileNameWithoutExtension(sourcePath);
                string weight = name.Substring("RobotoCondensed-".Length);
                string assetPath = FontRoot + "/TMP/" + name + " SDF.asset";
                var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (asset == null)
                {
                    var source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath.Replace('\\', '/'));
                    asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                    if (asset == null) throw new InvalidOperationException("Could not create " + name);
                    asset.name = name + " SDF";
                    AssetDatabase.CreateAsset(asset, assetPath);
                    // Bake common UI characters; additional localized glyphs populate dynamically.
                    asset.TryAddCharacters(new string(Enumerable.Range(32, 95).Select(c => (char)c).ToArray()) + "\u00a0\u00a3\u00a5\u20ac\u2026\u2013\u2014\u00d7", out string missing);
                    foreach (var atlas in asset.atlasTextures)
                    {
                        atlas.name = asset.name + " Atlas";
                        if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, asset);
                        EditorUtility.SetDirty(atlas);
                    }
                    asset.material.name = asset.name + " Material";
                    AssetDatabase.CreateAsset(asset.material, FontRoot + "/TMP/" + asset.material.name + ".mat");
                    EditorUtility.SetDirty(asset);
                }
                assets.Add(weight, asset);
                manifest.entries.Add(new Entry { weight = weight, font = Reference(asset), material = Reference(asset.material) });
            }
            foreach (var asset in assets.Values)
            {
                // Preserve the actual face for normal text and use matching family faces for weight tags.
                asset.fontWeightTable[5].regularTypeface = assets["Medium"];
                asset.fontWeightTable[6].regularTypeface = assets["SemiBold"];
                asset.fontWeightTable[7].regularTypeface = assets["Bold"];
                asset.fontWeightTable[8].regularTypeface = assets["ExtraBold"];
                asset.fontWeightTable[9].regularTypeface = assets["Black"];
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/GameFonts.manifest.json", JsonUtility.ToJson(manifest, true));
            Debug.Log("[GameFonts] Created and saved " + assets.Count + " TMP fonts, atlas textures, matching materials and runtime font library.");
        }
        catch (Exception exception)
        {
            File.WriteAllText("Library/GameFonts.error.txt", exception.ToString());
            Debug.LogException(exception);
        }
    }

    static string Reference(UnityEngine.Object asset)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id);
        return "{fileID: " + id + ", guid: " + guid + ", type: 2}";
    }
}
