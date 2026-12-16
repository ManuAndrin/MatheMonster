using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using System.IO;

public static class GenerateGabaritoTMPFontAsset
{
    private const string SourceFontPath = "Assets/Prefabs/Fonts/Gabarito-Medium.ttf";
    private const string OutputFolder = "Assets/Resources/Fonts";
    private const string OutputPath = OutputFolder + "/Gabarito-Medium SDF.asset";
    private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

    [MenuItem("MatheMonster/Generate Gabarito TMP Font Asset")]
    public static void Generate()
    {
        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            Debug.LogError("Could not find Gabarito Medium at " + SourceFontPath);
            return;
        }

        Directory.CreateDirectory(OutputFolder);

        // Build the asset as Dynamic from the start. Switching a Static asset
        // to Dynamic after creation can leave its atlas data in an invalid state.
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            90,
            9,
            GlyphRenderMode.SDFAA,
            1024,
            1024,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null)
        {
            Debug.LogError("TextMesh Pro could not create a dynamic font asset from Gabarito Medium.");
            return;
        }

        fontAsset.name = "Gabarito-Medium SDF";

        // Delete the previous generated file even if Unity can no longer deserialize it.
        if (File.Exists(OutputPath))
            AssetDatabase.DeleteAsset(OutputPath);

        AssetDatabase.CreateAsset(fontAsset, OutputPath);

        // Add the glyph used to indicate that a ball label continues.
        if (!fontAsset.TryAddCharacters("›", out string missingCharacters))
            Debug.LogWarning("Could not add the continuation marker to Gabarito: " + missingCharacters);

        // TMP font assets reference their material and atlas texture as
        // sub-assets. Persist every generated atlas, not just the font object.
        if (fontAsset.material != null)
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

        Texture2D[] atlasTextures = fontAsset.atlasTextures;
        if (atlasTextures != null)
        {
            foreach (Texture2D atlasTexture in atlasTextures)
            {
                if (atlasTexture != null)
                    AssetDatabase.AddObjectToAsset(atlasTexture, fontAsset);
            }
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);

        // Verify the saved asset after reimport. This catches the missing-atlas
        // condition that previously caused TMP MissingReferenceExceptions.
        TMP_FontAsset savedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputPath);
        if (savedFont == null || savedFont.material == null ||
            savedFont.atlasTextures == null || savedFont.atlasTextures.Length == 0 ||
            savedFont.atlasTextures[0] == null)
        {
            Debug.LogError("Gabarito TMP asset was created but its atlas did not survive reimport. Do not use it; check the Console.");
            return;
        }

        // Make Gabarito Medium the project-wide TMP default as well, so
        // dynamically-created and default-styled TMP text uses the same face.
        TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
        if (settings != null)
        {
            SerializedObject serializedSettings = new SerializedObject(settings);
            SerializedProperty defaultFont = serializedSettings.FindProperty("m_defaultFontAsset");
            if (defaultFont != null)
            {
                defaultFont.objectReferenceValue = savedFont;
                serializedSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(settings);
            }
            else
            {
                Debug.LogWarning("Could not find m_defaultFontAsset in TMP Settings; Gabarito is still assigned directly to ball and hover text.");
            }
        }
        else
        {
            Debug.LogWarning("Could not find TMP Settings at " + TmpSettingsPath + "; Gabarito is still assigned directly to ball and hover text.");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Gabarito Medium TMP font asset is valid and assigned as the project default: " + OutputPath);
    }
}
