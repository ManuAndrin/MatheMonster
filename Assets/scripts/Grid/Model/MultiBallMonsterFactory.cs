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
        string key = (monsterKey ?? string.Empty).Trim();
        var setup = UnityEngine.Object.FindFirstObjectByType<GameSceneSetup>();
        if (setup != null && setup.MultiBallMonsterTypes != null)
        {
            foreach (var definition in setup.MultiBallMonsterTypes)
            {
                if (definition == null || string.IsNullOrWhiteSpace(definition.MonsterKey)) continue;
                if (string.Equals(definition.MonsterKey.Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return definition;
            }
        }

        // DevMode-authored assets are stored permanently under Resources.
        foreach (var asset in Resources.LoadAll<MultiBallMonsterAsset>("MultiBallMonsters"))
        {
            var definition = asset != null ? asset.Definition : null;
            if (definition == null || string.IsNullOrWhiteSpace(definition.MonsterKey)) continue;
            if (string.Equals(definition.MonsterKey.Trim(), key, StringComparison.OrdinalIgnoreCase))
                return definition;
        }
        return null;
    }


    public static bool TryFindFreeAnchor(
        GridBoardManager board, Vector2Int preferred, MultiBallMonsterDefinition definition,
        out Vector2Int anchor)
    {
        anchor = preferred;
        if (board == null || definition == null || !definition.IsValid) return false;

        for (int radius = 0; radius <= 12; radius++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != radius) continue;
                    var candidate = preferred + new Vector2Int(x, y);
                    bool free = true;
                    foreach (var component in definition.Components)
                    {
                        if (board.IsOccupied(candidate + component.Offset))
                        {
                            free = false;
                            break;
                        }
                    }
                    if (free)
                    {
                        anchor = candidate;
                        return true;
                    }
                }
            }
        }
        return false;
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

            var ballNumber = go.GetComponent<BallNumber>();
            if (component.Sprite != null)
            {
                var spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                if (spriteRenderer != null) spriteRenderer.sprite = component.Sprite;
            }
            if (component.HasSavedSides)
                BallSides.EnsureOn(ballNumber)?.SetSavedSides(
                    component.Top, component.Right, component.Bottom, component.Left);
            if (ballNumber != null) ballNumber.RefreshDisplay();

            if (component.HasFacing)
            {
                var dop = go.GetComponent<DirectionalOperator>();
                if (dop != null)
                    dop.SetFacing(component.Facing);
            }
            else if (Mathf.Abs(component.RotationZ) > 0.001f)
            {
                go.transform.rotation = Quaternion.Euler(0f, 0f, component.RotationZ);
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
