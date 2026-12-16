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
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont);
        if (fontAsset == null)
        {
            Debug.LogError("TextMesh Pro could not create a font asset from Gabarito Medium.");
            return;
        }

        fontAsset.name = "Gabarito-Medium SDF";
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        fontAsset.TryAddCharacters("›", out string missingCharacters);

        AssetDatabase.DeleteAsset(OutputPath);
        AssetDatabase.CreateAsset(fontAsset, OutputPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(missingCharacters))
            Debug.LogWarning("Gabarito font is missing characters: " + missingCharacters);

        Debug.Log("Created Gabarito TMP font asset at " + OutputPath);
    }
}
