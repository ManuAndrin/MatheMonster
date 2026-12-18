
using UnityEngine;

/// <summary>
/// Creates grid balls. Every ball uses the same unified prefab.
/// Content interpretation controls behaviour and sprite selection,
/// not prefab selection.
/// </summary>
public static class GridBallFactory
{
    public static GameObject SpawnBall(
        GridBoardManager board,
        Vector2Int cell,
        string content,
        bool isTriangle,
        Transform parent,
        int layerIndex = 0,
        bool isCopy = false,
        bool isMonster = false,
        string ballId = null)
    {
        if (board == null)
        {
            Debug.LogError("[GridBallFactory] null board.");
            return null;
        }

        GameObject source = ResolvePrefab();

        if (source == null)
        {
            Debug.LogError("[GridBallFactory] No unified ball prefab assigned.");
            return null;
        }

        GameObject go = Object.Instantiate(
            source,
            board.CellToWorld(cell),
            Quaternion.identity,
            parent);

        go.name = $"Ball_{content}_{cell.x}_{cell.y}";

        var bn = go.GetComponent<BallNumber>();
        if (bn == null)
        {
            Debug.LogError(
                $"[GridBallFactory] '{source.name}' must contain BallNumber.");

            Object.Destroy(go);
            return null;
        }

        var gb = go.GetComponent<GridBall>();
        if (gb == null)
        {
            Debug.LogError(
                $"[GridBallFactory] '{source.name}' must contain GridBall.");

            Object.Destroy(go);
            return null;
        }

        if (!string.IsNullOrWhiteSpace(ballId))
            gb.SetBallId(ballId);

        // Common grid-side support.
        BallSides.EnsureOn(bn);

        if (!isCopy && isMonster)
        {
            var monster = go.AddComponent<MonsterBall>();
            monster.SetMonsterKey(content);
        }

        bn.SetInputMode(BallInputMode.DisplayKey);
        SetLayerRecursive(go, layerIndex);

        board.Place(cell, bn);
        gb.SetPlacement(board, cell);

        // Apply content after placement so directional rotation can start
        // with the correct board/cell context.
        if (!string.IsNullOrEmpty(content))
            bn.ApplyTextInput(content, false);

        // Also refresh blank spawns so they receive the Empty / Text sprite
        // instead of retaining the sprite stored on the shared prefab.
        bn.RefreshDisplay();

        return go;
    }

    public static bool CanSpawnBall()
    {
        GameObject source = ResolvePrefab();
        return source != null &&
               source.GetComponent<BallNumber>() != null &&
               source.GetComponent<GridBall>() != null;
    }

    private static GameObject ResolvePrefab()
    {
        var holder = GridBallPrefabs.Instance;

        if (holder == null)
            holder = Object.FindFirstObjectByType<GridBallPrefabs>();

        return holder != null ? holder.BallPrefab : null;
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;

        foreach (Transform child in go.transform)
            SetLayerRecursive(child.gameObject, layer);
    }
}
