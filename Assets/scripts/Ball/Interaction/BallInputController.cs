using UnityEngine;

public class BallInputController : MonoBehaviour
{
    private static BallInputController activeEditor;
    private const float EditTimeout = 5f;

    private BallNumber ball;
    private float lastInputTime;
    private int lastInputFrame = -1;

    private BallInputMode editStartMode;
    private string editStartText;
    private int editStartNumber;
    private char editStartVariable;
    private int editStartPower;

    public bool IsEditing { get; private set; }

    private void Awake()
    {
        ball = GetComponent<BallNumber>();
        if (ball == null)
            Debug.LogError("BallInputController requires a BallNumber component.", this);
    }

    private void Update()
    {
        if (PlayModeMultiplayerClient.Instance != null &&
            PlayModeMultiplayerClient.Instance.IsSessionActive)
            return;
        if (MiniBoardWindow.IsCalculatorBlockingBoardInput)
        {
            if (IsEditing) FinishEditing();
            return;
        }
        if (!IsEditing || activeEditor != this || ball == null) return;
        if (lastInputFrame == Time.frameCount) return;

        if (Time.unscaledTime - lastInputTime >= EditTimeout ||
            Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            FinishEditing();
            return;
        }

        if (ball.InputMode == BallInputMode.DisplayKey) ProcessTextInput();
        else ProcessNumberInput();
    }

    private void OnDisable()
    {
        BallHoverDisplay.ClearHovered(ball);
    }

    public void HandleHover()
    {
        if (MiniBoardWindow.IsCalculatorBlockingBoardInput) return;
        if (ball == null) return;
        BallHoverDisplay.SetHovered(ball);
        if (PlayModeMultiplayerClient.Instance != null &&
            PlayModeMultiplayerClient.Instance.IsSessionActive)
            return;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            // Triangles re-enter their "just placed" rotation mode so the
            // tip follows the cursor until it leaves the cell.
            var dop = GetComponent<DirectionalOperator>();
            if (dop != null && dop.IsActive)
            {
                var gb = GetComponent<GridBall>();
                var rot = GetComponent<GridTriangleRotation>();
                if (gb != null && gb.IsPlaced && rot != null)
                {
                    var dc = GridDragController.InstanceOrNull;
                    Camera cam = null;
                    MiniBoardWindow miniW = null;
                    if (dc != null && dc.Boards != null)
                    {
                        foreach (var ctx in dc.Boards)
                        {
                            if (ctx.Board != gb.Board) continue;
                            cam = ctx.Camera;
                            if (ctx.UiRect != null)
                                miniW = ctx.Board.GetComponentInParent<MiniBoardWindow>();
                            break;
                        }
                    }
                    if (cam != null)
                        rot.BeginPending(gb.Board, gb.Cell, cam, miniW);
                }
                if (IsEditing) FinishEditing();
                return;
            }

            ball.ToggleLock();
            if (IsEditing) FinishEditing();
            return;
        }
        if (IsEditing) return;

        if (ball.InputMode == BallInputMode.DisplayKey)
        {
            if (!HasTextInput()) return;
            BeginEditing();
            ProcessTextInput();
            return;
        }

