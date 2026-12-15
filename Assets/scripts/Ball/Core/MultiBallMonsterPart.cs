using UnityEngine;

/// <summary>
/// Runtime identity shared by every ball that belongs to one multi-ball
/// monster. The balls remain ordinary BallNumber/GridBall instances.
/// </summary>
[DisallowMultipleComponent]
public sealed class MultiBallMonsterPart : MonoBehaviour
{
    public string GroupId { get; private set; }
    public string MonsterKey { get; private set; }
    public Vector2Int RelativeOffset { get; private set; }

    public void Initialize(string groupId, string monsterKey, Vector2Int relativeOffset)
    {
        GroupId = groupId ?? string.Empty;
        MonsterKey = monsterKey ?? string.Empty;
        RelativeOffset = relativeOffset;
    }
}
