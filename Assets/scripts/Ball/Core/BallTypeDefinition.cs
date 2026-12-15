using System;
using UnityEngine;

public enum BallSideKind { Flat, In, Out, DirectionalInput, DirectionalOutput }

[Serializable]
public class BallTypeDefinition
{
    public string TypeName = "New Ball";
    [Tooltip("Comma-separated content tokens identifying this ball type.")]
    public string ContentTokens = "";
    public Sprite Sprite;
    public DirectionalOperator.Facing DefaultOrientation = DirectionalOperator.Facing.North;
    public bool MatchByShape;
    public BallShape MatchingShape = BallShape.Number;

    [Header("Connection sides")]
    public bool UseCustomSides = true;
    public BallSideKind Top = BallSideKind.Flat;
    public BallSideKind Right = BallSideKind.Flat;
    public BallSideKind Bottom = BallSideKind.Flat;
    public BallSideKind Left = BallSideKind.Flat;

    public bool Matches(string content)
    {
        if (string.IsNullOrWhiteSpace(ContentTokens)) return false;
        foreach (string token in ContentTokens.Split(','))
            if (string.Equals(token.Trim(), (content ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public BallSideKind GetSide(Vector2Int direction)
    {
        if (direction == Vector2Int.up) return Top;
        if (direction == Vector2Int.right) return Right;
        if (direction == Vector2Int.down) return Bottom;
        if (direction == Vector2Int.left) return Left;
        return BallSideKind.Flat;
    }

    private static DirectionalOperator.Facing Opposite(DirectionalOperator.Facing facing)\n    {\n        return (DirectionalOperator.Facing)(((int)facing + 2) % 4);\n    }\n\n    private void SetSide(DirectionalOperator.Facing facing, BallSideKind kind)\n    {\n        switch (facing)\n        {\n            case DirectionalOperator.Facing.North: Top = kind; break;\n            case DirectionalOperator.Facing.East: Right = kind; break;\n            case DirectionalOperator.Facing.South: Bottom = kind; break;\n            case DirectionalOperator.Facing.West: Left = kind; break;\n        }\n    }\n\n    public static BallTypeDefinition Builtin(string name, string tokens, Sprite sprite,
        DirectionalOperator.Facing orientation = DirectionalOperator.Facing.North,
        BallShape shape = BallShape.Number)
    {
        var result = new BallTypeDefinition { TypeName = name, ContentTokens = tokens,
            Sprite = sprite, DefaultOrientation = orientation, UseCustomSides = false,
            MatchByShape = true, MatchingShape = shape };

        if (shape == BallShape.Number || shape == BallShape.FunctionalOperator)
            result.Top = result.Right = result.Bottom = result.Left = BallSideKind.In;
        else if (shape == BallShape.NonDirectionalOperator)
            result.Top = result.Right = result.Bottom = result.Left = BallSideKind.Out;
        else if (shape == BallShape.Function)
        {
            result.Top = result.Right = result.Bottom = result.Left = BallSideKind.In;
            result.SetSide(orientation, BallSideKind.Out);
        }
        else if (shape == BallShape.DirectionalOperatorStraight || shape == BallShape.DirectionalOperatorTurn)
        {
            result.SetSide(Opposite(orientation), BallSideKind.DirectionalInput);
            result.SetSide(orientation, BallSideKind.DirectionalOutput);
        }
        return result;
    }
}
