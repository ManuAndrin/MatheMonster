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

    [Header("Default sprite orientation")]
    public DirectionalOperator.Facing DirectionalOperatorDefaultDirection =
        DirectionalOperator.Facing.West;
    public DirectionalOperator.Facing FunctionOperatorDefaultDirection =
        DirectionalOperator.Facing.South;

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
        DirectionalOperator.Facing directionalDefaultDirection,
        DirectionalOperator.Facing functionDefaultDirection)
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
