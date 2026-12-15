using UnityEngine;

/// <summary>Marker identifying a ball spawned from the monster collection.</summary>
public class MonsterBall : MonoBehaviour
{
    public string MonsterKey { get; private set; }

    public void SetMonsterKey(string key)
    {
        MonsterKey = (key ?? string.Empty).Trim();
    }
}
