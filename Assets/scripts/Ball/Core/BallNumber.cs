using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public enum BallInputMode
{
    Algebra,
    NumbersOnly,
    DisplayKey
}

public class BallNumber : MonoBehaviour
{
    private BallAppearance appearance;
    private BallInputController inputController;
    private DirectionalOperator directionalOperator;

    private SpriteRenderer _spriteRenderer;
    private int _lastBlankDiagnosticSpriteId = int.MinValue;

    private int ballNumber;
    private char ballVariable;
    private int variablePower;
    

    private string displayedKey = string.Empty;
    private BallInputMode inputMode = BallInputMode.Algebra;
    private bool isSolverOutput;
    private bool _cachedModeContentValidity = true;
    private bool _hasCachedModeContentValidity;
    private BallCategory _cachedInterpretationCategory;
    private BallSubcategory _cachedInterpretationSubcategory;
    private bool _hasCachedInterpretation;
    private bool isLocked;
    private bool _isLockedByPlayer;
    private int  _lockLockerCount;

    public bool IsLockedByLocker =>
    _lockLockerCount > 0 || _lockLockerSources.Count > 0;

    public bool IsLockedByPlayer => _isLockedByPlayer;

    public int NumberValue => ballNumber;
    public char Variable => ballVariable;
    public int VariablePower => variablePower;
    public BallInputMode InputMode => inputMode;
    public bool IsSolverOutput => isSolverOutput;
    public bool IsLocked => isLocked;
    public bool IsBeingEdited => inputController != null && inputController.IsEditing;

    public BallClassification Interpretation
        => GameModeHost.CurrentMode != null
            ? GameModeHost.CurrentMode.InterpretContent(GetContentForAvailability())
            : BallInterpreter.Interpret(GetContentForAvailability(), null);

    public bool IsTextBall => Interpretation.Category == BallCategory.Text;

    public bool IsMathBall
    {
        get
        {
            BallCategory category = Interpretation.Category;
            return category == BallCategory.Unknown ||
                   category == BallCategory.Numbers ||
                   category == BallCategory.MathOperators ||
                   category == BallCategory.MathFunctions ||
                   category == BallCategory.AlgebraicLetters;
        }
    }


    private readonly HashSet<int> _lockLockerSources = new();

    private readonly BallVariableState variableState = new BallVariableState();

    public long ChangeVersion { get; private set; }
    public bool HasResolvedVariable => variableState.HasResolvedVariable;
    public double ResolvedVariableValue => variableState.ResolvedVariableValue;
    public BallAppearance.SolveTint VariableTint => variableState.Tint;
    public MathEquationSolver.SolveClassification VariableClass => variableState.Classification;
    public IReadOnlyList<double> VariableCandidates => variableState.Candidates;
    public bool IsVariableBlocked => variableState.IsBlocked;

    public byte EquationState => appearance != null ? appearance.EquationState : (byte)0;

    // ------------------------------------------------------------------
    // Lifecycle
    // ------------------------------------------------------------------

    private void Awake()
    {
        appearance = GetComponent<BallAppearance>();
        if (appearance == null)
            appearance = gameObject.AddComponent<BallAppearance>();

        inputController = GetComponent<BallInputController>();
        if (inputController == null)
            inputController = gameObject.AddComponent<BallInputController>();

        directionalOperator = GetComponent<DirectionalOperator>();
        if (directionalOperator == null)
            directionalOperator = gameObject.AddComponent<DirectionalOperator>();

        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        RefreshDisplay();
    }

    private void Update()
    {
        RefreshModeValidity();
    }

    private void Start()
    {
        // Second pass once BallSpriteFactory and DirectionalOperator have
        // definitely run their Awake (their order vs ours is unspecified).
        RefreshDisplay();
    }

    // ------------------------------------------------------------------
    // Input mode
    // ------------------------------------------------------------------

    public void SetInputMode(BallInputMode mode)
    {
        inputController.CancelEditing();
        inputMode = mode;
        ResetToEmpty();
    }

    public void ResetToEmpty()
    {
        ClearContent();
        _isLockedByPlayer = false;
        _lockLockerCount = 0;
        isLocked = false;
    }

    public bool ClearContent()
    {
        if (IsEditBlocked()) return false;
        
        bool changed = ballNumber != 0 || ballVariable != '\0' || variablePower != 0 ||
                       displayedKey.Length > 0 || isSolverOutput;
        ballNumber = 0;
        ballVariable = '\0';
        variablePower = 0;
        displayedKey = string.Empty;
        isSolverOutput = false;
        if (changed) { ChangeVersion++; MathEquationBuilder.MarkContentChanged(); }
        RefreshDisplay();
        return changed;
    }

