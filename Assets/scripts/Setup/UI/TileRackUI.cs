using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TileRackUI : MonoBehaviour
{
    public const int MaxHandSize = 18;
    private RectTransform _contentRect;
    private RectTransform _panelRect;
    
    // Fixed 18 slots. Null = empty. This is the single source of truth.
    private RackEntry?[] _slots = new RackEntry?[MaxHandSize];
    private HandManager _handManager;
    private CanvasGroup _dragTileGroup;

    public struct RackEntry
    {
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
        panelRect.anchorMin = new Vector2(0.5f, 0.02f);
        panelRect.anchorMax = new Vector2(0.5f, 0.02f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 0f);
        panelRect.sizeDelta = new Vector2(820f, 200f); 
        _panelRect = panelRect;

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0x18 / 255f, 0x1E / 255f, 0x28 / 255f, 0.95f);
        bg.raycastTarget = false;

        var scrollGo = new GameObject("Scroll");
        scrollGo.transform.SetParent(panelGo.transform, false);
        scrollGo.AddComponent<RectTransform>();
        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        var scrollRectTransform = scrollGo.GetComponent<RectTransform>();
        scrollRectTransform.anchorMin = Vector2.zero;
        scrollRectTransform.anchorMax = Vector2.one;
        scrollRectTransform.offsetMin = new Vector2(10f, 10f);
        scrollRectTransform.offsetMax = new Vector2(-10f, -10f);

        var contentGo = new GameObject("Content");
        contentGo.transform.SetParent(scrollGo.transform, false);
        _contentRect = contentGo.AddComponent<RectTransform>();
        _contentRect.anchorMin = new Vector2(0f, 0f);
        _contentRect.anchorMax = new Vector2(1f, 1f);
        _contentRect.offsetMin = Vector2.zero;
        _contentRect.offsetMax = Vector2.zero;

        scrollRect.content = _contentRect;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
    }

    private Vector2 GetSlotPosition(int slotIndex)
    {
        int col = slotIndex % 9;
        int row = slotIndex / 9;
        float x = col * 90f;
        float y = -row * 90f;
        return new Vector2(x + 45f, y - 45f);
    }

    private void UpdateLayout()
    {
        // Reposition every tile based on its slot in the data array.
        // This is the ONLY place visual positions are set after spawn.
        for (int i = 0; i < MaxHandSize; i++)
        {
            if (_slots[i] == null) continue;
            var entry = _slots[i].Value;
            if (entry.GameObject == null) continue;
            var rt = entry.GameObject.GetComponent<RectTransform>();
            if (rt != null)
                rt.anchoredPosition = GetSlotPosition(i);
        }
    }

    public bool AddTile(string content, bool isBagBall, bool isMonster = false)
    {
        if (!CanAcceptTile(isBagBall)) return false;
        bool isMultiBall = isMonster && MultiBallMonsterFactory.FindDefinition(content) != null;
        
        int emptySlot = -1;
        for (int i = 0; i < MaxHandSize; i++)
        {
            if (_slots[i] == null) { emptySlot = i; break; }
        }
        if (emptySlot == -1) return false;

        var tileGo = BuildTile(content, isBagBall, isMonster, isMultiBall, emptySlot);
        _slots[emptySlot] = new RackEntry { Content = content, IsBagBall = isBagBall, IsMonster = isMonster, IsMultiBall = isMultiBall, GameObject = tileGo };
        return true;
    }

    private GameObject BuildTile(string content, bool isBagBall, bool isMonster, bool isMultiBall, int slotIndex)
    {
        var multiDefinition = isMultiBall ? MultiBallMonsterFactory.FindDefinition(content) : null;
        var firstMultiComponent = multiDefinition != null &&
            multiDefinition.Components != null && multiDefinition.Components.Count > 0
            ? multiDefinition.Components[0] : null;
        string displayContent = firstMultiComponent != null
            ? firstMultiComponent.Content : content;
        var tileGo = new GameObject($"Tile_{content}");
        tileGo.transform.SetParent(_contentRect, false);

        var tileRect = tileGo.AddComponent<RectTransform>();
        tileGo.AddComponent<CanvasRenderer>();
        tileRect.sizeDelta = new Vector2(80f, 80f);
        tileRect.anchorMin = new Vector2(0f, 1f);
        tileRect.anchorMax = new Vector2(0f, 1f);
        tileRect.pivot = new Vector2(0.5f, 0.5f);
        tileRect.anchoredPosition = GetSlotPosition(slotIndex);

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
            BallTypeDefinition monsterDefinition = isMonster && !isMultiBall ? factory.FindMonsterDefinition(content) : null;
            if (monsterDefinition != null && monsterDefinition.OverrideDefaults && monsterDefinition.Sprite != null)
                img.sprite = monsterDefinition.Sprite;
            else
            {
                BallTypeDefinition defaultDefinition = factory.FindDefinition(displayContent, shape);
                img.sprite = defaultDefinition != null && defaultDefinition.Sprite != null
                    ? defaultDefinition.Sprite
                    : shape switch
                    {
                        BallShape.DirectionalOperatorTurn     => factory.DirectionalOperatorTurn,
                        BallShape.DirectionalOperatorStraight => factory.DirectionalOperatorStraight,
                        BallShape.Function                    => factory.Function,
                        BallShape.NonDirectionalOperator      => factory.NonDirectionalOperator,
                        BallShape.FunctionalOperator          => factory.FunctionalOperator,
                        BallShape.Text                        => factory.Text,
                        _                                     => string.IsNullOrEmpty(content) ? factory.Empty : factory.Number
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
        text.text = isMultiBall && multiDefinition != null
            ? multiDefinition.TypeName
            : (isTextBall ? displayContent : BallShapes.DisplayGlyph(displayContent));
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = isMultiBall ? 18 : 40;
        text.alignment = TextAnchor.MiddleCenter;
        
        // Monster identity comes from the source bag, never from the text token.
        text.color = (isBagBall && !isMonster) ? Color.white : Color.black;

        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        var trigger = tileGo.AddComponent<EventTrigger>();
        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(_ =>
        {
            var controller = FindFirstObjectByType<GridDragController>();
            if (controller != null)
            {
                int slot = FindSlotOfTile(tileGo);
                controller.BeginRackDrag(content, isBagBall, isMonster, isMultiBall, tileGo, slot);
            }
        });
        trigger.triggers.Add(down);

        return tileGo;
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

    public void RemoveTileByReference(GameObject tileGo)
    {
        if (tileGo == null) return;
        for (int i = 0; i < MaxHandSize; i++)
        {
            if (_slots[i] != null && _slots[i].Value.GameObject == tileGo)
            {
                _slots[i] = null;
                Destroy(tileGo);
                return;
            }
        }
    }

    public void HideTileForDrag(GameObject tileGo, int originalIndex)
    {
        if (tileGo == null) return;
        var cg = tileGo.GetComponent<CanvasGroup>();
        if (cg == null) cg = tileGo.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        _dragTileGroup = cg;
        // Do NOT touch _slots here. The tile still occupies its slot until
        // it is dropped somewhere else (or removed via RemoveTileByReference).
    }

    public void ShowTileAfterDrag()
    {
        if (_dragTileGroup != null)
        {
            _dragTileGroup.alpha = 1f;
            _dragTileGroup.blocksRaycasts = true;
        }
        _dragTileGroup = null;
    }

    public void DropTileAtScreenPos(GameObject tileGo, int originalIndex, Vector2 screenPos)
    {
        if (tileGo == null) return;
        if (originalIndex < 0 || originalIndex >= MaxHandSize) return;
        if (_slots[originalIndex] == null) return;

        // Convert screen pos to local rack content pos
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _contentRect, screenPos, null, out localPoint);

        float topLeftX = localPoint.x + (_contentRect.rect.width / 2f);
        float topLeftY = -localPoint.y + (_contentRect.rect.height / 2f);
        int col = Mathf.Clamp(Mathf.FloorToInt(topLeftX / 90f), 0, 8);
        int row = Mathf.Clamp(Mathf.FloorToInt(topLeftY / 90f), 0, 1);
        int targetSlot = row * 9 + col;

        if (targetSlot == originalIndex)
        {
            UpdateLayout();
            ShowTileAfterDrag();
            return;
        }

        var dragged = _slots[originalIndex];
        var occupant = _slots[targetSlot];

        // Pure data swap. Everything else is a symptom.
        _slots[targetSlot] = dragged;
        _slots[originalIndex] = occupant;  // null if empty, otherwise the occupant moves to old slot

        // Now reposition ALL tiles based on their new slots.
        UpdateLayout();

        ShowTileAfterDrag();
    }

    public void ClearAllTiles(bool returnBagBallsToBag)
    {
        if (returnBagBallsToBag && BagManager.Instance != null)
        {
            for (int i = 0; i < MaxHandSize; i++)
            {
                if (_slots[i] == null) continue;
                if (!_slots[i].Value.IsBagBall) continue;
                if (string.IsNullOrEmpty(_slots[i].Value.Content)) continue;
                BagManager.Instance.RequestReturnToBag(_slots[i].Value.IsMonster ? BagKind.Monster : BagKind.Regular, _slots[i].Value.Content);
            }
        }

        for (int i = _contentRect.childCount - 1; i >= 0; i--)
        {
            var child = _contentRect.GetChild(i).gameObject;
            if (child != null) Destroy(child);
        }

        for (int i = 0; i < MaxHandSize; i++) _slots[i] = null;
    }

    public bool CanAcceptTile(bool isBagBall)
    {
        int count = 0;
        for (int i = 0; i < MaxHandSize; i++) if (_slots[i] != null) count++;
        if (count >= MaxHandSize) return false;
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