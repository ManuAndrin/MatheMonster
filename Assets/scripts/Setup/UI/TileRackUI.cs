using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TileRackUI : MonoBehaviour
{
    public const int MaxHandSize = 18;

    private const float TileSize = 80f;
    private const float PreferredTileSpacing = 90f;
    private const float RackPanelWidth = 820f;
    private const float RackPanelHeight = 120f;
    private const float PreviewAlpha = 0.36f;
    private const float OverlapStagger = 5f;
    private const float HoverLift = 16f;

    private GameObject _hoveredTile;

    private RectTransform _contentRect;
    private RectTransform _panelRect;
    private readonly RackEntry?[] _slots = new RackEntry?[MaxHandSize];
    private HandManager _handManager;
    private CanvasGroup _dragTileGroup;

    private GameObject _insertionPreview;
    private int _previewInsertionIndex = -1;
    private string _previewContent;
    private bool _previewIsBagBall;
    private bool _previewIsMonster;
    private bool _previewIsMultiBall;

    public struct RackEntry
    {
        public string Id;
        public string Content;
        public bool IsBagBall;
        public bool IsMonster;
        public bool IsMultiBall;
        public GameObject GameObject;
    }

    public void Initialize(Transform canvasTransform, HandManager handManager)
    {
        _handManager = handManager;

        var panelGo = new GameObject("TileRackPanel");
        panelGo.transform.SetParent(canvasTransform, false);
        var panelRect = panelGo.AddComponent<RectTransform>();
        panelGo.AddComponent<CanvasRenderer>();
        // Keep the rack 20 UI units from the right edge, matching
        // the mini board's 20-unit margin from the left edge.
        panelRect.anchorMin = new Vector2(1f, 0.02f);
        panelRect.anchorMax = new Vector2(1f, 0.02f);
        panelRect.pivot = new Vector2(1f, 0f);
        panelRect.anchoredPosition = new Vector2(-20f, 0f);
        panelRect.sizeDelta = new Vector2(RackPanelWidth, RackPanelHeight);
        _panelRect = panelRect;

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0x18 / 255f, 0x1E / 255f, 0x28 / 255f, 0.95f);
        bg.raycastTarget = false;

        var scrollGo = new GameObject("Scroll");
        scrollGo.transform.SetParent(panelGo.transform, false);
        var scrollRectTransform = scrollGo.AddComponent<RectTransform>();
        scrollRectTransform.anchorMin = Vector2.zero;
        scrollRectTransform.anchorMax = Vector2.one;
        scrollRectTransform.offsetMin = new Vector2(10f, 10f);
        scrollRectTransform.offsetMax = new Vector2(-10f, -10f);

        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        scrollRect.viewport = scrollRectTransform;
        scrollRect.horizontal = false;
        scrollRect.vertical = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        var contentGo = new GameObject("Content");
        contentGo.transform.SetParent(scrollGo.transform, false);
        _contentRect = contentGo.AddComponent<RectTransform>();
        _contentRect.anchorMin = Vector2.zero;
        _contentRect.anchorMax = Vector2.one;
        _contentRect.offsetMin = Vector2.zero;
        _contentRect.offsetMax = Vector2.zero;
        scrollRect.content = _contentRect;
    }

    private float GetAvailableWidth()
    {
        if (_contentRect != null && _contentRect.rect.width > 1f)
            return Mathf.Max(TileSize, _contentRect.rect.width);

        return RackPanelWidth - 20f;
    }

    private float GetTileSpacing(int count)
    {
        if (count <= 1) return PreferredTileSpacing;

        float availableWidth = GetAvailableWidth();
        float spacingThatFits = (availableWidth - TileSize) / (count - 1);
        return Mathf.Max(1f, Mathf.Min(PreferredTileSpacing, spacingThatFits));
    }

    private Vector2 GetSlotPosition(int slotIndex, int count, bool stagger = true)
    {
        if (count <= 0) return Vector2.zero;

        float spacing = GetTileSpacing(count);
        float totalWidth = TileSize + (count - 1) * spacing;
        float firstCenter = -totalWidth * 0.5f + TileSize * 0.5f;
        float verticalOffset = stagger && spacing < TileSize * 0.9f
            ? ((slotIndex & 1) == 0 ? 0f : OverlapStagger)
            : 0f;
        return new Vector2(firstCenter + slotIndex * spacing, verticalOffset);
    }

    private int CountEntries()
    {
        int count = 0;
        for (int i = 0; i < MaxHandSize; i++)
            if (_slots[i] != null) count++;
        return count;
    }

    private List<RackEntry> GetEntries()
    {
        var entries = new List<RackEntry>(MaxHandSize);
        for (int i = 0; i < MaxHandSize; i++)
            if (_slots[i] != null)
                entries.Add(_slots[i].Value);
        return entries;
    }

    private void SetEntries(List<RackEntry> entries)
    {
        for (int i = 0; i < MaxHandSize; i++)
            _slots[i] = i < entries.Count ? entries[i] : null;
    }

    private void UpdateLayout()
    {
        int count = CountEntries();
        for (int i = 0; i < MaxHandSize; i++)
        {
            if (_slots[i] == null) continue;

            var entry = _slots[i].Value;
            if (entry.GameObject == null) continue;

            var rect = entry.GameObject.GetComponent<RectTransform>();
            if (rect != null)
                rect.anchoredPosition = GetSlotPosition(i, count);

            // Keep the visual draw order aligned with the hand order when
            // cards overlap at larger hand sizes.
            entry.GameObject.transform.SetSiblingIndex(i);

            if (entry.GameObject == _hoveredTile && rect != null)
                rect.anchoredPosition += Vector2.up * HoverLift;
        }
    }

    public bool AddTile(
        string content, bool isBagBall, bool isMonster = false, string ballId = null, int insertionIndex = -1)
    {
        if (!CanAcceptTile(isBagBall)) return false;
        if (string.IsNullOrWhiteSpace(ballId))
            ballId = System.Guid.NewGuid().ToString("N");

        bool isMultiBall = isMonster &&
            MultiBallMonsterFactory.FindDefinition(content) != null;

        var entries = GetEntries();
        int targetIndex = insertionIndex;

        // Board-to-rack drops are inserted at the pointer. Other additions
        // (for example, a displaced board occupant) are appended. Snapshot
        // restoration can supply an explicit index to preserve rack order.
        if (targetIndex < 0)
        {
            targetIndex = entries.Count;
            if (IsMouseOver(Input.mousePosition))
                targetIndex = GetInsertionIndex(Input.mousePosition, entries.Count + 1);
        }

        var entry = new RackEntry
        {
            Id = ballId,
            Content = content,
            IsBagBall = isBagBall,
            IsMonster = isMonster,
            IsMultiBall = isMultiBall,
            GameObject = BuildTile(content, isBagBall, isMonster, isMultiBall, ballId, isPreview: false)
        };

        entries.Insert(Mathf.Clamp(targetIndex, 0, entries.Count), entry);
        SetEntries(entries);
        ClearInsertionPreview(false);
        UpdateLayout();
        return true;
    }

    /// <summary>
    /// Adds a group of board balls as one atomic rack operation. Capacity and
    /// mode restrictions are checked for the entire group before any tile is
    /// created, so a failed transfer can never leave a partial group in hand.
    /// </summary>
    public bool AddTiles(IList<(string content, bool isBagBall, bool isMonster)> tiles)
    {
        if (tiles == null || tiles.Count == 0) return false;
        if (CountEntries() + tiles.Count > MaxHandSize) return false;

        for (int i = 0; i < tiles.Count; i++)
        {
            if (!tiles[i].isBagBall && IsRackRestrictedToBagBalls())
                return false;
        }

        var addedEntries = new List<RackEntry>(tiles.Count);
        foreach (var tile in tiles)
        {
            bool isMultiBall = tile.isMonster &&
                MultiBallMonsterFactory.FindDefinition(tile.content) != null;
            string tileId = System.Guid.NewGuid().ToString("N");
            GameObject tileGo = BuildTile(
                tile.content, tile.isBagBall, tile.isMonster, isMultiBall,
                tileId, isPreview: false);
            if (tileGo == null)
            {
                foreach (var added in addedEntries)
                    if (added.GameObject != null) Destroy(added.GameObject);
                return false;
            }

            addedEntries.Add(new RackEntry
            {
                Id = tileId,
                Content = tile.content,
                IsBagBall = tile.isBagBall,
                IsMonster = tile.isMonster,
                IsMultiBall = isMultiBall,
                GameObject = tileGo
            });
        }

        var entries = GetEntries();
        int insertionIndex = entries.Count;
        if (IsMouseOver(Input.mousePosition))
            insertionIndex = GetInsertionIndex(
                Input.mousePosition, entries.Count + addedEntries.Count);

        entries.InsertRange(Mathf.Clamp(insertionIndex, 0, entries.Count), addedEntries);
        SetEntries(entries);
        ClearInsertionPreview(false);
        UpdateLayout();
        return true;
    }

    private GameObject BuildTile(
        string content, bool isBagBall, bool isMonster, bool isMultiBall,
        string ballId, bool isPreview)
    {
        var multiDefinition = isMultiBall
            ? MultiBallMonsterFactory.FindDefinition(content)
            : null;
        var firstMultiComponent = multiDefinition != null &&
            multiDefinition.Components != null && multiDefinition.Components.Count > 0
            ? multiDefinition.Components[0]
            : null;

        string displayContent = firstMultiComponent != null
            ? firstMultiComponent.Content
            : content;

        var tileGo = new GameObject(isPreview ? "RackInsertionPreview" : $"Tile_{content}");
        tileGo.transform.SetParent(_contentRect, false);

        var tileRect = tileGo.AddComponent<RectTransform>();
        tileGo.AddComponent<CanvasRenderer>();
        tileRect.sizeDelta = new Vector2(TileSize, TileSize);
        tileRect.anchorMin = new Vector2(0.5f, 0.5f);
        tileRect.anchorMax = new Vector2(0.5f, 0.5f);
        tileRect.pivot = new Vector2(0.5f, 0.5f);
        tileRect.anchoredPosition = Vector2.zero;

        var img = tileGo.AddComponent<Image>();
        img.preserveAspect = true;

        BallClassification interpretation = GameModeHost.CurrentMode != null
            ? GameModeHost.CurrentMode.InterpretContent(displayContent)
            : BallInterpreter.Interpret(displayContent, null);
        bool isTextBall = interpretation.Category == BallCategory.Text;

        var factory = BallSpriteFactory.Instance;
        if (factory != null)
        {
            BallShape shape = isTextBall ? BallShape.Text : BallShapes.ShapeOf(displayContent);
            BallTypeDefinition monsterDefinition =
                isMonster && !isMultiBall ? factory.FindMonsterDefinition(content) : null;

            if (monsterDefinition != null &&
                monsterDefinition.OverrideDefaults &&
                monsterDefinition.Sprite != null)
            {
                img.sprite = monsterDefinition.Sprite;
            }
            else
            {
                BallTypeDefinition defaultDefinition = factory.FindDefinition(displayContent, shape);
                img.sprite = defaultDefinition != null && defaultDefinition.Sprite != null
                    ? defaultDefinition.Sprite
                    : shape switch
                    {
                        BallShape.DirectionalOperatorTurn      => factory.DirectionalOperatorTurn,
                        BallShape.DirectionalOperatorStraight => factory.DirectionalOperatorStraight,
                        BallShape.Function                     => factory.Function,
                        BallShape.NonDirectionalOperator       => factory.NonDirectionalOperator,
                        BallShape.FunctionalOperator           => factory.FunctionalOperator,
                        BallShape.Text                         => factory.Text,
                        _ => string.IsNullOrEmpty(content) ? factory.Empty : factory.Number
                    };
            }
        }

        img.color = isBagBall
            ? (isMonster
                ? new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 1f)
                : new Color(0x0B / 255f, 0x54 / 255f, 0x72 / 255f, 1f))
            : Color.white;

        var textGo = new GameObject("Text");
        textGo.transform.SetParent(tileGo.transform, false);
        textGo.AddComponent<RectTransform>();
        textGo.AddComponent<CanvasRenderer>();

        var text = textGo.AddComponent<Text>();
        string fullLabel = isMultiBall && multiDefinition != null
            ? multiDefinition.TypeName
            : (isTextBall ? displayContent : BallShapes.DisplayGlyph(displayContent));
        // Match the board's compact label formatting so long numbers do not
        // overflow rack tiles. The underlying tile content remains unchanged.
        text.text = BallLabelFormatter.ToDisplayString(fullLabel);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        int labelLength = text.text != null ? text.text.Length : 0;
        int preferredFontSize = isMultiBall ? 16 :
            labelLength >= 5 ? 18 :
            labelLength == 4 ? 22 :
            labelLength == 3 ? 27 : 40;
        text.fontSize = preferredFontSize;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 10;
        text.resizeTextMaxSize = preferredFontSize;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = (isBagBall && !isMonster) ? Color.white : Color.black;

        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        if (isPreview)
        {
            var group = tileGo.AddComponent<CanvasGroup>();
            group.alpha = PreviewAlpha;
            group.blocksRaycasts = false;
            group.interactable = false;
            img.raycastTarget = false;
            text.raycastTarget = false;
        }
        else
        {
            var trigger = tileGo.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ =>
            {
                var controller = FindFirstObjectByType<GridDragController>();
                if (controller != null)
                {
                    int slot = FindSlotOfTile(tileGo);
                    controller.BeginRackDrag(
                        content, isBagBall, isMonster, isMultiBall,
                        ballId, tileGo, slot);
                }
            });
            trigger.triggers.Add(down);

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                SetHoveredTile(tileGo);
                string hoverContent = isMultiBall && multiDefinition != null
                    ? multiDefinition.TypeName
                    : content;
                BallHoverDisplay.SetHoveredRack(hoverContent, img.sprite, img.color);
            });
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                if (_hoveredTile == tileGo)
                    SetHoveredTile(null);
                BallHoverDisplay.ClearHovered(null);
            });
            trigger.triggers.Add(exit);
        }

        return tileGo;
    }

    private void SetHoveredTile(GameObject tileGo)
    {
        if (_hoveredTile == tileGo) return;
        _hoveredTile = tileGo;
        UpdateLayout();
        if (_hoveredTile != null)
            _hoveredTile.transform.SetAsLastSibling();
    }

    public static bool IsPointerOverRack(Vector2 screenPos)
    {
        var rack = FindFirstObjectByType<TileRackUI>();
        return rack != null && rack.IsMouseOver(screenPos);
    }

    private int FindSlotOfTile(GameObject tileGo)
    {
        for (int i = 0; i < MaxHandSize; i++)
            if (_slots[i] != null && _slots[i].Value.GameObject == tileGo)
                return i;
        return -1;
    }

    public bool IsMouseOver(Vector2 screenPos)
    {
        if (_panelRect == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(_panelRect, screenPos, null);
    }

    private int GetInsertionIndex(Vector2 screenPos, int previewCount)
    {
        if (previewCount <= 1) return 0;

        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _contentRect, screenPos, null, out localPoint);

        float spacing = GetTileSpacing(previewCount);
        float totalWidth = TileSize + (previewCount - 1) * spacing;
        float firstCenter = -totalWidth * 0.5f + TileSize * 0.5f;
        float position = (localPoint.x - firstCenter) / spacing;

        return Mathf.Clamp(Mathf.RoundToInt(position), 0, previewCount - 1);
    }

    private void EnsureInsertionPreview(
        string content, bool isBagBall, bool isMonster, bool isMultiBall)
    {
        bool samePreview =
            _insertionPreview != null &&
            _previewContent == content &&
            _previewIsBagBall == isBagBall &&
            _previewIsMonster == isMonster &&
            _previewIsMultiBall == isMultiBall;

        if (samePreview) return;

        ClearInsertionPreview(false);
        _insertionPreview = BuildTile(
            content, isBagBall, isMonster, isMultiBall, null, isPreview: true);
        _insertionPreview.transform.SetAsLastSibling();

        _previewContent = content;
        _previewIsBagBall = isBagBall;
        _previewIsMonster = isMonster;
        _previewIsMultiBall = isMultiBall;
    }

    private void ApplyInsertionPreview(GameObject draggedTile, int insertionIndex)
    {
        int existingCount = 0;
        for (int i = 0; i < MaxHandSize; i++)
        {
            if (_slots[i] == null) continue;
            if (_slots[i].Value.GameObject == draggedTile) continue;
            existingCount++;
        }

        int previewCount = Mathf.Min(MaxHandSize, existingCount + 1);
        insertionIndex = Mathf.Clamp(insertionIndex, 0, previewCount - 1);
        _previewInsertionIndex = insertionIndex;

        // The hidden source tile is not part of the visible hand layout.
        if (draggedTile != null)
            draggedTile.transform.SetAsLastSibling();

        int visualIndex = 0;
        for (int i = 0; i < MaxHandSize; i++)
        {
            if (_slots[i] == null) continue;

            var entry = _slots[i].Value;
            if (entry.GameObject == draggedTile) continue;

            int slot = visualIndex < insertionIndex
                ? visualIndex
                : visualIndex + 1;

            var rect = entry.GameObject != null
                ? entry.GameObject.GetComponent<RectTransform>()
                : null;
            if (rect != null)
                rect.anchoredPosition = GetSlotPosition(slot, previewCount);

            if (entry.GameObject != null)
                entry.GameObject.transform.SetSiblingIndex(slot);

            visualIndex++;
        }

        if (_insertionPreview != null)
        {
            var previewRect = _insertionPreview.GetComponent<RectTransform>();
            if (previewRect != null)
                previewRect.anchoredPosition =
                    GetSlotPosition(insertionIndex, previewCount);
            _insertionPreview.transform.SetSiblingIndex(insertionIndex);
        }
    }

    private void UpdateRackInsertionPreview(Vector2 screenPos, GameObject draggedTile)
    {
        if (draggedTile == null || !IsMouseOver(screenPos))
        {
            HideInsertionPreview();
            return;
        }

        int originalIndex = FindSlotOfTile(draggedTile);
        if (originalIndex < 0 || _slots[originalIndex] == null)
        {
            HideInsertionPreview();
            return;
        }

        RackEntry entry = _slots[originalIndex].Value;
        int countWithoutDragged = CountEntries() - 1;
        int previewCount = countWithoutDragged + 1;

        EnsureInsertionPreview(
            entry.Content, entry.IsBagBall, entry.IsMonster, entry.IsMultiBall);

        int insertionIndex = GetInsertionIndex(screenPos, previewCount);
        ApplyInsertionPreview(draggedTile, insertionIndex);
    }

    private void UpdateExternalInsertionPreview(
        Vector2 screenPos, string content, bool isBagBall, bool isMonster, bool isMultiBall)
    {
        if (!IsMouseOver(screenPos) || !CanAcceptTile(isBagBall))
        {
            HideInsertionPreview();
            return;
        }

        EnsureInsertionPreview(content, isBagBall, isMonster, isMultiBall);

        int previewCount = CountEntries() + 1;
        int insertionIndex = GetInsertionIndex(screenPos, previewCount);
        ApplyInsertionPreview(null, insertionIndex);
    }

    private void HideInsertionPreview()
    {
        if (_insertionPreview == null && _previewInsertionIndex < 0) return;
        ClearInsertionPreview(false);
        UpdateLayout();
    }

    private void ClearInsertionPreview(bool updateLayout)
    {
        if (_insertionPreview != null)
            Destroy(_insertionPreview);

        _insertionPreview = null;
        _previewInsertionIndex = -1;
        _previewContent = null;
        _previewIsBagBall = false;
        _previewIsMonster = false;
        _previewIsMultiBall = false;

        if (updateLayout)
            UpdateLayout();
    }

    private void Update()
    {
        var controller = GridDragController.InstanceOrNull;
        if (controller == null)
        {
            HideInsertionPreview();
            return;
        }

        if (controller.IsDraggingRack)
        {
            GameObject draggedTile = _dragTileGroup != null
                ? _dragTileGroup.gameObject
                : null;
            UpdateRackInsertionPreview(Input.mousePosition, draggedTile);
            return;
        }

        if (controller.IsDraggingBall &&
            controller.DragBall != null &&
            controller.DragBallNumber != null)
        {
            GridBall draggedBall = controller.DragBall;
            MultiBallMonsterPart multiPart =
                draggedBall.GetComponent<MultiBallMonsterPart>();

            if (multiPart != null)
            {
                bool isBagBall = draggedBall.GetComponent<BagBallMarker>() != null;
                UpdateExternalInsertionPreview(
                    Input.mousePosition, multiPart.MonsterKey,
                    isBagBall, true, true);
            }
            else
            {
                bool isBagBall = draggedBall.GetComponent<BagBallMarker>() != null;
                bool isMonster = draggedBall.GetComponent<MonsterBall>() != null;
                UpdateExternalInsertionPreview(
                    Input.mousePosition,
                    controller.DragBallNumber.GetRawDisplayedKey(),
                    isBagBall, isMonster, false);
            }
            return;
        }

        HideInsertionPreview();
    }

    public void RemoveTileByReference(GameObject tileGo)
    {
        if (tileGo == null) return;

        ClearInsertionPreview(false);

        var entries = GetEntries();
        int index = entries.FindIndex(entry => entry.GameObject == tileGo);
        if (index < 0) return;

        if (_dragTileGroup != null && _dragTileGroup.gameObject == tileGo)
            _dragTileGroup = null;

        entries.RemoveAt(index);
        SetEntries(entries);
        Destroy(tileGo);
        UpdateLayout();
    }

    public void HideTileForDrag(GameObject tileGo, int originalIndex)
    {
        if (tileGo == null) return;

        var group = tileGo.GetComponent<CanvasGroup>();
        if (group == null) group = tileGo.AddComponent<CanvasGroup>();

        group.alpha = 0f;
        group.blocksRaycasts = false;
        _dragTileGroup = group;
    }

    public void ShowTileAfterDrag()
    {
        ClearInsertionPreview(false);

        if (_dragTileGroup != null)
        {
            _dragTileGroup.alpha = 1f;
            _dragTileGroup.blocksRaycasts = true;
        }

        _dragTileGroup = null;
        _hoveredTile = null;
        UpdateLayout();
    }

    public int GetDropIndexAtScreenPos(GameObject tileGo, Vector2 screenPos)
    {
        if (tileGo == null || FindSlotOfTile(tileGo) < 0) return -1;
        // Count includes the dragged tile, matching the preview layout.
        return GetInsertionIndex(screenPos, CountEntries());
    }

    public void DropTileAtScreenPos(GameObject tileGo, int originalIndex, Vector2 screenPos)
    {
        if (tileGo == null) return;
        if (originalIndex < 0 || originalIndex >= MaxHandSize) return;
        if (_slots[originalIndex] == null ||
            _slots[originalIndex].Value.GameObject != tileGo) return;

        var entries = GetEntries();
        int draggedIndex = entries.FindIndex(entry => entry.GameObject == tileGo);
        if (draggedIndex < 0) return;

        RackEntry draggedEntry = entries[draggedIndex];
        entries.RemoveAt(draggedIndex);

        int insertionIndex = GetInsertionIndex(screenPos, entries.Count + 1);
        entries.Insert(Mathf.Clamp(insertionIndex, 0, entries.Count), draggedEntry);

        SetEntries(entries);
        ShowTileAfterDrag();
    }

    public void ClearAllTiles(bool returnBagBallsToBag)
    {
        ClearInsertionPreview(false);

        if (returnBagBallsToBag && BagManager.Instance != null)
        {
            for (int i = 0; i < MaxHandSize; i++)
            {
                if (_slots[i] == null) continue;
                if (!_slots[i].Value.IsBagBall) continue;
                if (string.IsNullOrEmpty(_slots[i].Value.Content)) continue;

                BagManager.Instance.RequestReturnToBag(
                    _slots[i].Value.IsMonster ? BagKind.Monster : BagKind.Regular,
                    _slots[i].Value.Content);
            }
        }

        if (_contentRect != null)
        {
            for (int i = _contentRect.childCount - 1; i >= 0; i--)
            {
                var child = _contentRect.GetChild(i).gameObject;
                if (child != null) Destroy(child);
            }
        }

        for (int i = 0; i < MaxHandSize; i++)
            _slots[i] = null;

        _dragTileGroup = null;
    }

    public bool CanAcceptTile(bool isBagBall)
    {
        if (CountEntries() >= MaxHandSize) return false;
        if (!isBagBall && IsRackRestrictedToBagBalls()) return false;
        return true;
    }

    private static bool IsRackRestrictedToBagBalls()
    {
        var mode = GameModeHost.CurrentMode;
        return mode is PlayMode;
    }

    public IReadOnlyList<RackEntry?> GetAllTiles() => _slots;
}
