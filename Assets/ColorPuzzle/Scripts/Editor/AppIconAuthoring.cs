#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace ColorPuzzle.Editor
{
    public static class AppIconAuthoring
    {
        [MenuItem("Color Puzzle/Set App Icon")]
        private static void Apply()
        {
            const string path = "Assets/ColorPuzzle/Images/AppIcon.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (icon == null) throw new System.InvalidOperationException("AppIcon.png did not import.");

            // The default covers all platforms; explicit desktop slots also replace
            // any existing platform-specific overrides in Mac/Windows/Linux builds.
#pragma warning disable CS0618
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon }, IconKind.Any);
            int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone, IconKind.Any);
            var icons = new Texture2D[sizes.Length];
            for (int i = 0; i < icons.Length; i++) icons[i] = icon;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, icons, IconKind.Any);
            AssetDatabase.SaveAssets();
            if (PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Unknown, IconKind.Any)[0] != icon)
                throw new System.InvalidOperationException("Default app icon was not saved.");
#pragma warning restore CS0618
            Debug.Log($"APP ICON CONFIGURED: {path} ({icon.width}x{icon.height}); default and {sizes.Length} desktop icon slots.");
        }
    }
}
#endif
