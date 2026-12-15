    using UnityEngine;

    /// <summary>
    /// Directional operator behaviour. Attached to every grid ball. When the
    /// ball's content is -, / or ^, IsActive is true and the sprite is swapped
    /// to a triangle; otherwise IsActive is false and the sprite is a circle.
    ///
    /// On a grid the triangle points N/E/S/W:
    ///   - Its flat side (base) faces the INPUT operand.
    ///   - Its tip faces the OUTPUT operand.
    ///
    /// Sprite is drawn pointing +Y at rotation 0, so:
    ///   North = rotation 0
    ///   East  = rotation -90
    ///   South = rotation 180
    ///   West  = rotation 90
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DirectionalOperator : MonoBehaviour
    {
        public enum Facing { North = 0, East = 1, South = 2, West = 3 }

        private BallNumber _ball;
        private SpriteRenderer _spriteRenderer;
        private BallShape _displayShape = BallShape.Number;

        public bool IsActive { get; private set; }
        public Facing FacingDirection { get; private set; } = Facing.North;

        public Vector2Int TipDirection => FacingToDelta(FacingDirection);
        public Vector2Int BaseDirection => -TipDirection;

        private static Vector2Int FacingToDelta(Facing f)
        {
            switch (f)
            {
                case Facing.North: return new Vector2Int(0, 1);
                case Facing.East:  return new Vector2Int(1, 0);
                case Facing.South: return new Vector2Int(0, -1);
                case Facing.West:  return new Vector2Int(-1, 0);
            }
            return Vector2Int.zero;
        }

        private static float FacingToZRotation(Facing f)
        {
            switch (f)
            {
                case Facing.North: return 0f;
                case Facing.East:  return -90f;
                case Facing.South: return 180f;
                case Facing.West:  return 90f;
            }
            return 0f;
        }

        // ------------------------------------------------------------------
        // Content classification — the single source of truth
        // ------------------------------------------------------------------

        /// <summary>True if 'content' is a bare directional operator token.</summary>
        public static bool IsDirectionalOperatorText(string content)
        {
            string t = (content ?? string.Empty).Trim();
            return t == "-" || t == "/" || t == "^";
        }

        public static bool IsDirectionalOperator(BallNumber b)
            => b != null && IsDirectionalOperatorText(b.GetMathContent());

        // ------------------------------------------------------------------
        // Lifecycle
        // ------------------------------------------------------------------

        private void Awake()
        {
            _ball = GetComponent<BallNumber>();
            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Start()
        {
            if (_ball != null)
                Refresh(_ball.GetMathContent(), _ball.IsTextBall, _ball.IsModeContentValid);
        }

        /// <summary>
        /// Ensures a DirectionalOperator exists on this ball and syncs it with
        /// the current content. Safe to call on every RefreshDisplay.
        /// </summary>
        public static DirectionalOperator EnsureOn(BallNumber ball, string content)
        {
            if (ball == null) return null;

            var dop = ball.GetComponent<DirectionalOperator>();
            if (dop == null)
                dop = ball.gameObject.AddComponent<DirectionalOperator>();

            dop.Refresh(content, ball.IsTextBall, ball.IsModeContentValid);
            return dop;
        }

        // ------------------------------------------------------------------
        // Sync
        // ------------------------------------------------------------------

        /// <summary>
        /// Bring IsActive / sprite / facing in sync with the given content.
        /// Returns true if anything changed.
        /// </summary>
        public bool Refresh(string content, bool isTextBall = false, bool allowBehavior = true)
        {
            if (_spriteRenderer == null)
                _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

            bool shouldBeActive = !isTextBall && allowBehavior && BallShapes.IsDirectionalContent(content);
            bool changed = IsActive != shouldBeActive;
            IsActive = shouldBeActive;

            _displayShape = isTextBall ? BallShape.Text : BallShapes.ShapeOf(content);
            ApplySprite();

            // Non-triangle content must never show a rotation left over from
            // when the ball was previously a triangle.
            if (_ball == null) _ball = GetComponent<BallNumber>();
            if (_ball == null || !BallSides.CanRotate(_ball))
                transform.rotation = Quaternion.identity;
            else
            {
                float z = FacingToZRotation(FacingDirection) - AuthoredOutZRotation(_ball);
                transform.rotation = Quaternion.Euler(0f, 0f, z);
            }

                    if (changed)
        {
            MathEquationBuilder.MarkConnectionsChanged();
        }

        // If this ball just became a directional operator while already placed
        // on a board, kick off cursor-follow rotation so the player can aim it
        // without dragging. Covers typing "-"/"/"/"^" into an existing ball,
        // clearing-then-retyping, and factory spawns (once SpawnBall places
        // before applying content).
        if (changed && IsActive && _ball != null)
        {
            var gb = GetComponent<GridBall>();
            if (gb != null && gb.IsPlaced && gb.Board != null)
            {
                var rot = GetComponent<GridTriangleRotation>();
                if (rot != null)
                {
                    var cam = FindCameraForBoard(gb.Board);
                    if (cam != null)
                    {
                        MiniBoardWindow miniW =
                            gb.Board.GetComponentInParent<MiniBoardWindow>();
                        rot.BeginPending(
                            gb.Board, gb.Cell, cam, miniW,
                            startInsideCell: true);
                    }
                }
            }
        }
        return changed;
    }

        private void ApplySprite()
        {
            if (_spriteRenderer == null) return;

            var factory = BallSpriteFactory.Instance;
            if (factory == null) return;

            // Solver-filled blanks deliberately remain empty in GetMathContent()
            // so their internal identity and solver behaviour do not change.
            // Their displayed result lives in the solver-output storage, though,
            // and the sprite must follow what the player can actually see.
            string content = string.Empty;
            if (_ball != null)
            {
                content = (_ball.IsSolverOutput
                    ? _ball.GetSolverOutputDisplayContent()
                    : _ball.GetMathContent()).Trim();
            }

            bool isBlank = string.IsNullOrEmpty(content);

            // Refresh() normally supplies _displayShape from the ball's real
            // content. For a solver output, classify the displayed result
            // instead, without writing it into the ball's internal content.
            BallShape displayShape = _ball != null && _ball.IsSolverOutput
                ? BallShapes.ShapeOf(content)
                : _displayShape;

            Sprite target = factory.ResolveSprite(content, displayShape, isBlank,
                GetComponent<MonsterBall>() != null);

            // Text balls inherit their visual shape from TextBallPrefab.
            // If no text override was loaded, keep the sprite already assigned
            // to the prefab instead of replacing it with the number sprite.
            if (target == null && (displayShape == BallShape.Text ||
                                   displayShape == BallShape.FunctionalOperator))
                return;

            // Preserve a safe fallback for missing sprite assignments.
            if (target == null)
                target = factory.Number;

            if (target != null && _spriteRenderer.sprite != target)
                _spriteRenderer.sprite = target;

            // Rotate only the artwork, not the whole ball or its label.
            // Directional operators and functions use the gameplay-facing
            // transform above, so their sprite child stays unrotated here.
            BallTypeDefinition definition = factory.FindDefinition(content);
            bool usesGameplayFacing = displayShape == BallShape.DirectionalOperatorStraight
                || displayShape == BallShape.DirectionalOperatorTurn
                || displayShape == BallShape.Function;
            if (definition != null && !usesGameplayFacing)
            {
                float angle = FacingToZRotation(definition.DefaultOrientation);
                _spriteRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            else
            {
                _spriteRenderer.transform.localRotation = Quaternion.identity;
            }
        }



        /// <summary>Set the tip direction. Snaps the sprite rotation to match.</summary>
        public void SetFacing(Facing facing)
{
    // No-op if the facing did not actually change. This is what stops the
    // pending-cursor-follow from spamming flags every frame while the
    // cursor sits in the same quadrant.
    if (FacingDirection == facing) return;

    FacingDirection = facing;

    if (_ball != null && BallSides.CanRotate(_ball))
    {
        float z = FacingToZRotation(facing) - AuthoredOutZRotation(_ball);
        transform.rotation = Quaternion.Euler(0f, 0f, z);
    }

    // Belt and suspenders: still mark dirty in case anything downstream
    // was waiting on the flag.
    MathEquationBuilder.MarkConnectionsChanged();
    if (_ball != null) _ball.BumpChangeVersionForRotation();

    // Hard guarantee: run the solve now so the equation reflects the new
    // facing on the same frame, exactly like a ball move does.
    if (_ball != null)
    {
        var gb = _ball.GetComponent<GridBall>();
        if (gb != null && gb.IsPlaced && gb.Board != null)
            gb.Board.ForceSolve();
    }
}

        public bool AcceptsNeighbor(Vector2Int delta)
            => delta == TipDirection || delta == BaseDirection;

        public bool IsTipSide(Vector2Int delta)  => delta == TipDirection;
        public bool IsBaseSide(Vector2Int delta) => delta == BaseDirection;

        private static Camera FindCameraForBoard(GridBoardManager board)
    {
        var dc = GridDragController.InstanceOrNull;
        if (dc != null && dc.Boards != null)
        {
            foreach (var ctx in dc.Boards)
                if (ctx.Board == board && ctx.Camera != null)
                    return ctx.Camera;
        }
        return Camera.main;
    }

    /// <summary>
    /// The direction the sprite's Out side points when its Transform rotation
    /// is zero. These defaults are configured on GameSceneSetup so a newly
    /// authored/replaced sprite can be aligned without changing gameplay.
    /// </summary>
    private static float AuthoredOutZRotation(BallNumber ball)
    {
        if (ball == null) return 0f;

        var factory = BallSpriteFactory.Instance;
        var shape = BallShapes.ShapeOf(ball.GetMathContent());

        switch (shape)
        {
            case BallShape.DirectionalOperatorStraight:
            case BallShape.DirectionalOperatorTurn:
            {
                var direction = factory != null
                    ? factory.GetDefaultOrientation(ball.GetMathContent(), factory.DirectionalOperatorDefaultDirection)
                    : Facing.West;
                return FacingToZRotation(direction);
            }
            case BallShape.Function:
            {
                var direction = factory != null
                    ? factory.GetDefaultOrientation(ball.GetMathContent(), factory.FunctionOperatorDefaultDirection)
                    : Facing.South;
                return FacingToZRotation(direction);
            }
            default:
                return 0f;
        }
    }
}