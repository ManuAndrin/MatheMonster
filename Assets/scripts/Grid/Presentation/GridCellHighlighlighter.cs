using UnityEngine;

/// <summary>
/// Draws a square outline around a single grid cell.
/// Used by GridDragController to show where a dragged ball will land.
/// </summary>
public class GridCellHighlighter : MonoBehaviour
{
    [Header("Appearance")]
    public float LineWidth = 0.06f;
    public Color EmptyColor =
    new Color(0xAB / 255f, 0xCF / 255f, 0x5F / 255f, 0.9f); // #ABCF5F

    public Color OccupiedColor =
    new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 0.9f); // #E5BE3E
    public int SortingOrder = 3;  // Above balls (1) and tendrils (2)

    private LineRenderer _line;

    private void Awake()
    {
        var go = new GameObject("HighlightLine");
        go.transform.SetParent(transform, false);

        _line = go.AddComponent<LineRenderer>();
        _line.useWorldSpace = false;
        _line.loop = true;
        _line.positionCount = 4;
        _line.numCapVertices = 0;
        _line.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        _line.startWidth = LineWidth;
        _line.endWidth = LineWidth;
        _line.sortingOrder = SortingOrder;
        _line.enabled = false;
    }

    private void OnDestroy()
    {
        if (_line != null && _line.sharedMaterial != null)
            Destroy(_line.sharedMaterial);
    }

    public void Show(Vector3 cellCenter, bool isOccupied)
    {
        if (_line == null) return;

        _line.enabled = true;
        transform.position = cellCenter;

        // Size of a cell is 1x1, so the half-extents are 0.5
        float h = 0.5f;
        _line.SetPosition(0, new Vector3(-h, -h, 0f));
        _line.SetPosition(1, new Vector3(-h,  h, 0f));
        _line.SetPosition(2, new Vector3( h,  h, 0f));
        _line.SetPosition(3, new Vector3( h, -h, 0f));

        Color c = isOccupied ? OccupiedColor : EmptyColor;
        _line.startColor = c;
        _line.endColor = c;
    }

    public void Hide()
    {
        if (_line != null) _line.enabled = false;
    }
}