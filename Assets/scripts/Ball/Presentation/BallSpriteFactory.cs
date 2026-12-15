using UnityEngine;
using System.Collections.Generic;

public class BallSpriteFactory : MonoBehaviour
{
    public static BallSpriteFactory Instance { get; private set; }

    [Header("Sprite references")]
    public Sprite Number;
    public Sprite EmptyText;
    public Sprite DirectionalOperator;
    public Sprite Function;
    public Sprite NonDirectionalOperator;
    public Sprite Monster;
    public List<BallTypeDefinition> BallTypes = new List<BallTypeDefinition>();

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
        global::DirectionalOperator.Facing functionDefaultDirection,
        List<BallTypeDefinition> ballTypes = null,
        Sprite monster = null)
    {
        Number = number;
        EmptyText = emptyText;
        DirectionalOperator = directionalOperator;
        Function = function;
        NonDirectionalOperator = nonDirectionalOperator;
        DirectionalOperatorDefaultDirection = directionalDefaultDirection;
        FunctionOperatorDefaultDirection = functionDefaultDirection;
        BallTypes = ballTypes ?? new List<BallTypeDefinition>();
        Monster = monster;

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

    public BallTypeDefinition FindDefinition(string content)
    {
        if (BallTypes == null) return null;
        foreach (var definition in BallTypes)
            if (definition != null && definition.Matches(content))
                return definition;
        return null;
    }

    public BallTypeDefinition FindDefinition(string content, BallShape shape)
    {
        BallTypeDefinition exact = FindDefinition(content);
        if (exact != null) return exact;
        if (BallTypes == null) return null;
        foreach (var definition in BallTypes)
            if (definition != null && definition.MatchByShape && definition.MatchingShape == shape)
                return definition;
        return null;
    }

    public Sprite ResolveSprite(string content, BallShape shape, bool isBlank, bool isMonster)
    {
        if (isMonster && Monster != null) return Monster;
        if (isBlank) return EmptyText;
        BallTypeDefinition definition = FindDefinition(content, shape);
        if (definition != null && definition.Sprite != null) return definition.Sprite;

        switch (shape)
        {
            case BallShape.DirectionalOperatorTurn:
            case BallShape.DirectionalOperatorStraight: return DirectionalOperator;
            case BallShape.Function: return Function;
            case BallShape.NonDirectionalOperator: return NonDirectionalOperator;
            case BallShape.FunctionalOperator:
            case BallShape.Text: return EmptyText;
            default: return isBlank ? EmptyText : Number;
        }
    }

    public global::DirectionalOperator.Facing GetDefaultOrientation(
        string content, global::DirectionalOperator.Facing fallback)
    {
        return GetDefaultOrientation(content, BallShapes.ShapeOf(content), fallback);
    }

    public global::DirectionalOperator.Facing GetDefaultOrientation(
        string content, BallShape shape, global::DirectionalOperator.Facing fallback)
    {
        BallTypeDefinition definition = FindDefinition(content, shape);
        return definition != null ? definition.DefaultOrientation : fallback;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
