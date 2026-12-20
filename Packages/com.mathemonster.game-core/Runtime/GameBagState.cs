using System;

namespace MatheMonster.GameCore
{
    /// <summary>
    /// The two bag pools currently used by Play Mode. Numeric values are part
    /// of the serialized match data, so do not reorder them.
    /// </summary>
    public enum GameBagKind
    {
        Regular = 0,
        Monster = 1
    }

    [Serializable]
    public sealed class BagEntryState
    {
        public string content = "";
        public int count;

        public BagEntryState()
        {
        }

        public BagEntryState(string content, int count)
        {
            this.content = content ?? "";
            this.count = Math.Max(0, count);
        }

        public BagEntryState Clone() => new BagEntryState(content, count);
    }

    /// <summary>
    /// Server-owned remaining bag contents. The model is Unity-independent;
    /// callers supply a random roll so the server controls randomness.
    /// </summary>
    [Serializable]
    public sealed class GameBagState
    {
        public BagEntryState[] regularEntries = new BagEntryState[0];
        public BagEntryState[] monsterEntries = new BagEntryState[0];

        public int GetRemainingCount(GameBagKind kind)
        {
            BagEntryState[] entries = GetEntries(kind);
            int total = 0;
            if (entries == null) return 0;

            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].count > 0)
                    total += entries[i].count;

            return total;
        }

        /// <summary>
        /// Draws one item using a roll in [0, total). Returns false if the
        /// bag is empty or the supplied roll is outside that range.
        /// </summary>
        public bool TryDraw(GameBagKind kind, int roll, out string content)
        {
            content = "";
            BagEntryState[] entries = GetEntries(kind);
            int total = GetRemainingCount(kind);
            if (roll < 0 || roll >= total) return false;

            for (int i = 0; i < entries.Length; i++)
            {
                BagEntryState entry = entries[i];
                if (entry == null || entry.count <= 0) continue;

                if (roll < entry.count)
                {
                    content = entry.content ?? "";
                    if (string.IsNullOrEmpty(content))
                        return false;

                    entry.count--;
                    Compact(kind);
                    return true;
                }

                roll -= entry.count;
            }

            return false;
        }

        public void Return(GameBagKind kind, string content)
        {
            if (string.IsNullOrEmpty(content)) return;

            BagEntryState[] entries = GetEntries(kind);
            if (entries == null)
            {
                entries = new BagEntryState[0];
                SetEntries(kind, entries);
            }

            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] == null || entries[i].content != content) continue;
                entries[i].count++;
                return;
            }

            var expanded = new BagEntryState[entries.Length + 1];
            Array.Copy(entries, expanded, entries.Length);
            expanded[expanded.Length - 1] = new BagEntryState(content, 1);
            SetEntries(kind, expanded);
        }

        public GameBagState Clone()
        {
            return new GameBagState
            {
                regularEntries = CloneEntries(regularEntries),
                monsterEntries = CloneEntries(monsterEntries)
            };
        }

        private BagEntryState[] GetEntries(GameBagKind kind)
            => kind == GameBagKind.Monster ? monsterEntries : regularEntries;

        private void SetEntries(GameBagKind kind, BagEntryState[] entries)
        {
            if (kind == GameBagKind.Monster) monsterEntries = entries;
            else regularEntries = entries;
        }

        private void Compact(GameBagKind kind)
        {
            BagEntryState[] entries = GetEntries(kind);
            int remaining = 0;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].count > 0)
                    remaining++;

            if (remaining == entries.Length) return;

            var compacted = new BagEntryState[remaining];
            int target = 0;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].count > 0)
                    compacted[target++] = entries[i];

            SetEntries(kind, compacted);
        }

        private static BagEntryState[] CloneEntries(BagEntryState[] entries)
        {
            BagEntryState[] sourceEntries = entries ?? Array.Empty<BagEntryState>();
            var copy = new BagEntryState[sourceEntries.Length];
            for (int i = 0; i < sourceEntries.Length; i++)
                copy[i] = sourceEntries[i] == null ? null! : sourceEntries[i].Clone();
            return copy;
        }
    }
}