    // ------------------------------------------------------------------
    // Content accessors
    // ------------------------------------------------------------------

    public string GetMathContent()
    {
        return inputMode == BallInputMode.DisplayKey && (!isSolverOutput || isLocked)
            ? displayedKey
            : string.Empty;
    }

    public string GetSolverOutputContent() => isSolverOutput ? displayedKey : string.Empty;
    public string GetSolverOutputDisplayContent() => isSolverOutput ? FormatSolverOutputForDisplay(displayedKey) : string.Empty;

    public void SetEquationState(byte state) => appearance?.SetEquationState(state);
    public void SetAmbiguousOperand(bool isAmbiguous) => appearance?.SetAmbiguousOperand(isAmbiguous);

    public void SetSolveTint(BallAppearance.SolveTint tint) => appearance?.SetSolveTint(tint);

    /// <summary>
    /// Rotation of a directional/function ball alters the operand binding the
    /// solver computes, so it counts as a content-relevant change. Bumps the
    /// version so GridBoardManager's per-frame content-sum check sees it and
    /// cannot early-return past a pending rotation.
    /// </summary>
    public void BumpChangeVersionForRotation()
    {
        ChangeVersion++;
    }

        public void ToggleLock()
    {
        // Player action: flips the PLAYER flag. If a lock operator is
        // currently holding the ball (count > 0), it stays locked.
        _isLockedByPlayer = !_isLockedByPlayer;
        RecomputeLockedFromSources();

        if (isLocked)
            appearance?.SetSolveTint(BallAppearance.SolveTint.None);

        ChangeVersion++;
        MathEquationBuilder.MarkContentChanged();
        RefreshDisplay();
    }

    public void AddLockLocker()
    {
        _lockLockerCount++;
        RecomputeLockedFromSources();
        ChangeVersion++;
        MathEquationBuilder.MarkContentChanged();
        RefreshDisplay();
    }

    public void RemoveLockLocker()
    {
        if (_lockLockerCount > 0) _lockLockerCount--;
        RecomputeLockedFromSources();
        ChangeVersion++;
        MathEquationBuilder.MarkContentChanged();
        RefreshDisplay();
    }

    private void RecomputeLockedFromSources()
{
    isLocked = _isLockedByPlayer ||
               _lockLockerCount > 0 ||
               _lockLockerSources.Count > 0;
}

    public void SetAlgebraContent(int number, char variable, int power)
    {
        
        ballNumber = number;
        ballVariable = variable;
        variablePower = power;
        ChangeVersion++;
        MathEquationBuilder.MarkContentChanged();
        RefreshDisplay();
    }

    public bool ApplyTextInput(string typedText, bool backspaceKeyDown)
    {
        if (IsEditBlocked()) return false;

        if (backspaceKeyDown || typedText.IndexOf('\b') >= 0)
            return ClearContent();

        bool changed = false;
        if (isSolverOutput && !string.IsNullOrEmpty(typedText))
        {
            displayedKey = string.Empty;
            isSolverOutput = false;
            changed = true;
        }

        foreach (char character in typedText)
        {
            if (!char.IsControl(character) && displayedKey.Length < 24)
            {
                displayedKey += char.ToLowerInvariant(character);
                changed = true;
            }
        }

        if (changed)
        {
            ChangeVersion++;
            MathEquationBuilder.MarkContentChanged();
        }
        RefreshDisplay();          // <-- was missing; shape updates after every keystroke
        return changed;
    }



    public void SetSolverOutput(string content)
    {
        inputMode = BallInputMode.DisplayKey;
        displayedKey = content;
        isSolverOutput = true;

        RefreshDisplay();
    }

    public void ClearSolverOutput()
    {
        if (!isSolverOutput) return;
        displayedKey = string.Empty;
        isSolverOutput = false;
        appearance?.SetSolveTint(BallAppearance.SolveTint.None);

        RefreshDisplay();
    }

    // ------------------------------------------------------------------
    // The shape sync — this is what actually fixes the bug
    // ------------------------------------------------------------------

