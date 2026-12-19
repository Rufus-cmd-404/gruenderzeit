using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace Gruenderzeit.EditorTools
{
    /// <summary>
    /// Backt alle benötigten Zeichen fest in die UI-Schrift. Mit dynamischer Schrift fehlten Zeichen in der EXE
    /// bei einem Teil der Starts oder waren verzerrt.
    /// </summary>
    public static class FontBaker
    {
        public const string SourcePath = "Assets/UI/Fonts/Inter-Regular.otf";
        public const string AssetPath = "Assets/UI/Fonts/InterUI.asset";
        const string Extra = "–—‘’‚“”„•…€→←↑↓×▲▼";

        static string Characters()
        {
            var sb = new StringBuilder();
            for (int c = 0x20; c <= 0x7E; c++) sb.Append((char)c);
            for (int c = 0xA0; c <= 0x17F; c++) if (c != 0x149) sb.Append((char)c); // 0x149 ist veraltet und fehlt in Inter
            return sb.Append(Extra).ToString();
        }

        public static void Ensure()
        {
            if (AssetDatabase.LoadAssetAtPath<FontAsset>(AssetPath) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            if (font == null) throw new System.InvalidOperationException("Schrift fehlt: " + SourcePath);
            var asset = FontAsset.CreateFontAsset(font, 40, 5, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.TryAddCharacters(Characters(), out string missing);
            if (!string.IsNullOrEmpty(missing)) throw new System.InvalidOperationException("Zeichen fehlen in der Schrift: " + missing);
            asset.name = "InterUI";
            AssetDatabase.CreateAsset(asset, AssetPath);
            asset.atlasTexture.name = "InterUI Atlas";
            asset.material.name = "InterUI Material";
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset("Assets/UI/Theme.tss", ImportAssetOptions.ForceUpdate);
        }
    }
}
