using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Combines immutable official set assets with locally saved custom sets.
/// Official assets are read from the central BagSetLibrary asset in
/// Assets/Prefabs/Libraries/Bag Sets; BagSets.json stores custom sets only.
/// </summary>
public static class BagSetLibraryStore
{
    private const int CurrentVersion = 1;
    private const string FileName = "BagSets.json";
    private const string LibraryReferencePath = "BagSetLibraryReference";

    private static Data _data;
    private static BagSetDefinition[] _officialAssets = Array.Empty<BagSetDefinition>();
    private static List<SetData> _allSets = new List<SetData>();

    [Serializable]
    public sealed class Data
    {
        public int version = CurrentVersion;
        // Kept as "sets" so existing custom BagSets.json files remain compatible.
        // Official entries are filtered out and never written back.
        public List<SetData> sets = new List<SetData>();
    }

    [Serializable]
    public sealed class SetData
    {
        public string id = "";
        public string displayName = "New Set";
        public bool isDefault;
        public string numberBag = "";
        public string monsterBag = "";

        [NonSerialized] public BagLibrary regularLibrary;
        [NonSerialized] public BagLibrary monsterLibrary;
        [NonSerialized] public BagDefinition regularDefinition;
        [NonSerialized] public BagDefinition monsterDefinition;
    }

    public static IReadOnlyList<SetData> Sets
    {
        get { EnsureLoaded(); RefreshSets(); return _allSets; }
    }

    public static SetData Find(string id)
    {
        EnsureLoaded();
        RefreshSets();
        return _allSets.Find(s => s != null && s.id == id);
    }

    public static SetData Create(string name)
    {
        EnsureLoaded();
        var set = new SetData
        {
            id = Guid.NewGuid().ToString("N"),
            displayName = string.IsNullOrWhiteSpace(name) ? "New Set" : name.Trim()
        };
        _data.sets.Add(set);
        Save();
        RefreshSets();
        return set;
    }

    public static bool Rename(string id, string name)
    {
        SetData set = Find(id);
        if (set == null || set.isDefault || string.IsNullOrWhiteSpace(name)) return false;
        set.displayName = name.Trim();
        Save();
        return true;
    }

    public static bool Delete(string id)
    {
        EnsureLoaded();
        int index = _data.sets.FindIndex(s => s != null && s.id == id && !s.isDefault);
        if (index < 0) return false;
        _data.sets.RemoveAt(index);
        Save();
        RefreshSets();
        return true;
    }

    public static bool SetBag(string setId, BagKind kind, string bagReference)
    {
        SetData set = Find(setId);
        // Official pairings are defined only by their ScriptableObject assets.
        if (set == null || set.isDefault) return false;

        if (kind == BagKind.Regular) set.numberBag = bagReference ?? "";
        else set.monsterBag = bagReference ?? "";
        Save();
        return true;
    }

    public static string GetBag(SetData set, BagKind kind)
    {
        if (set == null) return "";
        if (!set.isDefault)
            return kind == BagKind.Regular ? set.numberBag ?? "" : set.monsterBag ?? "";

        BagLibrary library = kind == BagKind.Regular ? set.regularLibrary : set.monsterLibrary;
        BagDefinition definition = kind == BagKind.Regular ? set.regularDefinition : set.monsterDefinition;
        if (library == null || definition == null) return "";
        int index = library.IndexOf(definition);
        return index >= 0 ? "official:" + index : "";
    }

    public static BagDefinition GetOfficialDefinition(SetData set, BagKind kind)
    {
        if (set == null || !set.isDefault) return null;
        return kind == BagKind.Regular ? set.regularDefinition : set.monsterDefinition;
    }

    public static BagLibrary GetOfficialLibrary(BagKind kind)
    {
        EnsureLoaded();
        BagManager manager = BagManager.Instance;
        BagLibrary activeLibrary = manager == null ? null :
            (kind == BagKind.Regular ? manager.Library : manager.MonsterLibrary);
        if (activeLibrary != null) return activeLibrary;

        foreach (BagSetDefinition asset in _officialAssets)
        {
            if (asset == null) continue;
            BagLibrary library = kind == BagKind.Regular ? asset.regularLibrary : asset.monsterLibrary;
            if (library != null) return library;
        }
        return null;
    }

    public static BagDefinition GetOfficialDefinition(BagKind kind, int index)
    {
        BagLibrary library = GetOfficialLibrary(kind);
        return library != null ? library.Get(index) : null;
    }