    public void RefreshDisplay()
    {
        if (appearance == null) return;

        if (_spriteRenderer == null)
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        string rawContent = inputMode == BallInputMode.DisplayKey
            ? displayedKey
            : FormatNumber();

        bool logDisplayDiagnostics = GridBallFactory.DiagnosticsEnabled &&
                                     GetComponent<GridBall>() != null;
        if (logDisplayDiagnostics)
            LogDisplayDiagnostic("START", rawContent);

        // Resolve the sprite from the current content every time the display
        // refreshes. This includes empty balls created from the grid and balls
        // whose text has just been cleared.
        if (_spriteRenderer != null && BallSpriteFactory.Instance != null)
        {
            bool isBlank = string.IsNullOrWhiteSpace(rawContent);
            BallShape shape = isBlank ? BallShape.Text : BallShapes.ShapeOf(rawContent);
            Sprite previousSprite = _spriteRenderer.sprite;
            Sprite resolvedSprite = BallSpriteFactory.Instance.ResolveSprite(
                this, rawContent, shape, isBlank);

            if (logDisplayDiagnostics)
                LogDisplayDiagnostic("BEFORE SPRITE ASSIGNMENT", rawContent,
                    "resolved=" + (resolvedSprite != null ? resolvedSprite.name : "NULL"));

            if (resolvedSprite != null)
                _spriteRenderer.sprite = resolvedSprite;

            if (logDisplayDiagnostics)
                LogDisplayDiagnostic("AFTER SPRITE ASSIGNMENT", rawContent,
                    "resolved=" + (resolvedSprite != null ? resolvedSprite.name : "NULL"));

            if (isBlank && GridBallFactory.DiagnosticsEnabled && _spriteRenderer != null)
            {
                int resolvedId = resolvedSprite != null ? resolvedSprite.GetInstanceID() : 0;
                if (_lastBlankDiagnosticSpriteId != resolvedId || previousSprite != resolvedSprite)
                {
                    Debug.Log(
                        "[BlankBallDiagnostics] BallNumber.RefreshDisplay on '" + name +
                        "' id=" + GetInstanceID() +
                        "; previous=" + (previousSprite != null ? previousSprite.name : "NULL") +
                        "; resolved=" + (resolvedSprite != null ? resolvedSprite.name : "NULL") +
                        "; rendererNow=" + (_spriteRenderer.sprite != null ? _spriteRenderer.sprite.name : "NULL") +
                        "; localScale=" + transform.localScale + "; lossyScale=" + transform.lossyScale +
                        "; bounds=" + _spriteRenderer.bounds.size,
                        this);
                    _lastBlankDiagnosticSpriteId = resolvedId;
                }
            }
        }

        // ---- Content string for label ----
        string content = rawContent;

        if (inputMode == BallInputMode.DisplayKey && !isSolverOutput &&
            content.Length > 0 && content[0] == '/')
        {
            string suffix = content.Substring(1).Trim();
            if (suffix.Length > 0)
                content = "1/" + suffix;
        }

        if (isSolverOutput)
            content = FormatSolverOutputForDisplay(content);

        bool modeInvalid = !IsModeContentValid;
        BallClassification interpretation = Interpretation;
        bool isTextBall = interpretation.Category == BallCategory.Text;
        bool isSquareFunctional = !modeInvalid &&
                                  interpretation.Category == BallCategory.FunctionalBalls &&
                                  IsSquareFunctionalSubcategory(interpretation.Subcategory);
        bool isTriangleFunctional = !modeInvalid &&
                                    interpretation.Category == BallCategory.FunctionalBalls &&
                                    IsTriangleFunctionalSubcategory(interpretation.Subcategory);
        bool isCopyFunctional = !modeInvalid &&
                                interpretation.Category == BallCategory.FunctionalBalls &&
                                interpretation.Subcategory == BallSubcategory.Copy;

        // Text interpretation is decided before any functional behaviour is
        // refreshed. In Play, a token such as "push" reaches this branch as
        // text, so no square/pipe/copy registry or behaviour is activated.
        string operatorContent = inputMode == BallInputMode.DisplayKey && !isSolverOutput && !isTextBall
            ? displayedKey
            : string.Empty;

        if (directionalOperator == null)
            directionalOperator = GetComponent<DirectionalOperator>();
        if (directionalOperator == null && !isTextBall &&
            (DirectionalOperator.IsDirectionalOperatorText(operatorContent) ||
             isTriangleFunctional || BallShapes.IsFunctionContent(operatorContent)))
            directionalOperator = gameObject.AddComponent<DirectionalOperator>();

        if (directionalOperator != null)
            directionalOperator.Refresh(operatorContent, isTextBall, !modeInvalid);

        if (!modeInvalid && !isTextBall && directionalOperator != null &&
            BallSides.CanRotate(this) && GetComponent<GridTriangleRotation>() == null)
            gameObject.AddComponent<GridTriangleRotation>();

        var squareOperator = GetComponent<SquareOperator>();
        if (isSquareFunctional)
            squareOperator = SquareOperator.EnsureOn(this, operatorContent);
        else if (squareOperator != null)
        {
            squareOperator.enabled = false;
            Destroy(squareOperator);
        }

        var pipeOperator = GetComponent<DirectionalPipeOperator>();
        if (isTriangleFunctional)
            pipeOperator = DirectionalPipeOperator.EnsureOn(this);
        else if (pipeOperator != null)
        {
            pipeOperator.enabled = false;
            Destroy(pipeOperator);
        }

        var copyOperator = GetComponent<CopyOperator>();
        if (isCopyFunctional)
        {
            copyOperator = CopyOperator.EnsureOn(this);
            if (copyOperator != null) copyOperator.enabled = true;
        }
        else if (copyOperator != null)
        {
            copyOperator.enabled = false;
            Destroy(copyOperator);
        }

        if (content.Trim() == "=") appearance.MarkAsEqualsBall();
        else appearance.ClearEqualsBall();

        appearance.SetContent(
            content,
            inputMode == BallInputMode.DisplayKey,
            isSolverOutput && !isLocked,
            useDisplayGlyph: !modeInvalid && !isTextBall,
            isTextBall: isTextBall);

        // A ball that isn't a solver output shouldn't keep the "solved" tint.
        // This fires when the player types into a blank, backspaces it clear,
        // or otherwise takes ownership of the content.
        // Locked balls also skip this: locking means "this value is fixed",
        // so the ball should show its natural color (yellow for a number),
        // not the solver's green variable tint.
        if (!isSolverOutput && !isLocked)
            appearance.SetSolveTint(VariableTint);

        // NEW: bag / monster tint. Runs last so it wins over every other
        // color path in RefreshDisplay.
        bool isBag = GetComponent<BagBallMarker>() != null;
        bool isMonster = GetComponent<MonsterBall>() != null ||
                         GetComponent<MultiBallMonsterPart>() != null;
        appearance.SetBagBallAppearance(isBag || isMonster, isMonster);

        // Bag, monster, and locked balls must keep their base color
        // regardless of equation state, ambiguity, or solver tint.
        appearance.SetColorLocked(isLocked || isBag || isMonster);
        RefreshModeValidity();

        if (logDisplayDiagnostics)
            LogDisplayDiagnostic("END", rawContent);
    }

