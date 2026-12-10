using UnityEngine;
using UnityEngine.UI;

public class GhostUIRenderer : MonoBehaviour
{
    public static GhostUIRenderer Instance { get; private set; }

    private Image _image;
    private RectTransform _rect;

    private void Awake()
    {
        Instance = this;

        _rect = GetComponent<RectTransform>();
        if (_rect == null) _rect = gameObject.AddComponent<RectTransform>();
        _rect.sizeDelta = new Vector2(80f, 80f);
        _rect.pivot = new Vector2(0.5f, 0.5f);

        _image = GetComponent<Image>();
        if (_image == null) _image = gameObject.AddComponent<Image>();
        _image.raycastTarget = false;
        _image.enabled = false;

        // The CommonUI prefab is instantiated after mode-specific Canvas UI;
        // keep the ghost as its final child so it renders above the other UI.
        transform.SetAsLastSibling();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Show(Sprite sprite, Color color, Vector2 screenPos)
    {
        if (_image == null) return;
        _image.sprite = sprite;
        _image.color = color;
        _image.enabled = true;
        UpdatePosition(screenPos);
    }

    public void UpdatePosition(Vector2 screenPos)
    {
        if (_rect == null) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _rect.parent as RectTransform, screenPos, null, out Vector2 localPos);
        _rect.anchoredPosition = localPos;
    }

    public void Hide()
    {
        if (_image != null) _image.enabled = false;
    }
}