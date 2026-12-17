
using UnityEngine;

/// <summary>
/// Creates grid balls. Every ball uses the same unified prefab.
/// Content interpretation controls behaviour and sprite selection,
/// not prefab selection.
/// </summary>
public static class GridBallFactory
{
    public static bool DiagnosticsEnabled = true;

    public static GameObject SpawnBall(
        GridBoardManager board,
        Vector2Int cell,
        string content,
        bool isTriangle,
        Transform parent,
        int layerIndex = 0,
        bool isCopy = false,
        bool isMonster = false,
        string spawnSource = "unspecified")
    {
        if (board == null)
        {
            Debug.LogError("[GridBallFactory] null board.");
            return null;
        }

        GameObject source = ResolvePrefab();

        if (DiagnosticsEnabled && string.IsNullOrEmpty(content))
            LogBlankSpawn("BEFORE INSTANTIATE", spawnSource, source, null);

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

        if (DiagnosticsEnabled && string.IsNullOrEmpty(content))
            LogBlankSpawn("AFTER REFRESH", spawnSource, source, go);

        return go;
    }

    private static void LogBlankSpawn(string stage, string spawnSource, GameObject prefab, GameObject instance)
    {
        GameObject target = instance != null ? instance : prefab;
        SpriteRenderer renderer = target != null ? target.GetComponentInChildren<SpriteRenderer>() : null;
        Sprite sprite = renderer != null ? renderer.sprite : null;
        BallSpriteFactory spriteFactory = BallSpriteFactory.Instance;
        BallTypeDefinition emptyDefinition = spriteFactory != null
            ? spriteFactory.FindDefinition(string.Empty, BallShape.Text)
            : null;

        string spriteInfo = sprite == null
            ? "null"
            : sprite.name + " rect=" + sprite.rect.width.ToString("0.#") + "x" + sprite.rect.height.ToString("0.#") +
              " PPU=" + sprite.pixelsPerUnit.ToString("0.#");
        string factoryInfo = spriteFactory == null
            ? "BallSpriteFactory.Instance=NULL"
            : "EmptyText=" + DescribeSprite(spriteFactory.EmptyText) +
              "; Empty/Text definition=" + DescribeSprite(emptyDefinition != null ? emptyDefinition.Sprite : null);

        string transformInfo = target == null
            ? "target=NULL"
            : "localScale=" + target.transform.localScale + "; lossyScale=" + target.transform.lossyScale;
        string rendererTransformInfo = renderer == null
            ? "SpriteRenderer=NULL"
            : "rendererLocalScale=" + renderer.transform.localScale +
              "; rendererLossyScale=" + renderer.transform.lossyScale;
        string boundsInfo = renderer == null ? "rendererBounds=NULL" : "rendererBounds=" + renderer.bounds.size;
        BallNumber ball = instance != null ? instance.GetComponent<BallNumber>() : null;
        string contentInfo = ball == null
            ? "inputMode=<not instantiated>; displayedKey=<not instantiated>; rawContent=<not instantiated>"
            : "inputMode=" + ball.InputMode +
              "; displayedKey='" + ball.GetRawDisplayedKey() + "'" +
              "; rawContent='" + ball.GetContentForAvailability() + "'" +
              "; isSolverOutput=" + ball.IsSolverOutput;
        Debug.Log(
            "[BlankBallDiagnostics] " + stage + " source=" + spawnSource +
            "; prefab=" + (prefab != null ? prefab.name : "NULL") +
            "; instance=" + (instance != null ? instance.name : "not instantiated") +
            "; " + contentInfo +
            "; sprite=" + spriteInfo + "; " + transformInfo + "; " + rendererTransformInfo +
            "; " + boundsInfo + "; " + factoryInfo,
            target);
    }

    private static string DescribeSprite(Sprite sprite)
    {
        return sprite == null
            ? "null"
            : sprite.name + " rect=" + sprite.rect.width.ToString("0.#") + "x" +
              sprite.rect.height.ToString("0.#") + " PPU=" + sprite.pixelsPerUnit.ToString("0.#");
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