    private void LogDisplayDiagnostic(string phase, string rawContent, string extra = "")
    {
        Sprite current = _spriteRenderer != null ? _spriteRenderer.sprite : null;
        string currentSprite = current == null
            ? "NULL"
            : current.name + " rect=" + current.rect.width.ToString("0.#") + "x" +
              current.rect.height.ToString("0.#") + " PPU=" + current.pixelsPerUnit.ToString("0.#");
        Debug.Log(
            "[BallDisplayDiagnostics] phase=" + phase +
            "; ball=" + name + " id=" + GetInstanceID() +
            "; inputMode=" + inputMode +
            "; displayedKey='" + (displayedKey ?? "<NULL>") + "'" +
            "; rawContent='" + (rawContent ?? "<NULL>") + "'" +
            "; contentForAvailability='" + GetContentForAvailability() + "'" +
            "; isSolverOutput=" + isSolverOutput +
            "; sprite=" + currentSprite +
            (string.IsNullOrEmpty(extra) ? "" : "; " + extra),
            this);
    }

    public void FinishEditing()
    {
        if (inputMode == BallInputMode.DisplayKey &&
            MathExpression.TrySimplifyAddition(displayedKey, out string simplified))
        {
            displayedKey = simplified;
        }
        RefreshDisplay();
    }

    // ------------------------------------------------------------------
    // Display formatting
    // ------------------------------------------------------------------

    private static bool IsSquareFunctionalSubcategory(BallSubcategory subcategory)
        => subcategory == BallSubcategory.CreateDelete ||
           subcategory == BallSubcategory.Movement ||
           subcategory == BallSubcategory.StateControl ||
           subcategory == BallSubcategory.OtherSquareFunctions;

    private static bool IsTriangleFunctionalSubcategory(BallSubcategory subcategory)
        => subcategory == BallSubcategory.InputOutput ||
           subcategory == BallSubcategory.Copy ||
           subcategory == BallSubcategory.Direction ||
           subcategory == BallSubcategory.OtherTriangleFunctions;

    private string FormatSolverOutputForDisplay(string content)
    {
        if (!decimal.TryParse(content, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value))
            return content;

        string formatted = value.ToString(CultureInfo.InvariantCulture);
        int decimalPoint = formatted.IndexOf('.');
        if (decimalPoint >= 0 && formatted.Length - decimalPoint > 3)
            return formatted.Substring(0, decimalPoint + 3);
        return formatted;
    }

