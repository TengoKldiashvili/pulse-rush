using System.IO;
using UnityEditor;
using UnityEngine;

namespace PulseRush.Editor
{
    public static class ContentBuilder
    {
        const string Root = "Assets/PulseRush/Resources";
        [MenuItem("Pulse Rush/Prepare Passage Content")]
        public static void Prepare()
        {
            string panelPath = Root + "/Art/RoundedPanel.png";
            if (!File.Exists(panelPath))
            {
                var texture = NeonStyle.CreateMask();
                File.WriteAllBytes(panelPath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            foreach (var path in Directory.GetFiles(Root + "/Art", "*.png"))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = Path.GetFileName(path) == "Tile.png" ? 8 : Path.GetFileName(path) == "Bevel.png" ? 64 : 96;
                if (Path.GetFileName(path) == "RoundedPanel.png")
                {
                    importer.spritePixelsPerUnit = 100;
                    importer.spriteBorder = Vector4.one * NeonStyle.MaskRadius;
                    var spriteSettings = new TextureImporterSettings();
                    importer.ReadTextureSettings(spriteSettings);
                    spriteSettings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(spriteSettings);
                    importer.filterMode = FilterMode.Bilinear;
                    importer.wrapMode = TextureWrapMode.Clamp;
                }
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            Directory.CreateDirectory(Root + "/Patterns");
            var defaults = PatternCatalog.CreateDefaults();
            foreach (var item in defaults)
            {
                string path = Root + "/Patterns/" + item.patternId + ".asset";
                if (!File.Exists(path)) AssetDatabase.CreateAsset(item, path);
                else Object.DestroyImmediate(item);
            }
            AssetDatabase.Refresh();
            Directory.CreateDirectory(Root + "/Prefabs");
            var plans = Resources.LoadAll<PatternDefinition>("Patterns");
            var root = new GameObject("ObstacleGroup");
            try
            {
                var controller = root.AddComponent<ObstacleController>();
                PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/ObstacleGroup.prefab");
                foreach (var definition in plans)
                {
                    if (!PatternPlanner.IsValid(definition) || definition.kind < BarrierKind.Choke) continue;
                    controller.SetDefaultPattern(definition);
                    root.name = definition.kind.ToString();
                    string path = Root + "/Prefabs/" + definition.kind + ".prefab";
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
        }
    }
}