        if (!HasNumberInput(ball.InputMode == BallInputMode.Algebra)) return;
        BeginEditing();
        ProcessNumberInput();
    }

    public void HandleUnhover()
    {
        BallHoverDisplay.ClearHovered(ball);
        if (PlayModeMultiplayerClient.Instance != null &&
            PlayModeMultiplayerClient.Instance.IsSessionActive)
            return;
        if (IsEditing) FinishEditing();
    }

    public void CancelEditing()
    {
        IsEditing = false;
        if (activeEditor == this) activeEditor = null;
    }

    private bool TryReadDigit(out int digit)
    {
        for (int i = 0; i <= 9; i++)
        {
            KeyCode k = (KeyCode)((int)KeyCode.Alpha0 + i);
            KeyCode kp = (KeyCode)((int)KeyCode.Keypad0 + i);
            if (Input.GetKeyDown(k) || Input.GetKeyDown(kp)) { digit = i; return true; }
        }
        digit = 0;
        return false;
    }

    private bool TryReadLetter(out char letter)
    {
        for (int i = 0; i < 26; i++)
        {
            KeyCode k = (KeyCode)((int)KeyCode.A + i);
            if (Input.GetKeyDown(k)) { letter = (char)('a' + i); return true; }
        }
        letter = '\0';
        return false;
    }

    private bool HasNumberInput(bool allowLetters)
    {
        return TryReadDigit(out _) ||
               Input.GetKeyDown(KeyCode.Backspace) ||
               allowLetters && TryReadLetter(out _) ||
               Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus) ||
               Input.GetKeyDown(KeyCode.Equals) ||
               Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus) ||
               Input.GetKeyDown(KeyCode.KeypadMultiply) ||
               Input.GetKeyDown(KeyCode.Alpha8) ||
               Input.GetKeyDown(KeyCode.Slash) || Input.GetKeyDown(KeyCode.KeypadDivide) ||
               allowLetters &&
               (Input.GetKeyDown(KeyCode.At) ||
                Input.GetKeyDown(KeyCode.Alpha2) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)));
    }

    private void ProcessNumberInput()
    {
        if (Input.GetKeyDown(KeyCode.Backspace))
        {
            if (ball.ClearContent()) MarkInputChanged();
            return;
        }

        int number = ball.NumberValue;
        char variable = ball.Variable;
        int power = ball.VariablePower;

        if (ball.InputMode == BallInputMode.Algebra && (Input.GetKeyDown(KeyCode.At) ||
            (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) &&
            Input.GetKeyDown(KeyCode.Alpha2)))
        {
            ball.SetAlgebraContent(number, '\0', 0);
            MarkInputChanged();
            return;
        }

        if (ball.InputMode == BallInputMode.Algebra && TryReadLetter(out char letter))
        {
            if (variable == letter) power++;
            else { variable = letter; power = 1; if (number == 0) number = 1; }
            ball.SetAlgebraContent(number, variable, power);
            MarkInputChanged();
            return;
        }



        if (Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus) ||
            (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) &&
            Input.GetKeyDown(KeyCode.Equals))
        {
            number++;
            if (number == 0) { variable = '\0'; power = 0; }
            ball.SetAlgebraContent(number, variable, power);
            MarkInputChanged();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
        {
            number--;
            if (number == 0) { variable = '\0'; power = 0; }
            ball.SetAlgebraContent(number, variable, power);
            MarkInputChanged();
            return;
        }

        if (Input.GetKeyDown(KeyCode.KeypadMultiply) ||
            (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) &&
            Input.GetKeyDown(KeyCode.Alpha8))
        {
            ball.SetAlgebraContent(number * 2, variable, power);
            MarkInputChanged();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Slash) || Input.GetKeyDown(KeyCode.KeypadDivide))
        {
            ball.SetAlgebraContent(Mathf.FloorToInt(number / 2f), variable, power);
            MarkInputChanged();
            return;
        }

        if (TryReadDigit(out int digit))
        {
            ball.SetAlgebraContent(digit, variable, power);
            MarkInputChanged();
        }
    }

    private bool HasTextInput()
    {
        return !string.IsNullOrEmpty(Input.inputString) ||
               Input.GetKeyDown(KeyCode.Backspace) ||
               Input.GetKeyDown(KeyCode.Space);
    }

    private void ProcessTextInput()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            ball.ResetToEmpty();
            MarkInputChanged();
            return;
        }
        if (ball.ApplyTextInput(Input.inputString, Input.GetKeyDown(KeyCode.Backspace)))
            MarkInputChanged();
    }

    private void BeginEditing()
    {
        if (activeEditor != null && activeEditor != this)
            activeEditor.FinishEditing();

        editStartMode = ball.InputMode;
        editStartText = ball.GetRawDisplayedKey();
        editStartNumber = ball.NumberValue;
        editStartVariable = ball.Variable;
        editStartPower = ball.VariablePower;

        activeEditor = this;
        IsEditing = true;
    }

    private void MarkInputChanged()
    {
        lastInputTime = Time.unscaledTime;
        lastInputFrame = Time.frameCount;
        ball.RefreshDisplay();
    }

    private void FinishEditing()
    {
        IsEditing = false;
        ball.FinishEditing();

        if (activeEditor == this) activeEditor = null;

        // If the ball just became a directional operator, drop into
        // post-drop rotation so the player can pick its facing with the
        // cursor (same as placing a triangle from the rack).
        TryBeginPendingRotationForTriangle();
    }

    private void TryBeginPendingRotationForTriangle()
    {
        var dop = GetComponent<DirectionalOperator>();
        if (dop == null || !dop.IsActive) return;

        var gb = GetComponent<GridBall>();
        if (gb == null || !gb.IsPlaced || gb.Board == null) return;

        var rot = GetComponent<GridTriangleRotation>();
        if (rot == null) return;

        var dc = GridDragController.InstanceOrNull;
        if (dc == null || dc.Boards == null) return;

        Camera cam = null;
        MiniBoardWindow miniW = null;
        foreach (var ctx in dc.Boards)
        {
            if (ctx.Board != gb.Board) continue;
            cam = ctx.Camera;
            if (ctx.UiRect != null)
                miniW = ctx.Board.GetComponentInParent<MiniBoardWindow>();
            break;
        }
        if (cam == null) return;

        // startInsideCell = true: the cursor is already on the ball (that's
        // how the player typed into it), so the tip should follow immediately.
        rot.BeginPending(gb.Board, gb.Cell, cam, miniW, startInsideCell: true);
    }
}