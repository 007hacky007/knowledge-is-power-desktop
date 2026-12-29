// Batch-mode upgrade of the game's TextMesh Pro font and sprite assets with the upgrade code of Unity's own
// package, saved to disk (the player cannot upgrade them: the package does it in the editor only).
// Run: Unity -batchmode -nographics -quit -projectPath P -executeMethod KipTmpUpgrade.Run
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class KipTmpUpgrade
{
    public static void Run()
    {
        int fonts = 0, sprites = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" }))
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font == null) continue;
            font.ReadFontAssetDefinition();
            // the old creation settings are empty, which the upgrade reads as a bitmap font
            if (font.material != null && font.material.HasProperty("_GradientScale"))
            {
                var so = new SerializedObject(font);
                so.FindProperty("m_AtlasRenderMode").intValue = (int)GlyphRenderMode.SDFAA;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(font);
            fonts++;
            Debug.Log("KipTmpUpgrade: " + font.name + " version " + font.version + ", " + font.characterTable.Count + " characters");
        }
        foreach (var guid in AssetDatabase.FindAssets("t:TMP_SpriteAsset", new[] { "Assets" }))
        {
            var sprite = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (sprite == null) continue;
            sprite.UpdateLookupTables();
            EditorUtility.SetDirty(sprite);
            sprites++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("KipTmpUpgrade: " + fonts + " font assets, " + sprites + " sprite assets");
    }
}
