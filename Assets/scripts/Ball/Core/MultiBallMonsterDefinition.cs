using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A monster assembled from existing single-ball pieces. Offsets are relative
/// to the structure anchor; each piece keeps its own content and facing.
/// </summary>
[Serializable]
public class MultiBallMonsterDefinition
{
    public string TypeName = "New Multi Ball Monster";
    [Tooltip("Must match the content token used by the monster bag.")]
    public string MonsterKey = "";
    public List<MultiBallComponentDefinition> Components = new List<MultiBallComponentDefinition>();

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(MonsterKey)) return false;
            if (Components == null || Components.Count == 0) return false;
            var occupied = new HashSet<Vector2Int>();
            foreach (var component in Components)
            {
                if (component == null)
                    return false;
                if (!occupied.Add(component.Offset)) return false;
            }
            return true;
        }
    }

    public MultiBallComponentDefinition FindAt(Vector2Int offset)
    {
        if (Components == null) return null;
        return Components.Find(c => c != null && c.Offset == offset);
    }
}

[Serializable]
public class MultiBallComponentDefinition
{
    public string Content = "1";
    public Vector2Int Offset = Vector2Int.zero;
    public DirectionalOperator.Facing Facing = DirectionalOperator.Facing.North;
    public bool HasFacing;
    public Sprite Sprite;
    public bool HasSavedSides;
    public BallSideKind Top;
    public BallSideKind Right;
    public BallSideKind Bottom;
    public BallSideKind Left;
    public float RotationZ;
}
