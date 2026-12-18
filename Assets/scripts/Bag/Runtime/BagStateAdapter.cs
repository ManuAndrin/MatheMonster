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

    private static BagEntryState[] CaptureEntries(
        List<(string content, int count)> entries)
    {
        if (entries == null || entries.Count == 0)
            return Array.Empty<BagEntryState>();

        var result = new List<BagEntryState>(entries.Count);
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.content) || entry.count <= 0)
                continue;

            result.Add(new BagEntryState(entry.content, entry.count));
        }

        return result.ToArray();
    }
}
