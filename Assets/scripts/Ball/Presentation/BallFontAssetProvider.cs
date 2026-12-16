using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Validates the shared Gabarito TMP asset before assigning it to runtime text.
/// Reports a broken asset once per consumer instead of flooding the Console.
/// </summary>
public static class BallFontAssetProvider
{
    private const string ResourcePath = "Fonts/Gabarito-Medium SDF";
    private static readonly HashSet<string> ReportedContexts = new HashSet<string>();

    public static TMP_FontAsset Load(string consumer)
    {
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(ResourcePath);
        if (IsUsable(font))
            return font;

        ReportOnce(consumer, font);

        TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
        if (IsUsable(fallback))
        {
            Debug.LogWarning("[Ball Font] Using TMP default font temporarily for " +
                consumer + ". Gabarito remains invalid.");
            return fallback;
        }

        Debug.LogError("[Ball Font] Neither Gabarito nor TMP's default font has a usable atlas. " +
            "Text will be created without an explicit font for " + consumer + ".");
        return null;
    }

    private static bool IsUsable(TMP_FontAsset font)
    {
        return font != null &&
            font.atlasTextures != null &&
            font.atlasTextures.Length > 0 &&
            font.atlasTextures[0] != null &&
            font.material != null &&
            font.material.mainTexture != null;
    }

    private static void ReportOnce(string consumer, TMP_FontAsset font)
    {
        if (!ReportedContexts.Add(consumer))
            return;

        string atlasCount = font == null || font.atlasTextures == null
            ? "null"
            : font.atlasTextures.Length.ToString();
        string atlasName = font != null && font.atlasTextures != null &&
            font.atlasTextures.Length > 0 && font.atlasTextures[0] != null
            ? font.atlasTextures[0].name
            : "MISSING";
        string materialName = font == null || font.material == null
            ? "MISSING"
            : font.material.name;
        string mainTextureName = font == null || font.material == null ||
            font.material.mainTexture == null
            ? "MISSING"
            : font.material.mainTexture.name;
        string sourceName = font == null || font.sourceFontFile == null
            ? "MISSING"
            : font.sourceFontFile.name;

        Debug.LogError("[Ball Font] Invalid Gabarito TMP asset used by " + consumer +
            ". Resource path: " + ResourcePath +
            "; asset: " + (font == null ? "NOT FOUND" : font.name) +
            "; atlasTextures count: " + atlasCount +
            "; first atlas: " + atlasName +
            "; material: " + materialName +
            "; material main texture: " + mainTextureName +
            "; source font: " + sourceName +
            ". Run MatheMonster > Generate Gabarito TMP Font Asset and inspect its validation result.");
    }
}
