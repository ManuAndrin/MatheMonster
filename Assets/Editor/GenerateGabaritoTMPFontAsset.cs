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
    private const string AtlasPath = OutputFolder + "/Gabarito-Medium SDF Atlas.asset";
    private const string MaterialPath = OutputFolder + "/Gabarito-Medium SDF Material.mat";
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

        // Keep the atlas and material as independent assets. This avoids
        // Unity losing TMP's atlas references when importing font sub-assets.
        AssetDatabase.DeleteAsset(OutputPath);
        AssetDatabase.DeleteAsset(AtlasPath);
        AssetDatabase.DeleteAsset(MaterialPath);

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

        Texture2D[] generatedAtlases = fontAsset.atlasTextures;
        Material generatedMaterial = fontAsset.material;
        if (generatedAtlases == null || generatedAtlases.Length == 0 ||
            generatedAtlases[0] == null || generatedMaterial == null)
        {
            Debug.LogError("TextMesh Pro generated Gabarito without a usable atlas or material.");
            Object.DestroyImmediate(fontAsset);
            return;
        }

        Texture2D atlas = generatedAtlases[0];
        atlas.name = "Gabarito-Medium SDF Atlas";
        atlas.hideFlags = HideFlags.None;

        generatedMaterial.name = "Gabarito-Medium SDF Material";
        generatedMaterial.hideFlags = HideFlags.None;
        generatedMaterial.SetTexture(ShaderUtilities.ID_MainTex, atlas);

        fontAsset.name = "Gabarito-Medium SDF";
        fontAsset.hideFlags = HideFlags.None;
        fontAsset.atlasTextures = new[] { atlas };
        fontAsset.material = generatedMaterial;

        // Persist dependencies first, then the font asset that references them.
        AssetDatabase.CreateAsset(atlas, AtlasPath);
        AssetDatabase.CreateAsset(generatedMaterial, MaterialPath);
        AssetDatabase.CreateAsset(fontAsset, OutputPath);
        AssetDatabase.SaveAssets();

        // Include the continuation marker used by shortened ball labels.
        if (!fontAsset.TryAddCharacters("›", out string missingCharacters))
            Debug.LogWarning("Could not add the continuation marker to Gabarito: " + missingCharacters);

        EditorUtility.SetDirty(fontAsset);
        EditorUtility.SetDirty(atlas);
        EditorUtility.SetDirty(generatedMaterial);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);

        TMP_FontAsset savedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputPath);
        if (savedFont == null || savedFont.material == null ||
            savedFont.atlasTextures == null || savedFont.atlasTextures.Length == 0 ||
            savedFont.atlasTextures[0] == null ||
            savedFont.material.GetTexture(ShaderUtilities.ID_MainTex) == null)
        {
            Debug.LogError("Gabarito TMP asset failed its post-import atlas/material validation. Do not use it.");
            return;
        }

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
                Debug.LogWarning("Could not find m_defaultFontAsset in TMP Settings. Gabarito remains assigned directly to ball and hover text.");
            }
        }
        else
        {
            Debug.LogWarning("Could not find TMP Settings at " + TmpSettingsPath + ". Gabarito remains assigned directly to ball and hover text.");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Gabarito Medium TMP font asset generated and validated: " + OutputPath);
    }
}
