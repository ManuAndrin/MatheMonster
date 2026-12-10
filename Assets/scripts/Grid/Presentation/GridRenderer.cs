using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws a subtle grid of lines for a board. Infinite: only draws cells
/// visible to the target camera, so the cost is bounded by screen area.
/// Attach to the same GameObject as GridBoardManager or anywhere convenient.
/// </summary>
[RequireComponent(typeof(GridBoardManager))]
public class GridRenderer : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Camera whose view defines what to draw. Leave null to use Camera.main.")]
    public Camera TargetCamera;

    [Header("Appearance")]
    public Color LineColor = new Color(0.28f, 0.32f, 0.38f, 0.35f);
    public float LineWidth = 0.02f;
    public int SortingOrder = -100;   // behind everything else
    public string SortingLayer = "Default";

    [Header("Range")]
    [Tooltip("Padding in cells beyond the visible area. Small number keeps the pool small.")]
    public int ExtraCellsAroundView = 2;

    private GridBoardManager _board;
    private readonly List<LineRenderer> _pool = new List<LineRenderer>();
    private Material _lineMaterial;
    private Vector4 _lastViewRect;   // (minX, minY, maxX, maxY) in cells
    private bool _lastRangeValid;
    public int OverrideLayerIndex = -1;


    private void Awake()
    {
        _board = GetComponent<GridBoardManager>();
        if (TargetCamera == null) TargetCamera = Camera.main;

        var shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("GridRenderer: Sprites/Default shader not found.", this);
            enabled = false;
            return;
        }
        _lineMaterial = new Material(shader);
    }

    private void OnDestroy()
    {
        if (_lineMaterial != null) Destroy(_lineMaterial);
    }

    private void LateUpdate()
    {
        if (TargetCamera == null) return;

        // Compute the visible cell rectangle in cell coordinates.
        float halfH = TargetCamera.orthographicSize;
        float halfW = halfH * TargetCamera.aspect;
        Vector3 c = TargetCamera.transform.position;

        int minX = Mathf.FloorToInt((c.x - halfW) / GridBoard.CellSize) - ExtraCellsAroundView;
        int maxX = Mathf.CeilToInt((c.x + halfW) / GridBoard.CellSize) + ExtraCellsAroundView;
        int minY = Mathf.FloorToInt((c.y - halfH) / GridBoard.CellSize) - ExtraCellsAroundView;
        int maxY = Mathf.CeilToInt((c.y + halfH) / GridBoard.CellSize) + ExtraCellsAroundView;

        var rect = new Vector4(minX, minY, maxX, maxY);
        if (_lastRangeValid && rect == _lastViewRect) return;   // nothing changed
        _lastViewRect = rect;
        _lastRangeValid = true;

        Rebuild(minX, maxX, minY, maxY);
    }

        private void Rebuild(int minX, int maxX, int minY, int maxY)
    {
        int used = 0;

        // Cell (x, y) is centered at world (x, y), so its boundaries are at
        // x±0.5 and y±0.5. Draw lines at those boundaries.
        float left   = (minX - 0.5f) * GridBoard.CellSize;
        float right  = (maxX + 0.5f) * GridBoard.CellSize;
        float bottom = (minY - 0.5f) * GridBoard.CellSize;
        float top    = (maxY + 0.5f) * GridBoard.CellSize;

        // Vertical lines
        for (int x = minX; x <= maxX + 1; x++)
        {
            float wx = (x - 0.5f) * GridBoard.CellSize;
            var lr = GetOrCreateLine(used++, "Grid V");
            SetLine(lr, new Vector3(wx, bottom, 0f), new Vector3(wx, top, 0f));
        }

        // Horizontal lines
        for (int y = minY; y <= maxY + 1; y++)
        {
            float wy = (y - 0.5f) * GridBoard.CellSize;
            var lr = GetOrCreateLine(used++, "Grid H");
            SetLine(lr, new Vector3(left, wy, 0f), new Vector3(right, wy, 0f));
        }

        // Disable any pooled lines we didn't use this frame.
        for (int i = used; i < _pool.Count; i++)
            if (_pool[i] != null) _pool[i].enabled = false;
    }

    private LineRenderer GetOrCreateLine(int index, string label)
    {
        if (index < _pool.Count)
        {
            var existing = _pool[index];
            if (existing != null) { existing.enabled = true; return existing; }
        }
        while (_pool.Count <= index) _pool.Add(null);

        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
                go.layer = OverrideLayerIndex >= 0 ? OverrideLayerIndex : gameObject.layer;

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.numCapVertices = 0;
        lr.sharedMaterial = _lineMaterial;
        lr.startWidth = LineWidth;
        lr.endWidth = LineWidth;
        lr.startColor = LineColor;
        lr.endColor = LineColor;
        lr.sortingLayerName = SortingLayer;
        lr.sortingOrder = SortingOrder;
        _pool[index] = lr;
        return lr;
    }

    private void SetLine(LineRenderer lr, Vector3 a, Vector3 b)
    {
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
    }
}