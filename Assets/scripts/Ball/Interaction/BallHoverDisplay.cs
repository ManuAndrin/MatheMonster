using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the complete underlying content of the ball currently under the
/// pointer. The display is shared by main- and mini-board hover handling.
/// </summary>
public sealed class BallHoverDisplay : MonoBehaviour
{
    private static BallHoverDisplay instance;

    private CanvasGroup canvasGroup;
    private TextMeshProUGUI contentText;
    private BallNumber hoveredBall;
    private string lastContent;

    private static readonly Color PanelColor = new Color(0.08f, 0.12f, 0.18f, 0.96f);
    private static readonly Color TextColor = new Color(0.93f, 0.95f, 0.97f, 1f);
    private static readonly Color AccentColor = new Color(0.35f, 0.78f, 0.75f, 1f);

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        CreateDisplay();
        Hide();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public static void SetHovered(BallNumber ball)
    {
        if (instance == null || ball == null)
            return;

        instance.hoveredBall = ball;
        instance.RefreshText();
        instance.Show();
    }

    public static void ClearHovered(BallNumber ball)
    {
        if (instance == null)
            return;

        // A late exit from the previous ball must not hide a newer hover.
        if (ball != null && instance.hoveredBall != ball)
            return;

        instance.hoveredBall = null;
        instance.lastContent = null;
        instance.Hide();
    }

    private void Update()
    {
        if (hoveredBall == null)
            return;

        if (!hoveredBall.isActiveAndEnabled)
        {
            hoveredBall = null;
            Hide();
            return;
        }

        // Content can change while the pointer remains over the ball.
        RefreshText();
    }

    private void RefreshText()
    {
        if (hoveredBall == null || contentText == null)
            return;

        string fullContent = hoveredBall.GetFullContentForHover();
        if (fullContent == lastContent)
            return;

        lastContent = fullContent;
        contentText.text = fullContent;
    }

    private void Show()
    {
        if (canvasGroup != null)
            canvasGroup.alpha = 1f;
    }

    private void Hide()
    {
        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    private void CreateDisplay()
    {
        var canvasObject = new GameObject("Ball Hover Formula Bar",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panelObject = new GameObject("Panel",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        panelObject.transform.SetParent(canvasObject.transform, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(1f, 1f);
        panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-24f, -24f);
        panelRect.sizeDelta = new Vector2(500f, 68f);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = PanelColor;
        panelImage.raycastTarget = false;

        canvasGroup = panelObject.GetComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        CreateText(panelRect, "fx", new Vector2(16f, 0f), new Vector2(-458f, 0f),
            25f, AccentColor, TextAlignmentOptions.Center, out _);

        CreateText(panelRect, string.Empty, new Vector2(62f, 0f), new Vector2(-18f, 0f),
            28f, TextColor, TextAlignmentOptions.Left, out contentText);
        contentText.enableWordWrapping = false;
        contentText.overflowMode = TextOverflowModes.Overflow;
    }

    private static void CreateText(RectTransform parent, string value,
        Vector2 leftOffset, Vector2 rightOffset, float fontSize, Color color,
        TextAlignmentOptions alignment, out TextMeshProUGUI text)
    {
        var textObject = new GameObject(value.Length == 0 ? "Content" : "Formula Icon",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(leftOffset.x, 0f);
        rect.offsetMax = new Vector2(rightOffset.x, 0f);

        text = textObject.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset gabarito = Resources.Load<TMP_FontAsset>("Fonts/Gabarito-Medium SDF");
        if (gabarito != null) text.font = gabarito;
        else if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Normal;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
    }
}
