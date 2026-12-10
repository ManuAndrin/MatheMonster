using System;
using System.Collections.Generic;

[Serializable]
public sealed class BallAvailabilityProfile
{
    [Serializable]
    private struct CategorySetting
    {
        public BallCategory Category;
        public bool Enabled;
    }

    [Serializable]
    private struct SubcategorySetting
    {
        public BallCategory Category;
        public BallSubcategory Subcategory;
        public bool Enabled;
    }

    // Missing entries default to enabled. This makes new categories and
    // subcategories available until a mode explicitly opts out of them.
    // The profile is mode-wide and is shared by every ball creation/edit path.
    [UnityEngine.SerializeField] private List<CategorySetting> categorySettings = new();
    [UnityEngine.SerializeField] private List<SubcategorySetting> subcategorySettings = new();

    public bool IsAllowed(string content) => IsAllowed(BallInterpreter.Interpret(content, this));

    public bool AreFunctionalBallsEnabled
        => GetCategorySetting(BallCategory.FunctionalBalls, true);

    public bool IsAllowed(BallClassification classification)
    {
        if (classification.Category == BallCategory.Unknown)
            return true;

        bool categoryEnabled = GetCategorySetting(classification.Category, true);
        if (!categoryEnabled) return false;

        return GetSubcategorySetting(
            classification.Category, classification.Subcategory, true);
    }

    public void SetCategoryEnabled(BallCategory category, bool enabled)
    {
        for (int i = 0; i < categorySettings.Count; i++)
        {
            if (categorySettings[i].Category != category) continue;
            var setting = categorySettings[i];
            setting.Enabled = enabled;
            categorySettings[i] = setting;
            return;
        }

        categorySettings.Add(new CategorySetting { Category = category, Enabled = enabled });
    }

    public void SetSubcategoryEnabled(
        BallCategory category, BallSubcategory subcategory, bool enabled)
    {
        for (int i = 0; i < subcategorySettings.Count; i++)
        {
            var setting = subcategorySettings[i];
            if (setting.Category != category || setting.Subcategory != subcategory) continue;
            setting.Enabled = enabled;
            subcategorySettings[i] = setting;
            return;
        }

        subcategorySettings.Add(new SubcategorySetting
        {
            Category = category,
            Subcategory = subcategory,
            Enabled = enabled
        });
    }

    public bool GetCategorySetting(BallCategory category, bool defaultValue = true)
    {
        for (int i = 0; i < categorySettings.Count; i++)
            if (categorySettings[i].Category == category)
                return categorySettings[i].Enabled;
        return defaultValue;
    }

    public bool GetSubcategorySetting(
        BallCategory category, BallSubcategory subcategory, bool defaultValue = true)
    {
        for (int i = 0; i < subcategorySettings.Count; i++)
        {
            var setting = subcategorySettings[i];
            if (setting.Category == category && setting.Subcategory == subcategory)
                return setting.Enabled;
        }
        return defaultValue;
    }

    public static BallAvailabilityProfile CreateAllowAll()
        => new BallAvailabilityProfile();
}
