using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using LabSorting.Sorting;

/// <summary>Rebuildable model renders shared by inventory, item checklist and rack labels.</summary>
public static class MechanicItemSpriteSheet
{
    public const string SheetPath = "Assets/_Auto_Mechanic_Sort/Art/UI/New UI/Sprites/Gameplay/Mechanic Item Renders.png";
    const int Cell = 256, Columns = 8, Gutter = 8;

    [MenuItem("Auto Mechanic/UI/Rebuild Item Sprite Sheet")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Build in Edit Mode.");
        var session = UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        if (!session) throw new InvalidOperationException("Open the mechanic gameplay scene first.");
        var groups = session.items.Where(i => i && i.definition && i.visual)
            .GroupBy(i => i.definition).OrderBy(g => g.Key.id, StringComparer.Ordinal).ToArray();
        var definitions = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/_Auto_Mechanic_Sort" })
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        if (groups.Length != definitions.Length || definitions.Any(d => !groups.Any(g => g.Key == d)))
            throw new InvalidOperationException("Every gameplay definition must have a scene model before rebuilding.");
        int height = Mathf.CeilToInt(groups.Length / (float)Columns) * Cell;
        var sheet = new Texture2D(Columns * Cell, height, TextureFormat.RGBA32, false);
        sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
        var rects = new List<SpriteRect>();
        try
        {
            for (int i = 0; i < groups.Length; i++)
            {
                var definition = groups[i].Key;
                var source = groups[i].First().visual;
                var clone = UnityEngine.Object.Instantiate(source.gameObject);
                clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clone.SetActive(true);
                var preview = new PreviewRenderUtility();
                Texture2D render = null;
                try
                {
                    preview.AddSingleGO(clone);
                    var renderers = clone.GetComponentsInChildren<Renderer>();
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                    var camera = preview.camera;
                    camera.orthographic = true;
                    camera.transform.rotation = Quaternion.LookRotation(-new Vector3(1, .7f, -1).normalized);
                    float extent = 0;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var v = Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                            (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                        var local = Quaternion.Inverse(camera.transform.rotation) * v;
                        extent = Mathf.Max(extent, Mathf.Abs(local.x), Mathf.Abs(local.y));
                    }
                    float distance = Mathf.Max(2, bounds.size.magnitude * 3);
                    camera.transform.position = bounds.center - camera.transform.forward * distance;
                    camera.orthographicSize = Mathf.Max(.001f, extent) / .85f;
                    camera.nearClipPlane = .001f;
                    camera.farClipPlane = distance + bounds.size.magnitude * 2 + 10;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = Color.clear;
                    preview.lights[0].intensity = 1.4f;
                    preview.lights[1].intensity = 1.1f;
                    preview.ambientColor = new Color(.65f, .65f, .65f);
                    preview.BeginPreview(new Rect(0, 0, Cell - Gutter * 2, Cell - Gutter * 2), GUIStyle.none);
                    preview.Render(true);
                    var rendered = (RenderTexture)preview.EndPreview();
                    var previousTarget = RenderTexture.active;
                    var tile = RenderTexture.GetTemporary(Cell - Gutter * 2, Cell - Gutter * 2, 0, RenderTextureFormat.ARGB32);
                    try
                    {
                        Graphics.Blit(rendered, tile);
                        RenderTexture.active = tile;
                        render = new Texture2D(tile.width, tile.height, TextureFormat.RGBA32, false);
                        render.ReadPixels(new Rect(0, 0, tile.width, tile.height), 0, 0);
                        render.Apply();
                    }
                    finally { RenderTexture.active = previousTarget; RenderTexture.ReleaseTemporary(tile); }
                    int x = i % Columns * Cell, y = height - (i / Columns + 1) * Cell;
                    sheet.SetPixels(x + Gutter, y + Gutter, render.width, render.height, render.GetPixels());
                    rects.Add(new SpriteRect { name = definition.id, rect = new Rect(x, y, Cell, Cell),
                        alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f), spriteID = GUID.Generate() });
                }
                finally
                {
                    if (render) UnityEngine.Object.DestroyImmediate(render);
                    preview.Cleanup();
                }
            }
            sheet.Apply();
            File.WriteAllBytes(SheetPath, sheet.EncodeToPNG());
        }
        finally { UnityEngine.Object.DestroyImmediate(sheet); }
        AssetDatabase.ImportAsset(SheetPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 100;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 2048;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var factories = new SpriteDataProviderFactories();
        factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var previous = provider.GetSpriteRects().ToDictionary(s => s.name, s => s.spriteID);
        foreach (var rect in rects) if (previous.TryGetValue(rect.name, out var id)) rect.spriteID = id;
        provider.SetSpriteRects(rects.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
            rects.Select(s => new SpriteNameFileIdPair(s.name, s.spriteID)));
        provider.Apply();
        importer.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
        foreach (var definition in definitions)
        {
            Undo.RecordObject(definition, "Assign shared item render");
            definition.icon = sprites[definition.id];
            EditorUtility.SetDirty(definition);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Item sprite sheet complete: {sprites.Count} renders; {definitions.Length} definitions assigned.");
    }
}
