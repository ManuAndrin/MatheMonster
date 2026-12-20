using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Local-only storage for player-created bags. Official BagLibrary assets are
/// never written to or modified by this store.
/// </summary>
public static class CustomBagLibraryStore
{
    private const int CurrentVersion = 1;
    private const string FileName = "CustomBags.json";
    private static CustomBagLibraryData _data;

    [Serializable]
    public sealed class CustomBagLibraryData
    {
        public int version = CurrentVersion;
        public List<CustomBagData> bags = new List<CustomBagData>();
    }

    [Serializable]
    public sealed class CustomBagData
    {
        public string id = "";
        public string displayName = "New Bag";
        public BagKind kind = BagKind.Regular;
        public List<CustomBagEntryData> entries = new List<CustomBagEntryData>();
    }

    [Serializable]
    public sealed class CustomBagEntryData
    {
        public string content = "";
        public int count = 1;
    }

    public static IReadOnlyList<CustomBagData> Bags
    {
        get { EnsureLoaded(); return _data.bags; }
    }

    public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

    public static CustomBagData Create(BagKind kind, string name)
    {
        EnsureLoaded();
        var bag = new CustomBagData
        {
            id = Guid.NewGuid().ToString("N"),
            displayName = string.IsNullOrWhiteSpace(name) ? "New Bag" : name.Trim(),
            kind = kind
        };
        _data.bags.Add(bag);
        Save();
        return bag;
    }

    public static bool Rename(string id, string name)
    {
        CustomBagData bag = Find(id);
        if (bag == null || string.IsNullOrWhiteSpace(name)) return false;
        bag.displayName = name.Trim();
        Save();
        return true;
    }

    public static bool Delete(string id)
    {
        EnsureLoaded();
        int index = _data.bags.FindIndex(b => b != null && b.id == id);
        if (index < 0) return false;
        _data.bags.RemoveAt(index);
        Save();
        return true;
    }

    public static bool AddEntry(string id, string content, int count)
    {
        CustomBagData bag = Find(id);
        if (bag == null || string.IsNullOrWhiteSpace(content) || count < 1 || count > 9999)
            return false;

        content = content.Trim();
        if (content.Length > 32) return false;
        int total = 0;
        foreach (CustomBagEntryData entry in bag.entries)
            if (entry != null) total += entry.count;
        if (total + count > 50000) return false;

        CustomBagEntryData existing = bag.entries.Find(e => e != null && e.content == content);
        if (existing == null)
        {
            if (bag.entries.Count >= 256) return false;
            bag.entries.Add(new CustomBagEntryData { content = content, count = count });
        }
        else existing.count = Mathf.Min(9999, existing.count + count);
        Save();
        return true;
    }

    public static bool SetEntryCount(string id, string content, int count)
    {
        CustomBagData bag = Find(id);
        if (bag == null) return false;
        CustomBagEntryData entry = bag.entries.Find(e => e != null && e.content == content);
        if (entry == null) return false;
        if (count <= 0) bag.entries.Remove(entry);
        else
        {
            int otherTotal = 0;
            foreach (CustomBagEntryData other in bag.entries)
                if (other != null && other != entry) otherTotal += other.count;
            if (otherTotal + count > 50000) return false;
            entry.count = Mathf.Min(count, 9999);
        }
        Save();
        return true;
    }

    public static CustomBagData Find(string id)
    {
        EnsureLoaded();
        return _data.bags.Find(b => b != null && b.id == id);
    }

    private static void EnsureLoaded()
    {
        if (_data != null) return;
        _data = new CustomBagLibraryData();
        if (!File.Exists(SavePath)) return;

        try
        {
            CustomBagLibraryData loaded = JsonUtility.FromJson<CustomBagLibraryData>(File.ReadAllText(SavePath));
            if (loaded == null || loaded.version != CurrentVersion || loaded.bags == null)
                throw new InvalidDataException("Unsupported or invalid custom bag save.");
            loaded.bags.RemoveAll(b => b == null || string.IsNullOrWhiteSpace(b.id));
            foreach (CustomBagData bag in loaded.bags)
            {
                if (bag.entries == null) bag.entries = new List<CustomBagEntryData>();
                bag.entries.RemoveAll(e => e == null || string.IsNullOrWhiteSpace(e.content) || e.count < 1);
                if (string.IsNullOrWhiteSpace(bag.displayName)) bag.displayName = "Custom Bag";
            }
            _data = loaded;
        }
        catch (Exception exception)
        {
            Debug.LogError("[CustomBagLibraryStore] Could not load custom bags. A backup was created. " + exception.Message);
            try { File.Copy(SavePath, SavePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), true); }
            catch (Exception backupException) { Debug.LogError("[CustomBagLibraryStore] Backup failed: " + backupException.Message); }
            _data = new CustomBagLibraryData();
        }
    }

    private static void Save()
    {
        EnsureLoaded();
        string temporaryPath = SavePath + ".tmp";
        try
        {
            _data.version = CurrentVersion;
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(_data, true));
            if (File.Exists(SavePath))
            {
                string backupPath = SavePath + ".bak";
                try { File.Replace(temporaryPath, SavePath, backupPath); }
                catch (NotSupportedException)
                {
                    File.Copy(SavePath, backupPath, true);
                    File.Delete(SavePath);
                    File.Move(temporaryPath, SavePath);
                }
                catch (IOException)
                {
                    File.Copy(SavePath, backupPath, true);
                    File.Delete(SavePath);
                    File.Move(temporaryPath, SavePath);
                }
            }
            else File.Move(temporaryPath, SavePath);
        }
        catch (Exception exception)
        {
            Debug.LogError("[CustomBagLibraryStore] Could not save custom bags: " + exception.Message);
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
            catch (Exception cleanupException)
            {
                Debug.LogWarning("[CustomBagLibraryStore] Could not clean up temporary save: " + cleanupException.Message);
            }
        }
    }
}