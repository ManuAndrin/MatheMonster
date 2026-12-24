using System;
using System.Collections.Generic;
using MatheMonster.GameCore;

/// <summary>
/// Reads the currently remaining regular and monster pools from the existing
/// BagManager and converts them to the server-independent match bag model.
/// </summary>
public static class BagStateAdapter
{
    public static GameBagState Capture(BagManager manager)
    {
        if (manager == null) throw new ArgumentNullException(nameof(manager));

        return new GameBagState
        {
            regularEntries = CaptureEntries(manager.GetEntriesSnapshot(BagKind.Regular)),
            monsterEntries = CaptureEntries(manager.GetEntriesSnapshot(BagKind.Monster))
        };
    }

    /// <summary>
    /// Captures the official asset definitions rather than the player's local
    /// active selection. Quick Play uses this so local custom bags never enter
    /// public matchmaking.
    /// </summary>
    public static GameBagState CaptureOfficial(BagManager manager)
    {
        if (manager == null) throw new ArgumentNullException(nameof(manager));
        return new GameBagState
        {
            regularEntries = CaptureDefinition(manager.Library, manager.GetActiveIndex(BagKind.Regular)),
            monsterEntries = CaptureDefinition(manager.MonsterLibrary, manager.GetActiveIndex(BagKind.Monster))
        };
    }


    /// <summary>
    /// Captures the two bag definitions referenced by a paired bag set.
    /// Custom bag contents are copied into the match snapshot, so other
    /// multiplayer clients do not need the host's local custom-bag files.
    /// </summary>
    public static GameBagState CaptureSet(BagManager manager, BagSetLibraryStore.SetData set)
    {
        if (manager == null) throw new ArgumentNullException(nameof(manager));
        if (set == null) throw new ArgumentNullException(nameof(set));

        return new GameBagState
        {
            regularEntries = CaptureSetReference(manager, BagKind.Regular, set.numberBag),
            monsterEntries = CaptureSetReference(manager, BagKind.Monster, set.monsterBag)
        };
    }

    private static MatheMonster.GameCore.BagEntryState[] CaptureSetReference(
        BagManager manager, BagKind kind, string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return Array.Empty<MatheMonster.GameCore.BagEntryState>();

        if (reference.StartsWith("official:", StringComparison.Ordinal))
        {
            if (!int.TryParse(reference.Substring("official:".Length), out int index))
                return Array.Empty<MatheMonster.GameCore.BagEntryState>();
            BagLibrary library = kind == BagKind.Monster ? manager.MonsterLibrary : manager.Library;
            return CaptureDefinition(library, index);
        }

        if (reference.StartsWith("custom:", StringComparison.Ordinal))
        {
            CustomBagLibraryStore.CustomBagData custom =
                CustomBagLibraryStore.Find(reference.Substring("custom:".Length));
            if (custom == null || custom.kind != kind || custom.entries == null)
                return Array.Empty<MatheMonster.GameCore.BagEntryState>();

            var entries = new List<(string content, int count)>();
            foreach (CustomBagLibraryStore.CustomBagEntryData entry in custom.entries)
                if (entry != null) entries.Add((entry.content, entry.count));
            return CaptureEntries(entries);
        }

        return Array.Empty<MatheMonster.GameCore.BagEntryState>();
    }

    private static MatheMonster.GameCore.BagEntryState[] CaptureDefinition(BagLibrary library, int index)
    {
        BagDefinition definition = library != null ? library.Get(index) : null;
        if (definition == null || definition.entries == null)
            return Array.Empty<MatheMonster.GameCore.BagEntryState>();
        var entries = new List<(string content, int count)>();
        foreach (BagDefinition.Entry entry in definition.entries)
            if (entry != null) entries.Add((entry.content, entry.count));
        return CaptureEntries(entries);
    }

    private static MatheMonster.GameCore.BagEntryState[] CaptureEntries(
        List<(string content, int count)> entries)
    {
        if (entries == null || entries.Count == 0)
            return Array.Empty<MatheMonster.GameCore.BagEntryState>();

        var result = new List<MatheMonster.GameCore.BagEntryState>(entries.Count);
        foreach (var entry in entries)
        {
            if (string.IsNullOrEmpty(entry.content) || entry.count <= 0)
                continue;

            // Multi-ball monsters are deliberately excluded from the first
            // multiplayer ruleset and therefore are not included in public counts.
            if (MultiBallMonsterFactory.FindDefinition(entry.content) != null)
                continue;

            result.Add(new MatheMonster.GameCore.BagEntryState(entry.content, entry.count));
        }

        return result.ToArray();
    }
}
