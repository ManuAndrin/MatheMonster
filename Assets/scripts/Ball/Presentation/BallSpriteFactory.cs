using UnityEngine;

public class BallSpriteFactory : MonoBehaviour
{
    public static BallSpriteFactory Instance { get; private set; }

    [Header("Sprite references")]
    public Sprite Number;
    public Sprite EmptyText;
    public Sprite DirectionalOperator;
    public Sprite Function;
    public Sprite NonDirectionalOperator;

    // Backwards-compatible aliases used by TileRackUI and other existing callers.
    public Sprite Empty => EmptyText;
    public Sprite Text => EmptyText;
    public Sprite FunctionalOperator => EmptyText;
    public Sprite DirectionalOperatorStraight => DirectionalOperator;
    public Sprite DirectionalOperatorTurn => DirectionalOperator;

    [Header("Default sprite orientation")]
    public global::DirectionalOperator.Facing DirectionalOperatorDefaultDirection =
        global::DirectionalOperator.Facing.West;
    public global::DirectionalOperator.Facing FunctionOperatorDefaultDirection =
        global::DirectionalOperator.Facing.South;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    public void Configure(
        Sprite number,
        Sprite emptyText,
        Sprite directionalOperator,
        Sprite function,
        Sprite nonDirectionalOperator,
        global::DirectionalOperator.Facing directionalDefaultDirection,
        global::DirectionalOperator.Facing functionDefaultDirection)
    {
        Number = number;
        EmptyText = emptyText;
        DirectionalOperator = directionalOperator;
        Function = function;
        NonDirectionalOperator = nonDirectionalOperator;
        DirectionalOperatorDefaultDirection = directionalDefaultDirection;
        FunctionOperatorDefaultDirection = functionDefaultDirection;

        // Default visual fallbacks.
        if (EmptyText == null)
            EmptyText = Number;

        if (DirectionalOperator == null)
            DirectionalOperator = Number;

        if (Function == null)
            Function = Number;

        if (NonDirectionalOperator == null)
            NonDirectionalOperator = Number;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
