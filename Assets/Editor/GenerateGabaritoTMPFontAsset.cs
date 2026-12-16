using TMPro;
using UnityEditor;
using UnityEngine;
using System.IO;

public static class GenerateGabaritoTMPFontAsset
{
    private const string SourceFontPath = "Assets/Prefabs/Fonts/Gabarito-Medium.ttf";
    private const string OutputFolder = "Assets/Resources/Fonts";
    private const string OutputPath = OutputFolder + "/Gabarito-Medium SDF.asset";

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

        // Create a dynamic font asset. Its material and atlas textures must also
        // be stored as sub-assets; otherwise Unity destroys the transient atlas
        // when the editor reloads and TMP reports a missing atlas texture.
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont);
        if (fontAsset == null)
        {
            Debug.LogError("TextMesh Pro could not create a font asset from Gabarito Medium.");
            return;
        }

        fontAsset.name = "Gabarito-Medium SDF";
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;

        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputPath) != null)
            AssetDatabase.DeleteAsset(OutputPath);

        AssetDatabase.CreateAsset(fontAsset, OutputPath);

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

        fontAsset.TryAddCharacters("›", out string missingCharacters);

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(missingCharacters))
            Debug.LogWarning("Gabarito font is missing characters: " + missingCharacters);

        Debug.Log("Created Gabarito TMP font asset with saved atlas textures at " + OutputPath);
    }
}
