using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Local paired bag sets. Each set has an independent Number and Monster slot.
/// References use "official:<index>", "custom:<id>", or an empty string.
/// </summary>
public static class BagSetLibraryStore
{
    private const int CurrentVersion = 1;
    private const string FileName = "BagSets.json";
    private static Data _data;

    [Serializable]
    public sealed class Data
    {
        public int version = CurrentVersion;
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
    }

    public static IReadOnlyList<SetData> Sets { get { EnsureLoaded(); return _data.sets; } }

    public static SetData Find(string id)
    {
        EnsureLoaded();
        return _data.sets.Find(s => s != null && s.id == id);
    }

    public static SetData Create(string name)
    {
        EnsureLoaded();
        var set = new SetData {
            id = Guid.NewGuid().ToString("N"),
            displayName = string.IsNullOrWhiteSpace(name) ? "New Set" : name.Trim()
        };
        _data.sets.Add(set);
        Save();
        return set;
    }

    public static bool Rename(string id, string name)
    {
        var set = Find(id);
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
        return true;
    }

    public static bool SetBag(string setId, BagKind kind, string bagReference)
    {
        var set = Find(setId);
        if (set == null) return false;
        if (kind == BagKind.Regular) set.numberBag = bagReference ?? "";
        else set.monsterBag = bagReference ?? "";
        Save();
        return true;
    }

    public static string GetBag(SetData set, BagKind kind) =>
        set == null ? "" : (kind == BagKind.Regular ? set.numberBag : set.monsterBag);

    private static void EnsureLoaded()
    {
        if (_data != null) return;
        _data = new Data();
        if (File.Exists(SavePath))
        {
            try
            {
                var loaded = JsonUtility.FromJson<Data>(File.ReadAllText(SavePath));
                if (loaded == null || loaded.version != CurrentVersion || loaded.sets == null)
                    throw new InvalidDataException("Invalid bag-set save.");
                _data = loaded;
            }
            catch (Exception e)
            {
                Debug.LogError("[BagSetLibraryStore] Could not load bag sets: " + e.Message);
                try { File.Copy(SavePath, SavePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), true); }
                catch (Exception backupError) { Debug.LogWarning(backupError.Message); }
                _data = new Data();
            }
        }

        AddDefault("default-level-one", "Level One", "official:0", "official:0");
        AddDefault("default-level-two", "Level Two", "official:1", "");
        AddDefault("default-scrabble", "Scrabble Bag", "official:2", "");
        AddDefault("default-all-symbols", "All Symbols", "official:3", "official:1");
        Save();
    }

    private static void AddDefault(string id, string name, string number, string monster)
    {
        if (_data.sets.Exists(s => s != null && s.id == id)) return;
        _data.sets.Add(new SetData {
            id = id, displayName = name, isDefault = true,
            numberBag = number, monsterBag = monster
        });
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
        catch (Exception e) { Debug.LogError("[BagSetLibraryStore] Could not save bag sets: " + e.Message); }
    }
}
