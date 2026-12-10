using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws a colored background sprite behind every bracketed cell on a board.
/// Listens to the board's BracketChanged event and CellChanged event
/// (for clears). Sorting order 0, below balls at 1.
/// </summary>
[RequireComponent(typeof(GridBoardManager))]
public class GridBracketRenderer : MonoBehaviour
{
    [Header("Level Colors")]
    public Color Level1Color =
    new Color(0x30 / 255f, 0xBA / 255f, 0xB3 / 255f, 0.85f); // #30BAB3

    public Color Level2Color =
        new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 0.85f); // #E5BE3E

    public Color Level3Color =
        new Color(0xF1 / 255f, 0x8B / 255f, 0x49 / 255f, 0.85f); // #F18B49

    public Color ErrorColor =
        new Color(0xE2 / 255f, 0x65 / 255f, 0x60 / 255f, 0.9f); // #E26560

    [Header("Layout")]
    public int   SortingOrder = -1;
    public float Inset = 0.04f;   // shrink each cell slightly so brackets don't touch

    private GridBoardManager _board;
    private Material _material;
    private readonly Dictionary<Vector2Int, SpriteRenderer> _quads =
        new Dictionary<Vector2Int, SpriteRenderer>();
    private readonly Dictionary<Vector2Int, int> _errorLevels =
        new Dictionary<Vector2Int, int>();   // used in Stage 3

    private void Awake()
    {
        _board = GetComponent<GridBoardManager>();

        var shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("GridBracketRenderer: Sprites/Default shader not found.", this);
            enabled = false;
            return;
        }
        _material = new Material(shader);
    }

    private void OnEnable()
    {
        if (_board != null)
        {
            _board.BracketChanged += OnBracketChanged;
            _board.CellChanged    += OnCellChanged;
        }
    }

    private void OnDisable()
    {
        if (_board != null)
        {
            _board.BracketChanged -= OnBracketChanged;
            _board.CellChanged    -= OnCellChanged;
        }
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }

    private void OnBracketChanged(Vector2Int cell, int level)
    {
        RefreshCell(cell);
    }

    private void OnCellChanged(Vector2Int cell, BallNumber ball)
    {
        // A ball leaving a cell should be accompanied by ClearBracket by the
        // caller. But ClearAll wipes brackets without firing BracketChanged,
        // so re-check here too.
        RefreshCell(cell);
    }

    /// <summary>
    /// Public entry point for Stage 3 (solver) to paint a failed bracket
    /// group red. Pass level 0 to clear the error.
    /// </summary>
    public void SetError(Vector2Int cell, bool isError)
    {
        if (isError)
        {
            if (_errorLevels.ContainsKey(cell)) return;
            _errorLevels[cell] = _board.GetBracketLevel(cell);
        }
        else
        {
            if (!_errorLevels.Remove(cell)) return;
        }
        RefreshCell(cell);
    }

  private void RefreshCell(Vector2Int cell)
    {
        int level = _board.GetBracketLevel(cell);

        // A cell without a bracket has no quad, regardless of error state.
        if (level == 0)
        {
            _errorLevels.Remove(cell);
            if (_quads.TryGetValue(cell, out var existing) && existing != null)
            {
                Destroy(existing.gameObject);
                _quads.Remove(cell);
            }
            return;
        }

        bool error = _errorLevels.ContainsKey(cell);

        if (!_quads.TryGetValue(cell, out var quad) || quad == null)
        {
            var go = new GameObject($"Bracket_{cell.x}_{cell.y}");
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;

            quad = go.AddComponent<SpriteRenderer>();
            quad.sprite = BuildSolidSprite();
            quad.sharedMaterial = _material;
            quad.sortingOrder = SortingOrder;
            _quads[cell] = quad;
        }

        Vector3 center = _board.CellToWorld(cell);
        quad.transform.position = new Vector3(center.x, center.y, -0.02f);

        float size = 1f - 2f * Inset;
        quad.transform.localScale = new Vector3(size, size, 1f);

        quad.color = error ? ErrorColor : ColorForLevel(level);
    }

    private Color ColorForLevel(int level)
    {
        switch (level)
        {
            case 3:  return Level3Color;
            case 2:  return Level2Color;
            case 1:  return Level1Color;
            default: return Color.clear;
        }
    }

    private static Sprite _solidSprite;
    private static Sprite BuildSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;

        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
        };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();

        _solidSprite = Sprite.Create(
            tex,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit: 1f);
        _solidSprite.hideFlags = HideFlags.HideAndDontSave;
        return _solidSprite;
    }

        /// <summary>Re-check every tracked cell (called after wholesale changes).</summary>
    public void RefreshAll()
    {
        var toRemove = new List<Vector2Int>();
        foreach (var kv in _quads)
        {
            int level = _board.GetBracketLevel(kv.Key);
            bool err = _errorLevels.ContainsKey(kv.Key);
            if (level == 0 && !err) toRemove.Add(kv.Key);
        }
        foreach (var cell in toRemove)
        {
            if (_quads.TryGetValue(cell, out var quad) && quad != null)
                Destroy(quad.gameObject);
            _quads.Remove(cell);
            _errorLevels.Remove(cell);
        }

        foreach (var kv in _board.Board.AllBracketCells)
            RefreshCell(kv.Key);
    }
}