using UnityEngine;

public class BallAppearance : MonoBehaviour
{
    public enum SolveTint { None, BrightGreen, LightGreen, DarkGreen }

// Neutral label
private static readonly Color DefaultLabelColor =
    new Color(0xDE / 255f, 0xD4 / 255f, 0xC8 / 255f); // #DED4C8

// Equation idle
private static readonly Color EquationIdleColor =
    new Color(0x0B / 255f, 0x54 / 255f, 0x72 / 255f); // #0B5472

// Correct equation
private static readonly Color CorrectEquationBallColor =
    new Color(0x78 / 255f, 0x99 / 255f, 0x49 / 255f); // #789949

// Ambiguous operand
private static readonly Color AmbiguousOperandColor =
    new Color(0xE2 / 255f, 0x65 / 255f, 0x60 / 255f); // #E26560

// Numbers
private static readonly Color NumberColor =
    new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f); // #E5BE3E

// Variables
private static readonly Color VariableColor =
    new Color(0xF1 / 255f, 0x8B / 255f, 0x49 / 255f); // #F18B49

// Invalid math
private static readonly Color InvalidMathColor =
    new Color(0xE2 / 255f, 0x65 / 255f, 0x60 / 255f); // #E26560

// Solver output
private static readonly Color SolverOutputColor =
    new Color(0x78 / 255f, 0x99 / 255f, 0x49 / 255f); // #789949

// Solve tints
private static readonly Color BrightGreenColor =
    new Color(0x78 / 255f, 0x99 / 255f, 0x49 / 255f); // #789949

private static readonly Color LightGreenColor =
    new Color(0x30 / 255f, 0xBA / 255f, 0xB3 / 255f); // #30BAB3

private static readonly Color DarkGreenColor =
    new Color(0x08 / 255f, 0x47 / 255f, 0x39); // #084739


    private TextMesh label;
    private MeshRenderer labelRenderer;
    private SpriteRenderer ballRenderer;
    private Color defaultBallColor;
    private Color baseBallColor;
    private Color baseLabelColor = DefaultLabelColor;
    private int currentColorKind = -1;
    private bool currentIsSolverOutput;
    private byte equationState;
    private bool isAmbiguousOperand;
    private bool _isEqualsBall;
    private SolveTint _solveTint = SolveTint.None;
    private float _ghostAlpha = 1f;

        private bool _isBagBall;
    private bool _isMonsterBall;
    private bool _isColorLocked;
    private bool _isModeInvalid;

        public byte EquationState => equationState;

    // Palette colors
