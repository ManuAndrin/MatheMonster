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
    private Image ballImage;
    private TextMeshProUGUI ballLabelText;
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
        instance.RefreshBallImage();
        instance.RefreshBallLabel();
        instance.Show();
    }

    public static void SetHoveredRack(string content, Sprite sprite, Color tint)
    {
        if (instance == null) return;
        instance.hoveredBall = null;
        instance.lastContent = content ?? string.Empty;
        // Keep the full value underneath the preview tile, as before.
        if (instance.contentText != null)
            instance.contentText.text = FormatExactConstantValue(instance.lastContent);
        if (instance.ballImage != null)
        {
            instance.ballImage.sprite = sprite;
            instance.ballImage.color = tint;
            instance.ballImage.enabled = sprite != null;
        }
        if (instance.ballLabelText != null)
        {
            // Only the text inside the preview tile uses the compact board format.
            instance.ballLabelText.text = BallLabelFormatter.ToDisplayString(
                BallShapes.DisplayGlyph(content ?? string.Empty));
            float luminance = tint.r * 0.299f + tint.g * 0.587f + tint.b * 0.114f;
            instance.ballLabelText.color = luminance < 0.55f ? Color.white : new Color(0.05f, 0.05f, 0.05f, 1f);
        }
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
        if (instance.ballImage != null) instance.ballImage.enabled = false;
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

    private static string FormatExactConstantValue(string content)
    {
        string token = BallShapes.Normalize(content);
        return token switch
        {
            "pi" or "π" => "3.141592653589793",
            "e" => "2.718281828459045",
            _ => content ?? string.Empty
        };
    }

    private void RefreshText()
    {
        if (hoveredBall == null || contentText == null)
            return;

        string fullContent = hoveredBall.GetFullContentForHover();
        string displayContent = hoveredBall.GetHoverValueDisplay();
        if (displayContent == lastContent)
            return;

        lastContent = displayContent;
        contentText.text = displayContent == fullContent
            ? FormatExactConstantValue(fullContent)
            : displayContent;
        RefreshBallImage();
        RefreshBallLabel();
    }

    private void RefreshBallImage()
    {
        if (hoveredBall == null || ballImage == null) return;
        var renderer = hoveredBall.GetComponentInChildren<SpriteRenderer>();
        ballImage.sprite = renderer != null ? renderer.sprite : null;
        ballImage.color = renderer != null ? renderer.color : Color.white;
        ballImage.enabled = ballImage.sprite != null;
    }

    private void RefreshBallLabel()
    {
        if (hoveredBall == null || ballLabelText == null) return;
        var sourceLabel = hoveredBall.GetComponentInChildren<TextMeshPro>();
        if (sourceLabel == null)
        {
            ballLabelText.text = BallShapes.DisplayGlyph(hoveredBall.GetFullContentForHover());
            ballLabelText.color = new Color(0.05f, 0.05f, 0.05f, 1f);
            return;
        }
        ballLabelText.text = sourceLabel.text;
        ballLabelText.color = sourceLabel.color;
        if (sourceLabel.font != null) ballLabelText.font = sourceLabel.font;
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
        panelRect.sizeDelta = new Vector2(320f, 300f);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = PanelColor;
        panelImage.raycastTarget = false;

        canvasGroup = panelObject.GetComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        var ballObject = new GameObject("Ball Preview", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        ballObject.transform.SetParent(panelRect, false);
        var ballRect = ballObject.GetComponent<RectTransform>();
        ballRect.anchorMin = new Vector2(0.5f, 1f);
        ballRect.anchorMax = new Vector2(0.5f, 1f);
        ballRect.pivot = new Vector2(0.5f, 1f);
        ballRect.anchoredPosition = new Vector2(0f, -14f);
        ballRect.sizeDelta = new Vector2(156f, 156f);
        ballImage = ballObject.GetComponent<Image>();
        ballImage.preserveAspect = true;
        ballImage.raycastTarget = false;

        var labelObject = new GameObject("Ball Number Label",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(ballRect, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(8f, 8f);
        labelRect.offsetMax = new Vector2(-8f, -8f);
        ballLabelText = labelObject.GetComponent<TextMeshProUGUI>();
        ballLabelText.font = BallFontAssetProvider.Load("Ball Number");
        ballLabelText.fontSize = 62.4f;
        ballLabelText.fontStyle = FontStyles.Normal;
        ballLabelText.alignment = TextAlignmentOptions.Center;
        ballLabelText.verticalAlignment = VerticalAlignmentOptions.Middle;
        ballLabelText.textWrappingMode = TextWrappingModes.NoWrap;
        ballLabelText.overflowMode = TextOverflowModes.Ellipsis;
        ballLabelText.enableAutoSizing = true;
        ballLabelText.fontSizeMin = 26f;
        ballLabelText.fontSizeMax = 62.4f;
        ballLabelText.raycastTarget = false;

        var contentObject = new GameObject("Full Content",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        contentObject.transform.SetParent(panelRect, false);
        RectTransform contentRect = contentObject.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 0f);
        contentRect.anchorMax = new Vector2(1f, 0f);
        contentRect.pivot = new Vector2(0.5f, 0f);
        contentRect.anchoredPosition = new Vector2(0f, 12f);
        contentRect.sizeDelta = new Vector2(-28f, 104f);
        contentText = contentObject.GetComponent<TextMeshProUGUI>();
        contentText.font = BallFontAssetProvider.Load("Formula Content");
        contentText.fontSize = 32.5f;
        contentText.color = TextColor;
        contentText.alignment = TextAlignmentOptions.Center;
        contentText.verticalAlignment = VerticalAlignmentOptions.Middle;
        contentText.textWrappingMode = TextWrappingModes.Normal;
        contentText.overflowMode = TextOverflowModes.Overflow;
        contentText.raycastTarget = false;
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
        text.font = BallFontAssetProvider.Load(value.Length == 0 ? "Formula Content" : "Formula Icon");
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Normal;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
    }
}
