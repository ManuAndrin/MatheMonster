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

    private static MatheMonster.GameCore.BagEntryState[] CaptureEntries(
        List<(string content, int count)> entries)
    {
        if (entries == null || entries.Count == 0)
            return Array.Empty<MatheMonster.GameCore.BagEntryState>();

        var result = new List<MatheMonster.GameCore.BagEntryState>(entries.Count);
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.content) || entry.count <= 0)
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
