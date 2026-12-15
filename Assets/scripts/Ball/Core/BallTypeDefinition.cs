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

    public static BallTypeDefinition Builtin(string name, string tokens, Sprite sprite,
        DirectionalOperator.Facing orientation = DirectionalOperator.Facing.North,
        BallShape shape = BallShape.Number)
    {
        return new BallTypeDefinition { TypeName = name, ContentTokens = tokens,
            Sprite = sprite, DefaultOrientation = orientation, UseCustomSides = false,
            MatchByShape = true, MatchingShape = shape };
    }
}