private static readonly Color BagBlueColor = new Color(0x0B / 255f, 0x54 / 255f, 0x72 / 255f, 1f); // #0B5472
private static readonly Color MonsterYellowColor = new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 1f); // #E5BE3E

    public void SetEquationState(byte state)
    {
        if (equationState == state) return;
        equationState = state;
        ApplyBallColor();
    }

    private void Awake()
    {
        ballRenderer = GetComponent<SpriteRenderer>();
        if (ballRenderer != null)
        {
            Color c = ballRenderer.color;
            if (c.a < 0.01f) c = Color.white;
            ballRenderer.color = c;
            defaultBallColor = c;
            baseBallColor = c;
        }
        CreateLabel();
    }

    private void LateUpdate()
    {
        if (labelRenderer != null && labelRenderer.enabled) FitLabel();
    }

        public void SetContent(string content, bool colorFromContents, bool isSolverOutput,
            bool useDisplayGlyph = true, bool isTextBall = false)
    {
        if (label == null) return;

        // `content` here is the RAW word. The label shows the glyph
        // equivalent; classification (color, functional-shape, control)
        // uses the raw word.
        label.text = !isTextBall && useDisplayGlyph ? BallShapes.DisplayGlyph(content) : content;
        labelRenderer.enabled = !string.IsNullOrEmpty(content);


        if (!colorFromContents)
        {
            currentColorKind = -1;
            currentIsSolverOutput = false;
        
            baseLabelColor = DefaultLabelColor;
            ApplyLabelColor();
            if (ballRenderer != null)
            {
                baseBallColor = string.IsNullOrEmpty(content) ? DefaultLabelColor : defaultBallColor;
                ApplyBallColor();
            }
            return;
        }

        // Enabled functional shapes are not math. Text interpretation bypasses
        // this lookup entirely, so disabled functional tokens stay ordinary text.
        bool isFunctionalShape = !isTextBall &&
            (BallShapes.IsTriangleContent(content) || BallShapes.IsSquareContent(content));


        MathContentKind kind = isFunctionalShape
            ? MathContentKind.Operator
            : (MathExpression.IsMathematicalSyntaxContent(content) &&
               !MathExpression.HasValidSyntax(content)
                ? MathContentKind.InvalidMath
                : MathExpression.Classify(content));

        // Math, text, and square-functional balls all use a dark label.
        // The square family now shares the neutral #DED4C8 fill.
        baseLabelColor = new Color(0.05f, 0.05f, 0.05f); // near-black
        ApplyLabelColor();

        int colorKind = (int)kind;
        if (colorKind == currentColorKind && isSolverOutput == currentIsSolverOutput)
        {
            ApplyBallColor();
            return;
        }
        currentColorKind = colorKind;
        currentIsSolverOutput = isSolverOutput;
        if (ballRenderer == null) return;

        if (isSolverOutput)
{
    baseBallColor = SolverOutputColor;
    ApplyBallColor();
    return;
}

if (kind == MathContentKind.Empty)
{
    baseBallColor = DefaultLabelColor;
    ApplyBallColor();
    return;
}

// All math, text, and functional square shapes use the neutral fill.
// Functional behaviour is conveyed by shape and behaviour, not a blue tint.
baseBallColor = DefaultLabelColor;

ApplyBallColor();
    }

        public void SetBagBallAppearance(bool isBagBall, bool isMonster = false)
    {
        _isBagBall = isBagBall;
        _isMonsterBall = isMonster;

        if (isBagBall)
        {
            baseBallColor = isMonster ? MonsterYellowColor : BagBlueColor;
            ApplyBallColor();
        }
        
        // Always refresh the label color, since bag/monster status changes it
        ApplyLabelColor();
    }

    
    public void SetModeInvalid(bool invalid)
    {
        if (_isModeInvalid == invalid) return;
        _isModeInvalid = invalid;
        ApplyBallColor();
    }

    public void SetColorLocked(bool locked)
    {
        if (_isColorLocked == locked) return;
        _isColorLocked = locked;
        ApplyBallColor();
    }

    public void SetAmbiguousOperand(bool isAmbiguous)
    {
        if (isAmbiguousOperand == isAmbiguous) return;
        isAmbiguousOperand = isAmbiguous;
        ApplyBallColor();
    }

    public void MarkAsEqualsBall() => _isEqualsBall = true;
    public void ClearEqualsBall() => _isEqualsBall = false;

    public void SetSolvedGreen(bool green)
    {
        SetSolveTint(green ? SolveTint.BrightGreen : SolveTint.None);
    }

    public void SetSolveTint(SolveTint tint)
    {
        if (_solveTint == tint) return;
        _solveTint = tint;
        ApplyBallColor();
    }

        public void SetGhostAlpha(float alpha)
    {
        _ghostAlpha = Mathf.Clamp01(alpha);
        ApplyBallColor();
        ApplyLabelColor();
    }

    private bool IsEqualsBall() => _isEqualsBall;

    private void ApplyLabelColor()
    {
        if (label == null) return;

        Color c;

        if (_isBagBall && !_isMonsterBall)
        {
            // Regular bag balls are dark blue, so the text needs to be white.
            c = Color.white;
        }
        else
        {
            // Monster balls, created balls, and everything else use the
            // black/near-black base color set by SetContent.
            c = baseLabelColor;
        }

        c.a *= _ghostAlpha;
        label.color = c;
    }

    private void ApplyBallColor()
    {
        if (ballRenderer == null) return;

        // Mode-invalid balls keep their normal shape and label, but their fill
        // is always red. This state intentionally overrides bag/lock/equation tints.
        if (_isModeInvalid)
        {
            SetBallColor(InvalidMathColor);
            return;
        }

        // Bag, monster, and locked balls keep their base color
        // unconditionally. Equation state, ambiguity, and solver tint are
        // all ignored.
        if (_isColorLocked)
        {
            SetBallColor(baseBallColor);
            return;
        }

        switch (_solveTint)
        {
            case SolveTint.DarkGreen:   SetBallColor(DarkGreenColor);   return;
            case SolveTint.LightGreen:  SetBallColor(LightGreenColor);  return;
            case SolveTint.BrightGreen: SetBallColor(BrightGreenColor); return;
        }

        if (equationState == 2) { SetBallColor(AmbiguousOperandColor); return; }
        if (equationState == 1) { SetBallColor(CorrectEquationBallColor); return; }
        if (equationState == 0 && IsEqualsBall()) { SetBallColor(DefaultLabelColor); return; }
        if (isAmbiguousOperand) { SetBallColor(AmbiguousOperandColor); return; }
        SetBallColor(baseBallColor);
    }

    private void SetBallColor(Color c)
    {
        c.a *= _ghostAlpha;
        ballRenderer.color = c;
    }

    private void CreateLabel()
    {
        GameObject labelObject = new GameObject("Ball Number");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 0f, 0.02f);

        label = labelObject.AddComponent<TextMesh>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.characterSize = 0.2f;
        label.fontSize = 64;
        label.fontStyle = FontStyle.Bold;
        label.color = DefaultLabelColor;
        labelRenderer = labelObject.GetComponent<MeshRenderer>();
        labelRenderer.sortingOrder = ballRenderer != null ? ballRenderer.sortingOrder + 1 : 1;
        labelRenderer.enabled = false;
    }

    private void FitLabel()
    {
        if (ballRenderer == null || labelRenderer == null) return;

        Transform labelTransform = label.transform;
        labelTransform.localScale = Vector3.one;

        Vector3 labelSize = labelRenderer.bounds.size;
        Vector3 ballSize = ballRenderer.bounds.size;
        if (labelSize.x <= Mathf.Epsilon || labelSize.y <= Mathf.Epsilon) return;

        float widthScale = ballSize.x * 0.62f / labelSize.x;
        float heightScale = ballSize.y * 0.62f / labelSize.y;
        float fitScale = Mathf.Min(1f, widthScale, heightScale);
        labelTransform.localScale = Vector3.one * fitScale;
        labelTransform.localRotation = Quaternion.identity;
    }
}