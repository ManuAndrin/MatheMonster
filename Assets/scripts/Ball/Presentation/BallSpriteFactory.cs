
using UnityEngine;

public class BallSpriteFactory : MonoBehaviour
{
    public static BallSpriteFactory Instance { get; private set; }

    [Header("Sprite references")]
    public Sprite Number;
    public Sprite Empty;
    public Sprite DirectionalOperatorStraight;
    public Sprite DirectionalOperatorTurn;
    public Sprite Function;
    public Sprite NonDirectionalOperator;
    public Sprite FunctionalOperator;
    public Sprite Text;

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
        Sprite empty,
        Sprite directionalStraight,
        Sprite directionalTurn,
        Sprite function,
        Sprite nonDirectionalOperator,
        Sprite functionalOperator,
        Sprite text)
    {
        Number = number;
        Empty = empty;
        DirectionalOperatorStraight = directionalStraight;
        DirectionalOperatorTurn = directionalTurn;
        Function = function;
        NonDirectionalOperator = nonDirectionalOperator;
        FunctionalOperator = functionalOperator;
        Text = text;

        // Default visual fallbacks.
        if (Empty == null)
            Empty = Number;

        if (DirectionalOperatorTurn == null)
            DirectionalOperatorTurn = DirectionalOperatorStraight;

        if (Function == null)
            Function = Number;

        if (NonDirectionalOperator == null)
            NonDirectionalOperator = Number;

        if (FunctionalOperator == null)
            FunctionalOperator = Number;

        if (Text == null)
            Debug.LogWarning(
                "[BallSpriteFactory] Text sprite is not assigned in GameSceneSetup.");
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
