using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws the grid plus a soft, fading hover glow around the cell under the
/// pointer. The glow is made from short edge segments so it can fall off
/// across nearby cells and linger briefly behind a moving pointer.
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
    public int SortingOrder = -100;
    public string SortingLayer = "Default";

    [Header("Range")]
    [Tooltip("Padding in cells beyond the visible area.")]
    public int ExtraCellsAroundView = 2;
    [Tooltip("Minimum visible thickness of normal grid lines, in screen pixels.")]
    [Min(0.1f)] public float MinimumLineWidthPixels = 1.25f;

    [Header("Hover Glow")]
    [Tooltip("Color of the grid edges illuminated by the pointer.")]
    public Color GlowColor = new Color(0.45f, 0.82f, 1f, 0.9f);
    [Min(0.01f)] public float GlowLineWidth = 0.075f;
    [Tooltip("Minimum visible thickness of hover glow lines, in screen pixels.")]
    [Min(0.1f)] public float MinimumGlowLineWidthPixels = 2f;
    [Tooltip("How many cells around the pointer receive glow. Set to 0 to illuminate only the hovered cell.")]
    [Min(0)] public int GlowRadiusCells = 1;
    [Tooltip("Distance in grid cells over which each glow source fades outward. Independent of the active glow radius.")]
    [Min(0.1f)] public float GlowFadeDistanceCells = 2f;
    [Tooltip("How quickly the glow turns off after the pointer leaves. Higher values fade faster (intensity per second).")]
    [Min(0.01f)] public float GlowFadeSpeed = 2.5f;
    [Tooltip("Number of short pieces used to create a smooth brightness gradient along each grid edge.")]
    [Range(8, 48)] public int GlowSegmentsPerEdge = 32;

    private GridBoardManager _board;
    private readonly List<LineRenderer> _pool = new List<LineRenderer>();
    private readonly List<LineRenderer> _glowPool = new List<LineRenderer>();
    private readonly Dictionary<Vector2Int, float> _hoverGlow =
        new Dictionary<Vector2Int, float>();
    private readonly List<Vector2Int> _glowCellsToRemove = new List<Vector2Int>();
    private readonly List<KeyValuePair<Vector2Int, float>> _glowCellsToUpdate =
        new List<KeyValuePair<Vector2Int, float>>();
    private readonly Dictionary<Vector3Int, float> _edgeIntensities =
        new Dictionary<Vector3Int, float>();

    private Material _lineMaterial;
    private Vector4 _lastViewRect;
    private bool _lastRangeValid;
    public int OverrideLayerIndex = -1;

    private MiniBoardWindow _miniWindow;

    private void Awake()
    {
        _board = GetComponent<GridBoardManager>();
        if (TargetCamera == null) TargetCamera = Camera.main;
        _miniWindow = GetComponentInParent<MiniBoardWindow>();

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
        if (TargetCamera == null || _board == null) return;

        // Rebuild the continuous background grid only when the visible range changes.
        float halfH = TargetCamera.orthographicSize;
        float halfW = halfH * TargetCamera.aspect;
        Vector3 cameraPosition = TargetCamera.transform.position;

        int minX = Mathf.FloorToInt((cameraPosition.x - halfW) / GridBoard.CellSize) - ExtraCellsAroundView;
        int maxX = Mathf.CeilToInt((cameraPosition.x + halfW) / GridBoard.CellSize) + ExtraCellsAroundView;
        int minY = Mathf.FloorToInt((cameraPosition.y - halfH) / GridBoard.CellSize) - ExtraCellsAroundView;
        int maxY = Mathf.CeilToInt((cameraPosition.y + halfH) / GridBoard.CellSize) + ExtraCellsAroundView;

        var rect = new Vector4(minX, minY, maxX, maxY);
        if (!_lastRangeValid || rect != _lastViewRect)
        {
            _lastViewRect = rect;
            _lastRangeValid = true;
            Rebuild(minX, maxX, minY, maxY);
        }

        UpdateLineWidths();
        UpdateHoverGlow();
    }

    private void Rebuild(int minX, int maxX, int minY, int maxY)
    {
        int used = 0;

        float left = (minX - 0.5f) * GridBoard.CellSize;
        float right = (maxX + 0.5f) * GridBoard.CellSize;
        float bottom = (minY - 0.5f) * GridBoard.CellSize;
        float top = (maxY + 0.5f) * GridBoard.CellSize;

        for (int x = minX; x <= maxX + 1; x++)
        {
            float worldX = (x - 0.5f) * GridBoard.CellSize;
            var line = GetOrCreateBaseLine(used++, "Grid V");
            SetLine(line, new Vector3(worldX, bottom, 0f), new Vector3(worldX, top, 0f));
        }

        for (int y = minY; y <= maxY + 1; y++)
        {
            float worldY = (y - 0.5f) * GridBoard.CellSize;
            var line = GetOrCreateBaseLine(used++, "Grid H");
            SetLine(line, new Vector3(left, worldY, 0f), new Vector3(right, worldY, 0f));
        }

        for (int i = used; i < _pool.Count; i++)
            if (_pool[i] != null) _pool[i].enabled = false;
    }

    private void UpdateHoverGlow()
    {
        float deltaTime = Time.unscaledDeltaTime;

        // Fade old hover positions. Entries are removed once effectively invisible.
        _glowCellsToRemove.Clear();
        _glowCellsToUpdate.Clear();
        foreach (var entry in _hoverGlow)
        {
            float faded = Mathf.MoveTowards(entry.Value, 0f, GlowFadeSpeed * deltaTime);
            if (faded <= 0.005f)
                _glowCellsToRemove.Add(entry.Key);
            else
                _glowCellsToUpdate.Add(new KeyValuePair<Vector2Int, float>(entry.Key, faded));
        }

        // Apply changes after enumeration so the dictionary isn't modified
        // while its enumerator is active.
        foreach (var entry in _glowCellsToUpdate)
            _hoverGlow[entry.Key] = entry.Value;
        foreach (var cell in _glowCellsToRemove)
            _hoverGlow.Remove(cell);

        // The rack and mini-board panel are screen-space interaction layers
        // above the main board. Do not leave a main-board glow visible through
        // the mini board while the pointer is interacting with that panel.
        bool pointerOverRack = TileRackUI.IsPointerOverRack(Input.mousePosition);
        bool pointerOverOtherBoardPanel = IsPointerOverOtherBoardPanel();
        if (pointerOverRack || pointerOverOtherBoardPanel)
            _hoverGlow.Clear();

        // Add a soft radial falloff around the cell currently under the pointer.
        if (!pointerOverRack && !pointerOverOtherBoardPanel &&
            TryGetPointerCell(out Vector2Int hoveredCell))
        {
            int radius = Mathf.Max(0, GlowRadiusCells);
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    float distance = Mathf.Sqrt(x * x + y * y);
                    if (distance > radius) continue;

                    float falloff = 1f - distance / (radius + 1f);
                    float strength = falloff * falloff;
                    if (strength <= 0.005f) continue;

                    Vector2Int cell = hoveredCell + new Vector2Int(x, y);
                    if (!_hoverGlow.TryGetValue(cell, out float current) || strength > current)
                        _hoverGlow[cell] = strength;
                }
            }
        }

        BuildGlowEdges();
    }

    private bool IsPointerOverOtherBoardPanel()
    {
        var dragController = GridDragController.InstanceOrNull;
        if (dragController == null || dragController.Boards == null)
            return false;

        foreach (var context in dragController.Boards)
        {
            if (context == null || context.Board == null ||
                context.Board == _board || context.UiRect == null)
                continue;

            if (RectTransformUtility.RectangleContainsScreenPoint(
                    context.UiRect, Input.mousePosition, null))
                return true;
        }

        return false;
    }

    private bool TryGetPointerCell(out Vector2Int cell)
    {
        cell = default;
        Vector3 world;

        if (TargetCamera.targetTexture != null)
        {
            // RenderTexture cameras (the mini board) map through their UI panel.
            if (_miniWindow == null || _miniWindow.UiRect == null ||
                !RectTransformUtility.RectangleContainsScreenPoint(
                    _miniWindow.UiRect, Input.mousePosition, null))
                return false;

            world = _miniWindow.ScreenToWorldPoint(Input.mousePosition);
        }
        else
        {
            if (!TargetCamera.pixelRect.Contains(Input.mousePosition))
                return false;

            world = TargetCamera.ScreenToWorldPoint(Input.mousePosition);
        }

        cell = _board.WorldToCell(world);
        return true;
    }

    private void BuildGlowEdges()
    {
        _edgeIntensities.Clear();

        float cellSize = GridBoard.CellSize;
        int segments = Mathf.Clamp(GlowSegmentsPerEdge, 8, 48);
        float falloffDistance = Mathf.Max(0.1f, GlowFadeDistanceCells);
        // Include every cell whose edge segments can fall within the configured
        // fade distance. This is independent of how many glow sources are active.
        int extent = Mathf.CeilToInt(falloffDistance + 0.5f);

        // Each source is a hovered cell position that is still fading out.
        // Evaluate brightness at many points along nearby grid edges instead
        // of assigning one brightness value to an entire neighboring cell.
        foreach (var source in _hoverGlow)
        {
            Vector2 sourceCenter = new Vector2(
                source.Key.x * cellSize,
                source.Key.y * cellSize);

            for (int y = -extent; y <= extent; y++)
            {
                for (int x = -extent; x <= extent; x++)
                {
                    int cellX = source.Key.x + x;
                    int cellY = source.Key.y + y;

                    // Draw each unique grid edge once: right and top edges
                    // cover the complete grid without doubled shared edges.
                    for (int segment = 0; segment < segments; segment++)
                    {
                        float t0 = segment / (float)segments;
                        float t1 = (segment + 1) / (float)segments;
                        float tm = (t0 + t1) * 0.5f;

                        float rightX = (cellX + 0.5f) * cellSize;
                        float edgeBottom = (cellY - 0.5f) * cellSize;
                        float edgeTop = (cellY + 0.5f) * cellSize;
                        float rightY = Mathf.Lerp(edgeBottom, edgeTop, tm);
                        float rightDistance = DistanceOutsideCell(
                            new Vector2(rightX, rightY), sourceCenter, cellSize) / cellSize;
                        float rightStrength = GetGlowFalloff(rightDistance, falloffDistance) * source.Value;
                        if (rightStrength > 0.005f)
                        {
                            AddEdge(new Vector3Int(cellX + 1, cellY, segment), rightStrength);
                        }

                        float topY = (cellY + 0.5f) * cellSize;
                        float edgeLeft = (cellX - 0.5f) * cellSize;
                        float edgeRight = (cellX + 0.5f) * cellSize;
                        float topX = Mathf.Lerp(edgeLeft, edgeRight, tm);
                        float topDistance = DistanceOutsideCell(
                            new Vector2(topX, topY), sourceCenter, cellSize) / cellSize;
                        float topStrength = GetGlowFalloff(topDistance, falloffDistance) * source.Value;
                        if (topStrength > 0.005f)
                        {
                            AddEdge(new Vector3Int(cellX, cellY + 1, segments + segment), topStrength);
                        }
                    }
                }
            }
        }

        int used = 0;
        float glowWidth = GetMinimumWorldWidth(GlowLineWidth, MinimumGlowLineWidthPixels);

        foreach (var entry in _edgeIntensities)
        {
            Vector3Int edge = entry.Key;
            int segment = edge.z < segments ? edge.z : edge.z - segments;
            float t0 = segment / (float)segments;
            float t1 = (segment + 1) / (float)segments;
            Vector3 a;
            Vector3 b;

            if (edge.z < segments)
            {
                float x = (edge.x - 0.5f) * cellSize;
                float bottom = (edge.y - 0.5f) * cellSize;
                float top = (edge.y + 0.5f) * cellSize;
                a = new Vector3(x, Mathf.Lerp(bottom, top, t0), 0f);
                b = new Vector3(x, Mathf.Lerp(bottom, top, t1), 0f);
            }
            else
            {
                float y = (edge.y - 0.5f) * cellSize;
                float left = (edge.x - 0.5f) * cellSize;
                float right = (edge.x + 0.5f) * cellSize;
                a = new Vector3(Mathf.Lerp(left, right, t0), y, 0f);
                b = new Vector3(Mathf.Lerp(left, right, t1), y, 0f);
            }

            LineRenderer line = GetOrCreateGlowLine(used++);
            SetLine(line, a, b);

            Color color = GlowColor;
            color.a *= entry.Value;
            line.startColor = color;
            line.endColor = color;
            line.startWidth = glowWidth;
            line.endWidth = glowWidth;
        }

        for (int i = used; i < _glowPool.Count; i++)
            if (_glowPool[i] != null) _glowPool[i].enabled = false;
    }

    // Distance from the hovered cell's rectangular boundary.
    // The hovered cell's own border is distance 0; each parallel grid line
    // one cell farther away is distance 1, regardless of which side is measured.
    private static float DistanceOutsideCell(Vector2 point, Vector2 cellCenter, float cellSize)
    {
        float halfCell = cellSize * 0.5f;
        float dx = Mathf.Max(Mathf.Abs(point.x - cellCenter.x) - halfCell, 0f);
        float dy = Mathf.Max(Mathf.Abs(point.y - cellCenter.y) - halfCell, 0f);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static float GetGlowFalloff(float distanceInCells, float falloffDistance)
    {
        if (falloffDistance <= 0f || distanceInCells >= falloffDistance)
            return 0f;

        float t = 1f - distanceInCells / falloffDistance;
        // Smoothstep gives a continuous, soft fade rather than a visible
        // boundary between fully lit and dim neighboring cells.
        return t * t * (3f - 2f * t);
    }

    private void AddEdge(Vector3Int edge, float intensity)
    {
        if (!_edgeIntensities.TryGetValue(edge, out float current) || intensity > current)
            _edgeIntensities[edge] = intensity;
    }

    private void UpdateLineWidths()
    {
        float baseWidth = GetMinimumWorldWidth(LineWidth, MinimumLineWidthPixels);
        foreach (var line in _pool)
        {
            if (line == null) continue;
            line.startWidth = baseWidth;
            line.endWidth = baseWidth;
        }
    }

    private float GetMinimumWorldWidth(float requestedWidth, float minimumPixels)
    {
        int pixelHeight = TargetCamera.targetTexture != null
            ? TargetCamera.targetTexture.height
            : TargetCamera.pixelHeight;
        if (pixelHeight <= 0) pixelHeight = Screen.height;
        float worldUnitsPerPixel = (TargetCamera.orthographicSize * 2f) / Mathf.Max(1, pixelHeight);
        return Mathf.Max(requestedWidth, worldUnitsPerPixel * minimumPixels);
    }

    private LineRenderer GetOrCreateBaseLine(int index, string label)
    {
        if (index < _pool.Count && _pool[index] != null)
        {
            _pool[index].enabled = true;
            return _pool[index];
        }

        while (_pool.Count <= index) _pool.Add(null);

        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.layer = OverrideLayerIndex >= 0 ? OverrideLayerIndex : gameObject.layer;

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.numCapVertices = 0;
        line.sharedMaterial = _lineMaterial;
        line.startWidth = LineWidth;
        line.endWidth = LineWidth;
        line.startColor = LineColor;
        line.endColor = LineColor;
        line.sortingLayerName = SortingLayer;
        line.sortingOrder = SortingOrder;
        _pool[index] = line;
        return line;
    }

    private LineRenderer GetOrCreateGlowLine(int index)
    {
        if (index < _glowPool.Count && _glowPool[index] != null)
        {
            _glowPool[index].enabled = true;
            return _glowPool[index];
        }

        while (_glowPool.Count <= index) _glowPool.Add(null);

        var go = new GameObject("Grid Hover Glow");
        go.transform.SetParent(transform, false);
        go.layer = OverrideLayerIndex >= 0 ? OverrideLayerIndex : gameObject.layer;

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.numCapVertices = 0;
        line.sharedMaterial = _lineMaterial;
        line.startWidth = GlowLineWidth;
        line.endWidth = GlowLineWidth;
        line.startColor = GlowColor;
        line.endColor = GlowColor;
        line.sortingLayerName = SortingLayer;
        line.sortingOrder = SortingOrder + 1;
        _glowPool[index] = line;
        return line;
    }

    private static void SetLine(LineRenderer line, Vector3 a, Vector3 b)
    {
        line.SetPosition(0, a);
        line.SetPosition(1, b);
    }
}