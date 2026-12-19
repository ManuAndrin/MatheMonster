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
    private Text _remainingCountText;
    private int _serverRemainingOverride = -1;

    private void Awake()
    {
        Instance = this;
        _rect = GetComponent<RectTransform>();
        if (_button == null) _button = GetComponent<Button>();
        EnsureRemainingCountLabel();
        RefreshRemainingCount();
    }

    private void Update()
    {
        if (_button == null) _button = GetComponent<Button>();
        RefreshRemainingCount();
    }

    /// <summary>
    /// Multiplayer state updates can set the server-authoritative public count.
    /// Pass a negative value to return to the local BagManager count.
    /// </summary>
    public void SetServerRemainingCount(int count)
    {
        _serverRemainingOverride = count;
        RefreshRemainingCount();
    }

    private int GetRemainingCount()
    {
        if (_serverRemainingOverride >= 0)
            return _serverRemainingOverride;
        return BagManager.Instance != null
            ? BagManager.Instance.RemainingCount(Kind)
            : 0;
    }

    private void RefreshRemainingCount()
    {
        int remaining = GetRemainingCount();
        if (_remainingCountText != null)
            _remainingCountText.text = remaining.ToString();

        if (_button != null && _button.interactable != (remaining > 0))
            _button.interactable = remaining > 0;
    }

    private void EnsureRemainingCountLabel()
    {
        if (_rect == null) return;

        Transform existing = transform.Find("RemainingCount");
        if (existing != null)
        {
            _remainingCountText = existing.GetComponent<Text>();
            return;
        }

        var labelObject = new GameObject("RemainingCount", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        labelObject.transform.SetParent(transform, false);
        var labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.5f, 0f);
        labelRect.anchorMax = new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -4f);
        labelRect.sizeDelta = new Vector2(Mathf.Max(72f, _rect.rect.width + 24f), 26f);

        _remainingCountText = labelObject.GetComponent<Text>();
        _remainingCountText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _remainingCountText.fontSize = 18;
        _remainingCountText.fontStyle = FontStyle.Bold;
        _remainingCountText.alignment = TextAnchor.MiddleCenter;
        _remainingCountText.color = Color.white;
        _remainingCountText.raycastTarget = false;
        _remainingCountText.text = GetRemainingCount().ToString();
    }

    public void OnClick()
    {
        if (tileRack == null)
            tileRack = FindFirstObjectByType<TileRackUI>();

        if (tileRack == null)
        {
            Debug.LogWarning("[BagButton] No TileRackUI found.");
            return;
        }

        // In a network match, the server chooses the tile and sends the
        // owner's updated private rack. Never draw locally in parallel.
        PlayModeMultiplayerClient multiplayer = PlayModeMultiplayerClient.Instance;
        if (multiplayer != null && multiplayer.IsSessionActive)
        {
            if (multiplayer.IsConnected)
                multiplayer.DrawFromBag(Kind);
            return;
        }

        if (BagManager.Instance == null)
        {
            Debug.LogWarning("[BagButton] BagManager not present.");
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