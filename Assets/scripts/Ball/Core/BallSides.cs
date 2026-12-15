using UnityEngine;

/// <summary>
/// Centralizes per-shape side profiles and the In/Out/Flat connection rule.
///
/// Replaces DirectionalOperator.AcceptsNeighbor as the connectivity gate.
/// DirectionalOperator keeps FacingDirection / SetFacing and the solver-role
/// Tip/Base semantics; BallSides delegates to it for - / ^ and reuses it
/// for Function facing.
///
/// Side profiles:
///   Number                 In x4
///   Function               In x3, Out x1 (Out = DirectionalOperator.TipDirection)
///   DirectionalOperator    Flat x2, Out x2 (Tip = output, Base = input)
///   NonDirectionalOperator Out x4
///   FunctionalOperator     In x4  (unchanged until redesigned)
/// </summary>
[DisallowMultipleComponent]
public sealed class BallSides : MonoBehaviour
{
    private BallNumber _ball;
    private DirectionalOperator _dop;
    private bool _hasSavedSides;
    private BallSideKind _savedTop, _savedRight, _savedBottom, _savedLeft;

    public void SetSavedSides(BallSideKind top, BallSideKind right, BallSideKind bottom, BallSideKind left)
    {
        _savedTop = top; _savedRight = right; _savedBottom = bottom; _savedLeft = left;
        _hasSavedSides = true;
    }

    private void Awake()
    {
        _ball = GetComponent<BallNumber>();
        _dop  = GetComponent<DirectionalOperator>();
    }

    public static BallSides EnsureOn(BallNumber ball)
    {
        if (ball == null) return null;
        var s = ball.GetComponent<BallSides>();
        if (s == null) s = ball.gameObject.AddComponent<BallSides>();
        return s;
    }

    /// <summary>True for shapes that respond to rotation gestures.</summary>
    public static bool CanRotate(BallNumber ball)
    {
        if (ball == null) return false;
        if (!ball.IsModeContentValid || ball.IsTextBall) return false;
        var shape = BallShapes.ShapeOf(ball.GetMathContent());
        return shape == BallShape.DirectionalOperatorStraight
            || shape == BallShape.DirectionalOperatorTurn
            || shape == BallShape.Function;
    }

    /// <summary>
    /// Side kind presented toward world direction 'delta' (unit axis vector).
    /// </summary>
    public BallSideKind GetSide(Vector2Int delta)
    {
        if (_hasSavedSides)
        {
            if (delta == Vector2Int.up) return _savedTop;
            if (delta == Vector2Int.right) return _savedRight;
            if (delta == Vector2Int.down) return _savedBottom;
            if (delta == Vector2Int.left) return _savedLeft;
        }
        if (_ball == null) _ball = GetComponent<BallNumber>();
        if (_ball != null && (!_ball.IsModeContentValid || _ball.IsTextBall))
            return BallSideKind.Flat;

        string content = _ball != null ? _ball.GetMathContent() : string.Empty;
        BallShape shape = BallShapes.ShapeOf(content);
        var factory = BallSpriteFactory.Instance;
        BallTypeDefinition definition = factory != null ? factory.FindDefinition(_ball, content, shape) : null;
        if (definition != null && definition.UseCustomSides)
        {
            Vector3 local = transform.InverseTransformDirection(new Vector3(delta.x, delta.y, 0f));
            Vector2Int localDirection = new Vector2Int(
                Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.y));
            return definition.GetSide(localDirection);
        }

        BallClassification interpretation = _ball != null
            ? _ball.Interpretation
            : new BallClassification(BallCategory.Unknown, BallSubcategory.None);
        if (interpretation.Category == BallCategory.Text)
            return BallSideKind.Flat;

        if (interpretation.Category == BallCategory.FunctionalBalls &&
            (interpretation.Subcategory == BallSubcategory.InputOutput ||
             interpretation.Subcategory == BallSubcategory.Copy ||
             interpretation.Subcategory == BallSubcategory.Direction ||
             interpretation.Subcategory == BallSubcategory.OtherTriangleFunctions))
            shape = BallShape.DirectionalOperatorStraight;
        else if (interpretation.Category == BallCategory.FunctionalBalls)
            shape = BallShape.FunctionalOperator;

        switch (shape)
        {
            case BallShape.Number:
            case BallShape.FunctionalOperator:
                return BallSideKind.In;

            case BallShape.NonDirectionalOperator:
                return BallSideKind.Out;

            case BallShape.Function:
            {
                if (_dop == null) _dop = GetComponent<DirectionalOperator>();
                Vector2Int outDir = _dop != null ? _dop.TipDirection : new Vector2Int(0, 1);
                return delta == outDir ? BallSideKind.Out : BallSideKind.In;
            }

            case BallShape.DirectionalOperatorStraight:
            case BallShape.DirectionalOperatorTurn:
            {
                if (_dop == null) _dop = GetComponent<DirectionalOperator>();
                if (_dop == null) return BallSideKind.Flat;
                if (delta == _dop.TipDirection || delta == _dop.BaseDirection)
                    return BallSideKind.Out;
                return BallSideKind.Flat;
            }
        }
        return BallSideKind.Flat;
    }
}