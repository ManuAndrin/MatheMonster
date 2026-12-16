using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class GenerateGabaritoTMPFontAsset
{
    private const string SourceFontPath = "Assets/Prefabs/Fonts/Gabarito-Medium.ttf";
    private const string OutputFolder = "Assets/Resources/Fonts";
    private const string OutputPath = OutputFolder + "/Gabarito-Medium SDF.asset";
    private const string LegacyAtlasPath = OutputFolder + "/Gabarito-Medium SDF Atlas.asset";
    private const string LegacyMaterialPath = OutputFolder + "/Gabarito-Medium SDF Material.mat";
    private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

    [MenuItem("MatheMonster/Generate Gabarito TMP Font Asset")]
    public static void Generate()
    {
        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            Debug.LogError("[Gabarito TMP] Source font not found: " + SourceFontPath);
            return;
        }

        Directory.CreateDirectory(OutputFolder);
        AssetDatabase.DeleteAsset(OutputPath);
        // Remove the loose texture/material files produced by the previous broken generator.
        AssetDatabase.DeleteAsset(LegacyAtlasPath);
        AssetDatabase.DeleteAsset(LegacyMaterialPath);

        TMP_FontAsset generated = TMP_FontAsset.CreateFontAsset(
            sourceFont, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);

        if (generated == null || generated.atlasTextures == null ||
            generated.atlasTextures.Length == 0 || generated.atlasTextures[0] == null ||
            generated.material == null)
        {
            Debug.LogError("[Gabarito TMP] CreateFontAsset returned an incomplete font asset. " +
                Describe(generated));
            if (generated != null) Object.DestroyImmediate(generated);
            return;
        }

        generated.name = "Gabarito-Medium SDF";
        generated.hideFlags = HideFlags.None;
        AssetDatabase.CreateAsset(generated, OutputPath);

        // TMP expects atlas textures and material as sub-assets of the font asset.
        // Separate top-level assets can leave m_AtlasTextures unassigned on reload.
        Texture2D[] atlases = generated.atlasTextures;
        for (int i = 0; i < atlases.Length; i++)
        {
            if (atlases[i] == null)
            {
                Debug.LogError("[Gabarito TMP] Generated atlas " + i + " is null before save.");
                return;
            }

            atlases[i].name = i == 0
                ? "Gabarito-Medium SDF Atlas"
                : "Gabarito-Medium SDF Atlas " + i;
            atlases[i].hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(atlases[i], generated);
        }

        Material material = generated.material;
        material.name = "Gabarito-Medium SDF Material";
        material.hideFlags = HideFlags.HideInHierarchy;
        material.mainTexture = generated.atlasTextures[0];
        AssetDatabase.AddObjectToAsset(material, generated);

        EditorUtility.SetDirty(generated);
        foreach (Texture2D atlas in generated.atlasTextures)
            EditorUtility.SetDirty(atlas);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();

        if (!generated.TryAddCharacters("›", out string missingCharacters))
            Debug.LogWarning("[Gabarito TMP] Continuation marker could not be added: " + missingCharacters);

        EditorUtility.SetDirty(generated);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);

        // Validate the serialized file after reloading, not the in-memory object.
        TMP_FontAsset saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputPath);
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(OutputPath);
        int savedTextureCount = 0;
        bool savedMaterialFound = false;
        foreach (Object subAsset in subAssets)
        {
            if (subAsset is Texture2D) savedTextureCount++;
            if (subAsset is Material) savedMaterialFound = true;
        }

        bool valid = saved != null &&
            saved.atlasTextures != null &&
            saved.atlasTextures.Length > 0 &&
            saved.atlasTextures[0] != null &&
            saved.material != null &&
            saved.material.mainTexture != null &&
            savedTextureCount >= saved.atlasTextures.Length &&
            savedMaterialFound;

        if (!valid)
        {
            Debug.LogError("[Gabarito TMP] SERIALIZED ASSET VALIDATION FAILED. Sub-assets: " +
                subAssets.Length + ", saved textures: " + savedTextureCount +
                ", material sub-asset: " + savedMaterialFound +
                ". Reloaded font: " + Describe(saved));
            return;
        }

        TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
        if (settings != null)
        {
            SerializedObject serializedSettings = new SerializedObject(settings);
            SerializedProperty defaultFont = serializedSettings.FindProperty("m_defaultFontAsset");
            if (defaultFont != null)
            {
                defaultFont.objectReferenceValue = saved;
                serializedSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(settings);
            }
            else
            {
                Debug.LogWarning("[Gabarito TMP] TMP Settings has no m_defaultFontAsset property. " +
                    "Ball text loads Gabarito directly.");
            }
        }
        else
        {
            Debug.LogWarning("[Gabarito TMP] TMP Settings not found at " + TmpSettingsPath +
                ". Ball text loads Gabarito directly.");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[Gabarito TMP] SUCCESS. Reloaded serialized font asset has " +
            savedTextureCount + " atlas texture sub-asset(s) and a material sub-asset. " +
            Describe(saved));
    }

    private static string Describe(TMP_FontAsset font)
    {
        if (font == null) return "Font asset is null.";
        Texture2D[] atlases = font.atlasTextures;
        string atlasInfo = atlases == null ? "null" : atlases.Length.ToString();
        string firstAtlas = atlases != null && atlases.Length > 0 && atlases[0] != null
            ? atlases[0].name + " (" + atlases[0].width + "x" + atlases[0].height + ")"
            : "missing";
        string materialInfo = font.material == null ? "missing" :
            font.material.name + ", mainTexture=" +
            (font.material.mainTexture == null ? "missing" : font.material.mainTexture.name);
        return "font=" + font.name + ", atlasTextures=" + atlasInfo +
            ", firstAtlas=" + firstAtlas + ", material=" + materialInfo +
            ", sourceFont=" + (font.sourceFontFile == null ? "missing" : font.sourceFontFile.name);
    }
}
