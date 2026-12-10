#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class BagDefinitionFiller
{
    // ============================================================
    // Menu items
    // ============================================================

    [MenuItem("Tools/Bags/Fill: All Symbols")]
    public static void FillAllSymbols() => Fill("AllSymbols");

    [MenuItem("Tools/Bags/Fill: All Monsters")]
    public static void FillAllMonsters() => Fill("AllMonsters");

    [MenuItem("Tools/Bags/Fill: Level 1")]
    public static void FillLevel1() => Fill("Level1");

    [MenuItem("Tools/Bags/Fill: Monster Level 1")]
    public static void FillMonsterLevel1() => Fill("MonsterLevel1");

    [MenuItem("Tools/Bags/Fill: Level 2")]
    public static void FillLevel2() => Fill("Level2");

    [MenuItem("Tools/Bags/Fill: Monster Level 2")]
    public static void FillMonsterLevel2() => Fill("MonsterLevel2");

    [MenuItem("Tools/Bags/Fill: Level 3")]
    public static void FillLevel3() => Fill("Level3");

    [MenuItem("Tools/Bags/Fill: Monster Level 3")]
    public static void FillMonsterLevel3() => Fill("MonsterLevel3");

    [MenuItem("Tools/Bags/Fill: Level 4")]
    public static void FillLevel4() => Fill("Level4");

    [MenuItem("Tools/Bags/Fill: Monster Level 4")]
    public static void FillMonsterLevel4() => Fill("MonsterLevel4");

    [MenuItem("Tools/Bags/Fill: Level 5")]
    public static void FillLevel5() => Fill("Level5");

    [MenuItem("Tools/Bags/Fill: Monster Level 5")]
    public static void FillMonsterLevel5() => Fill("MonsterLevel5");

    [MenuItem("Tools/Bags/Fill: Scrabble")]
    public static void FillScrabble() => Fill("Scrabble");

    // ============================================================
    // Fill logic
    // ============================================================

    private static void Fill(string preset)
    {
        var def = Selection.activeObject as BagDefinition;

        if (def == null)
        {
            EditorUtility.DisplayDialog(
                "Fill Bag",
                "Select a BagDefinition asset first.",
                "OK");
            return;
        }

        def.entries.Clear();

        switch (preset)
        {
            case "AllSymbols":
                AllSymbols(def);
                break;

            case "AllMonsters":
                AllMonsters(def);
                break;

            case "Level1":
                LevelOne(def);
                break;

            case "MonsterLevel1":
                LevelOneMonster(def);
                break;

            case "Level2":
                LevelTwo(def);
                break;

            case "MonsterLevel2":
                LevelTwoMonster(def);
                break;

            case "Level3":
                LevelThree(def);
                break;

            case "MonsterLevel3":
                LevelThreeMonster(def);
                break;

            case "Level4":
                LevelFour(def);
                break;

            case "MonsterLevel4":
                LevelFourMonster(def);
                break;

            case "Level5":
                LevelFive(def);
                break;

            case "MonsterLevel5":
                LevelFiveMonster(def);
                break;

            case "Scrabble":
                FillScrabblePreset(def);
                break;
        }

        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        int total = 0;
        foreach (var e in def.entries)
            total += e.count;

        Debug.Log(
            $"Filled '{def.name}' with {def.entries.Count} distinct entries, " +
            $"{total} balls total ({preset}).");
    }

    // ============================================================
    // All Symbols
    // All entries have a count of 1
    // ============================================================

    private static void AllSymbols(BagDefinition def)
    {
        // Numbers
        Add(def, "1", 1);
        Add(def, "2", 1);
        Add(def, "3", 1);
        Add(def, "4", 1);
        Add(def, "5", 1);
        Add(def, "6", 1);
        Add(def, "7", 1);
        Add(def, "8", 1);
        Add(def, "9", 1);
        Add(def, "10", 1);

        // Operators
        Add(def, "+", 1);
        Add(def, "-", 1);
        Add(def, "*", 1);
        Add(def, "/", 1);
        Add(def, "^", 1);
        Add(def, "=", 1);

        // Variables
        Add(def, "x", 1);
        Add(def, "y", 1);

        // Constants and functions
        Add(def, "pi", 1);
        Add(def, "e", 1);
        Add(def, "sin", 1);
        Add(def, "cos", 1);
        Add(def, "tan", 1);
        Add(def, "root", 1);
        Add(def, "log", 1);
        Add(def, "!", 1);
        Add(def, "%", 1);
    }

    // ============================================================
    // All Monsters
    // All entries have a count of 1
    // ============================================================

    private static void AllMonsters(BagDefinition def)
    {
        Add(def, "42", 1);
        Add(def, "φ", 1);
        Add(def, "37", 1);
        Add(def, "7.5", 1);
        Add(def, "root 2", 1);  
        Add(def, "100", 1);
        Add(def, "root 3", 1);
        Add(def, "root 5", 1);
        Add(def, "9.8", 1);
        Add(def, "sin 60", 1);
        Add(def, "tan 30", 1);
        Add(def, "343", 1);
        Add(def, "12", 1);
        Add(def, "24", 1);
        Add(def, "60", 1);
        Add(def, "90", 1);
        Add(def, "360", 1);
        Add(def, "21", 1);
        Add(def, "496", 1);
        Add(def, "2 + root 3", 1);
    }

    // ============================================================
    // Level 1
    // ============================================================

    private static void LevelOne(BagDefinition def)
    {
        Add(def, "1", 9);
        Add(def, "2", 8);
        Add(def, "3", 7);
        Add(def, "4", 4);
        Add(def, "5", 2);
        Add(def, "6", 2);
        Add(def, "7", 1);
        Add(def, "8", 1);
        Add(def, "9", 1);

        Add(def, "-1", 4);
        Add(def, "-2", 3);
        Add(def, "-3", 2);
        Add(def, "-4", 1);
        Add(def, "-5", 2);

        Add(def, "/2", 2);
        Add(def, "+", 9);
        Add(def, "-", 6);
        Add(def, "*", 12);
        Add(def, "/", 4);
        Add(def, "=", 10);
    }

    // ============================================================
    // Monster Level 1
    // ============================================================

    private static void LevelOneMonster(BagDefinition def)
    {
        Add(def, "42", 1);
        Add(def, "37", 1);
        Add(def, "7.5", 1);
        Add(def, "100", 1);
        Add(def, "9.8", 1);
        Add(def, "343", 1);
        Add(def, "12", 1);
        Add(def, "24", 1);
        Add(def, "60", 1);
        Add(def, "90", 1);
        Add(def, "360", 1);
        Add(def, "21", 1);
        Add(def, "496", 1);
    }

    // ============================================================
    // Level 2
    // ============================================================

    private static void LevelTwo(BagDefinition def)
    {
        Add(def, "1", 9);
        Add(def, "2", 8);
        Add(def, "3", 7);
        Add(def, "4", 4);
        Add(def, "5", 3);
        Add(def, "6", 2);
        Add(def, "7", 2);
        Add(def, "8", 2);
        Add(def, "9", 2);

        Add(def, "-1", 2);
        Add(def, "-2", 2);
        Add(def, "-3", 1);
        Add(def, "-4", 1);
        Add(def, "-5", 1);

        Add(def, "/2", 2);
        Add(def, "e", 2);
        Add(def, "pi", 2);
        Add(def, "x", 2);
        Add(def, "y", 2);

        Add(def, "+", 9);
        Add(def, "-", 6);
        Add(def, "*", 8);
        Add(def, "/", 4);
        Add(def, "^", 3);
        Add(def, "^2", 2);
        Add(def, "^3", 1);

        Add(def, "sin", 2);
        Add(def, "cos", 2);
        Add(def, "tan", 1);
        Add(def, "log", 1);
        Add(def, "ln", 1);
        Add(def, "root", 2);
        Add(def, "=", 12);
    }

    // ============================================================
    // Monster Level 2
    // ============================================================

    private static void LevelTwoMonster(BagDefinition def)
    {
        Add(def, "42", 1);
        Add(def, "φ", 1);
        Add(def, "37", 1);
        Add(def, "7.5", 1);
        Add(def, "√2", 1);
        Add(def, "100", 1);
        Add(def, "√3", 1);
        Add(def, "√5", 1);
        Add(def, "9.8", 1);
        Add(def, "sin 60", 1);
        Add(def, "tan 30", 1);
        Add(def, "343", 1);
        Add(def, "12", 1);
        Add(def, "24", 1);
        Add(def, "60", 1);
        Add(def, "90", 1);
        Add(def, "360", 1);
        Add(def, "21", 1);
        Add(def, "496", 1);
        Add(def, "2 + √3", 1);
    }

    // ============================================================
    // Level 3
    // ============================================================

    private static void LevelThree(BagDefinition def)
    {
        // Intentionally empty for now
    }

    // ============================================================
    // Monster Level 3
    // ============================================================

    private static void LevelThreeMonster(BagDefinition def)
    {
        // Intentionally empty for now
    }

    // ============================================================
    // Level 4
    // ============================================================

    private static void LevelFour(BagDefinition def)
    {
        // Intentionally empty for now
    }

    // ============================================================
    // Monster Level 4
    // ============================================================

    private static void LevelFourMonster(BagDefinition def)
    {
        // Intentionally empty for now
    }

    // ============================================================
    // Level 5
    // ============================================================

    private static void LevelFive(BagDefinition def)
    {
        // Intentionally empty for now
    }

    // ============================================================
    // Monster Level 5
    // ============================================================

    private static void LevelFiveMonster(BagDefinition def)
    {
        // Intentionally empty for now
    }

    // ============================================================
    // Scrabble
    // ============================================================

    private static void FillScrabblePreset(BagDefinition def)
    {
        Add(def, "a", 9);
        Add(def, "b", 2);
        Add(def, "c", 2);
        Add(def, "d", 4);
        Add(def, "e", 12);
        Add(def, "f", 2);
        Add(def, "g", 3);
        Add(def, "h", 2);
        Add(def, "i", 9);
        Add(def, "j", 1);
        Add(def, "k", 1);
        Add(def, "l", 4);
        Add(def, "m", 2);
        Add(def, "n", 6);
        Add(def, "o", 8);
        Add(def, "p", 2);
        Add(def, "q", 1);
        Add(def, "r", 6);
        Add(def, "s", 4);
        Add(def, "t", 6);
        Add(def, "u", 4);
        Add(def, "v", 2);
        Add(def, "w", 2);
        Add(def, "x", 1);
        Add(def, "y", 2);
        Add(def, "z", 1);
        Add(def, "_", 2);
    }

    // ============================================================
    // Helper
    // ============================================================

    private static void Add(BagDefinition def, string content, int count)
    {
        def.entries.Add(new BagDefinition.Entry
        {
            content = content,
            count = count
        });
    }
}
#endif