    private string FormatNumber()
    {
        if (ballNumber == 0) return string.Empty;
        if (ballVariable == '\0') return ballNumber.ToString();
        string coefficient = ballNumber == 1 ? string.Empty
            : ballNumber == -1 ? "-"
            : ballNumber.ToString();
        string power = variablePower > 1 ? "^" + variablePower : string.Empty;
        return coefficient + ballVariable + power;
    }

    


        public bool IsPureVariableBall(out char letter)
    {
        letter = '\0';
        if (inputMode != BallInputMode.DisplayKey) return false;
        if (isSolverOutput) return false;
        string s = displayedKey.Trim();
        if (s.Length != 1) return false;
        if (!MathSyntax.IsVariableLetter(s[0])) return false;
        letter = s[0];
        return true;
    }

    public void AddVariableCandidate(double v)
        => variableState.AddCandidate(v);

    public void ClearVariableCandidates()
        => variableState.ClearCandidates();

    public void SetVariableBlocked(bool blocked) => variableState.SetBlocked(blocked);

    public void NoteVariableClassification(MathEquationSolver.SolveClassification c)
        => variableState.NoteClassification(c);

    public void ClearVariableClassification()
        => variableState.ClearClassification();

    public void SetResolvedVariable(double v, BallAppearance.SolveTint tint)
    {
        if (variableState.SetResolved(v, tint)) ChangeVersion++;
    }

    public void ClearResolvedVariable()
    {
        if (variableState.ClearResolved()) ChangeVersion++;
    }

    // ------------------------------------------------------------------
    // Raw accessors
    // ------------------------------------------------------------------

    public string GetRawDisplayedKey() => displayedKey;

    /// <summary>Returns the complete underlying content, never the shortened ball label.</summary>
    public string GetFullContentForHover() => GetContentForAvailability();

    public string GetContentForAvailability()
        => inputMode == BallInputMode.DisplayKey ? displayedKey : FormatNumber();

    public bool IsModeContentValid
    {
        get
        {
            var mode = GameModeHost.CurrentMode;
            return mode == null || mode.IsContentAllowed(GetContentForAvailability());
        }
    }

    private void RefreshModeValidity()
    {
        bool valid = IsModeContentValid;
        BallClassification interpretation = Interpretation;

        bool validityChanged = !_hasCachedModeContentValidity || valid != _cachedModeContentValidity;
        bool interpretationChanged = !_hasCachedInterpretation ||
            interpretation.Category != _cachedInterpretationCategory ||
            interpretation.Subcategory != _cachedInterpretationSubcategory;
        if (!validityChanged && !interpretationChanged) return;

        bool wasInitialized = _hasCachedModeContentValidity || _hasCachedInterpretation;
        _cachedModeContentValidity = valid;
        _hasCachedModeContentValidity = true;
        _cachedInterpretationCategory = interpretation.Category;
        _cachedInterpretationSubcategory = interpretation.Subcategory;
        _hasCachedInterpretation = true;

        appearance?.SetModeInvalid(!valid);
        MathEquationBuilder.MarkContentChanged();

        // A mode switch can reinterpret a previously functional token as
        // text (or vice versa) without changing whether the content is valid.
        // Refresh the sprite and active behaviour components in either case.
        if (wasInitialized)
            RefreshDisplay();
    }

    public void SetRawDisplayedKey(string key, bool solverOutput)
    {
        string normalizedKey = (key ?? string.Empty).ToLowerInvariant();
        displayedKey = normalizedKey;
        isSolverOutput = solverOutput;
        if (!solverOutput) { ChangeVersion++; MathEquationBuilder.MarkContentChanged(); }
        RefreshDisplay();
    }

    public void SetInputModeRaw(BallInputMode mode) => inputMode = mode;

    public void SetAlgebraContentRaw(int number, char variable, int power)
    {
        ballNumber = number;
        ballVariable = variable;
        variablePower = power;
    }

    public void SetLockedRaw(bool locked)
{
    _isLockedByPlayer = locked;
    _lockLockerCount = 0;
    _lockLockerSources.Clear();
    RecomputeLockedFromSources();
}

    public void SetLockLockerSource(int sourceId, bool shouldLock)
{
    bool changed = shouldLock
        ? _lockLockerSources.Add(sourceId)
        : _lockLockerSources.Remove(sourceId);

    if (!changed) return;

    RecomputeLockedFromSources();
    ChangeVersion++;
    MathEquationBuilder.MarkContentChanged();
    RefreshDisplay();
}

    //Helpers

    private bool IsEditBlocked()
    {
        if (GetComponent<BagBallMarker>() == null) return false;
        return GridDragController.IsBagBallLockedInPlay();
    }
}