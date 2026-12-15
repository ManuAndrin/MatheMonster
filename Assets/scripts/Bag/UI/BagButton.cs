using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI Button that requests a draw from the BagManager when clicked and
/// routes the drawn content into the tile rack.
/// </summary>
public class BagButton : MonoBehaviour
{
    public static BagButton Instance { get; private set; }

    [Tooltip("Tile rack to add drawn content to.")]
    [SerializeField] private TileRackUI tileRack;

    [Tooltip("Which bag this button draws from.")]
    public BagKind Kind = BagKind.Regular;

    private Button _button;
    private RectTransform _rect;

    private void Awake()
    {
        Instance = this;
        _rect = GetComponent<RectTransform>();
        if (_button == null) _button = GetComponent<Button>();
    }

    private void Update()
    {
        if (_button == null) _button = GetComponent<Button>();

        if (_button != null && BagManager.Instance != null)
        {
            bool interactable = !BagManager.Instance.IsEmpty();
            if (_button.interactable != interactable)
                _button.interactable = interactable;
        }
    }

    public void OnClick()
    {
        if (BagManager.Instance == null)
        {
            Debug.LogWarning("[BagButton] BagManager not present.");
            return;
        }

        if (tileRack == null)
            tileRack = FindFirstObjectByType<TileRackUI>();

        if (tileRack == null)
        {
            Debug.LogWarning("[BagButton] No TileRackUI found.");
            return;
        }

        BagManager.Instance.RequestDraw(Kind, content =>
        {
            if (string.IsNullOrEmpty(content)) return;

            tileRack.AddTile(content, true, Kind == BagKind.Monster);
        });
    }

    public bool IsMouseOver()
    {
        if (_rect == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(
            _rect, Input.mousePosition, null);
    }
}