    public static string GetBagDisplayName(SetData set, BagKind kind)
    {
        if (set == null) return "Empty";
        if (set.isDefault)
        {
            BagLibrary library = kind == BagKind.Regular ? set.regularLibrary : set.monsterLibrary;
            BagDefinition definition = kind == BagKind.Regular ? set.regularDefinition : set.monsterDefinition;
            if (definition == null) return "Empty";
            int index = library != null ? library.IndexOf(definition) : -1;
            return index >= 0 ? library.GetName(index) : definition.name;
        }

        string reference = GetBag(set, kind);
        if (string.IsNullOrEmpty(reference)) return "Empty";
        if (reference.StartsWith("custom:"))
        {
            CustomBagLibraryStore.CustomBagData bag =
                CustomBagLibraryStore.Find(reference.Substring("custom:".Length));
            return bag != null ? bag.displayName : "Missing Bag";
        }
        if (reference.StartsWith("official:"))
        {
            int index;
            if (int.TryParse(reference.Substring("official:".Length), out index))
            {
                BagLibrary library = GetOfficialLibrary(kind);
                if (library != null && index >= 0 && index < library.Count)
                    return library.GetName(index);
            }
        }
        return "Missing Bag";
    }

    private static void EnsureLoaded()
    {
        if (_data != null) return;

        _data = new Data();
        BagSetLibraryReference libraryReference =
            Resources.Load<BagSetLibraryReference>(LibraryReferencePath);
        BagSetDefinition[] configuredSets =
            libraryReference != null && libraryReference.library != null
                ? libraryReference.library.sets
                : null;
        _officialAssets = configuredSets != null
            ? (BagSetDefinition[])configuredSets.Clone()
            : Array.Empty<BagSetDefinition>();

        Array.Sort(_officialAssets, (a, b) =>
        {
            if (a == null) return b == null ? 0 : 1;
            if (b == null) return -1;
            int order = a.sortOrder.CompareTo(b.sortOrder);
            return order != 0 ? order : string.CompareOrdinal(a.id, b.id);
        });

        if (File.Exists(SavePath))
        {
            try
            {
                Data loaded = JsonUtility.FromJson<Data>(File.ReadAllText(SavePath));
                if (loaded == null || loaded.version != CurrentVersion || loaded.sets == null)
                    throw new InvalidDataException("Invalid bag-set save.");
                _data = loaded;
            }
            catch (Exception e)
            {
                Debug.LogError("[BagSetLibraryStore] Could not load custom bag sets: " + e.Message);
                try
                {
                    File.Copy(SavePath, SavePath + ".corrupt-" +
                        DateTime.UtcNow.ToString("yyyyMMddHHmmss"), true);
                }
                catch (Exception backupError) { Debug.LogWarning(backupError.Message); }
                _data = new Data();
            }
        }

        // Remove legacy built-in records so old BagSets.json files cannot
        // override the asset definitions or retain obsolete bag index mappings.
        var officialIds = new HashSet<string>();
        foreach (BagSetDefinition asset in _officialAssets)
            if (asset != null && !string.IsNullOrWhiteSpace(asset.id))
                officialIds.Add(asset.id);

        int removed = _data.sets.RemoveAll(s =>
            s == null || s.isDefault || string.IsNullOrWhiteSpace(s.id) || officialIds.Contains(s.id));
        if (removed > 0) Save();

        RefreshSets();
        if (libraryReference == null || libraryReference.library == null)
            Debug.LogError("[BagSetLibraryStore] Missing Resources/BagSetLibraryReference or its BagSetLibrary assignment.");
        else if (_officialAssets.Length == 0)
            Debug.LogWarning("[BagSetLibraryStore] The BagSetLibrary asset contains no official sets.");
    }

    private static void RefreshSets()
    {
        _allSets = new List<SetData>();

        var seenIds = new HashSet<string>();
        foreach (BagSetDefinition asset in _officialAssets)
        {
            if (asset == null || string.IsNullOrWhiteSpace(asset.id)) continue;
            if (!seenIds.Add(asset.id))
            {
                Debug.LogError("[BagSetLibraryStore] Duplicate official bag-set ID: " + asset.id);
                continue;
            }

            var officialSet = new SetData
            {
                id = asset.id,
                displayName = string.IsNullOrWhiteSpace(asset.displayName) ? asset.name : asset.displayName,
                isDefault = true,
                regularLibrary = asset.regularLibrary,
                monsterLibrary = asset.monsterLibrary,
                regularDefinition = asset.regularBag,
                monsterDefinition = asset.monsterBag
            };
            // Keep the legacy reference fields populated for callers that
            // inspect SetData directly; GetBag still resolves from asset refs.
            officialSet.numberBag = GetBag(officialSet, BagKind.Regular);
            officialSet.monsterBag = GetBag(officialSet, BagKind.Monster);
            _allSets.Add(officialSet);
        }

        foreach (SetData custom in _data.sets)
        {
            if (custom == null || string.IsNullOrWhiteSpace(custom.id) || seenIds.Contains(custom.id))
                continue;
            seenIds.Add(custom.id);
            custom.isDefault = false;
            _allSets.Add(custom);
        }
    }

    private static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

    private static void Save()
    {
        try
        {
            _data.version = CurrentVersion;
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(SavePath, JsonUtility.ToJson(_data, true));
        }
        catch (Exception e)
        {
            Debug.LogError("[BagSetLibraryStore] Could not save custom bag sets: " + e.Message);
        }
    }
}
