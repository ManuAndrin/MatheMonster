using UnityEngine;

/// <summary>
/// Permanent project asset for a construction authored on the DevMode board.
/// Kept in Resources so runtime monster spawning can resolve it after restart.
/// </summary>
[CreateAssetMenu(menuName = "MatheMonster/Multi-Ball Monster", fileName = "MultiBallMonster")]
public sealed class MultiBallMonsterAsset : ScriptableObject
{
    public MultiBallMonsterDefinition Definition = new MultiBallMonsterDefinition();
}
