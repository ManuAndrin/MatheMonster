using System.Collections.Generic;

public static class MonsterRegistry
{
    public static readonly HashSet<string> Monsters = new HashSet<string>
    {
        "42", "φ", "37", "7.5", "√2", "100", "√3", "√5", "9.8",
        "sin 60", "tan 30", "343", "12", "24", "60", "90", "360",
        "21", "496", "2 + √3"
    };

    public static bool IsMonster(string content)
    {
        return Monsters.Contains(content.ToLowerInvariant().Trim());
    }
}