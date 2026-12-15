using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolves and spawns multi-ball monster definitions as groups of ordinary
/// grid balls. Every piece remains independently visible to the equation solver.
/// </summary>
public static class MultiBallMonsterFactory
{
    public static MultiBallMonsterDefinition FindDefinition(string monsterKey)
    {
        var setup = UnityEngine.Object.FindFirstObjectByType<GameSceneSetup>();
        if (setup == null || setup.MultiBallMonsterTypes == null) return null;

        string key = (monsterKey ?? string.Empty).Trim();
        foreach (var definition in setup.MultiBallMonsterTypes)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.MonsterKey)) continue;
            if (string.Equals(definition.MonsterKey.Trim(), key, StringComparison.OrdinalIgnoreCase))
                return definition;
        }
        return null;
    }

    public static List<GameObject> Spawn(
        GridBoardManager board,
        Vector2Int anchor,
        string monsterKey,
        Transform parent,
        int layerIndex,
        bool isBagBall)
    {
        var definition = FindDefinition(monsterKey);
        if (board == null || definition == null || !definition.IsValid) return null;

        foreach (var component in definition.Components)
            if (board.IsOccupied(anchor + component.Offset))
                return null;

        string groupId = Guid.NewGuid().ToString("N");
        var spawned = new List<GameObject>();

        foreach (var component in definition.Components)
        {
            Vector2Int cell = anchor + component.Offset;
            var go = GridBallFactory.SpawnBall(
                board, cell, component.Content, false, parent, layerIndex,
                isCopy: false, isMonster: false);
            if (go == null)
            {
                Rollback(board, spawned);
                return null;
            }

            var pendingRotation = go.GetComponent<GridTriangleRotation>();
            if (pendingRotation != null) pendingRotation.CancelPending();

            var part = go.AddComponent<MultiBallMonsterPart>();
            part.Initialize(groupId, definition.MonsterKey, component.Offset);
            if (isBagBall && go.GetComponent<BagBallMarker>() == null)
                go.AddComponent<BagBallMarker>();

            if (component.HasFacing)
            {
                var dop = go.GetComponent<DirectionalOperator>();
                if (dop != null)
                    dop.SetFacing(component.Facing);
            }

            spawned.Add(go);
        }

        return spawned;
    }

    private static void Rollback(GridBoardManager board, List<GameObject> spawned)
    {
        foreach (var go in spawned)
        {
            if (go == null) continue;
            var gb = go.GetComponent<GridBall>();
            if (gb != null && gb.IsPlaced && gb.Board == board)
                board.Remove(gb.Cell);
            UnityEngine.Object.Destroy(go);
        }
    }
}
