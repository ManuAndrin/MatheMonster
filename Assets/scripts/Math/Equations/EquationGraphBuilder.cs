using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using ClusterProposal = MathEquationBuilder.ClusterProposal;
using EqualsMarker = MathEquationBuilder.EqualsMarker;
using ExprNode = MathEquationBuilder.ExprNode;
using FuncNode = MathEquationBuilder.FuncNode;
using NumberNode = MathEquationBuilder.NumberNode;
using OpNode = MathEquationBuilder.OpNode;
using UnaryNode = MathEquationBuilder.UnaryNode;
using UnknownNode = MathEquationBuilder.UnknownNode;
using VarNode = MathEquationBuilder.VarNode;
using WallMarker = MathEquationBuilder.WallMarker;
using Node = MathEquationBuilder.Node;

internal static class EquationGraphBuilder
{
    internal static List<Node> BuildGraph(
                GridBoard board,
                List<BallNumber> cluster,
                HashSet<BallNumber> removed,
                List<ClusterProposal> bracketChildren)
    {
        var byBall = new Dictionary<BallNumber, Node>();
        var nodes = new List<Node>();
        var ballsInFragments = new HashSet<BallNumber>();

        // Stage F2: pre-emit every sub-group's fragments as Nodes. Each
        // fragment covers a set of balls; every ball in the fragment maps
        // to the same Node in byBall, so the outer edge-wiring loop routes
        // adjacency through the fragment node instead of the raw balls.
        if (bracketChildren != null)
        {
            foreach (var child in bracketChildren)
            {
                if (child.bracketFragments == null) continue;
                foreach (var frag in child.bracketFragments)
                {
                    var node = new Node
                    {
                        expr = frag.expr,
                        position = frag.position,
                    };
                    nodes.Add(node);

                    foreach (var sb in frag.sourceBalls)
                    {
                        if (sb == null) continue;
                        byBall[sb] = node;
                        ballsInFragments.Add(sb);
                    }
                }
            }
        }

        // Emit normal leaves for the cluster's own balls (skipping any
        // ball that belongs to a sub-group's fragment, which was pre-emitted
        // above).
        foreach (var ball in cluster)
        {
            if (ball == null) continue;
            if (ballsInFragments.Contains(ball)) continue;

            Vector2Int? cellN = board.CellOf(ball);
            if (cellN == null)
            {
                var orphanNode = new Node { expr = MakeLeaf(ball) };
                byBall[ball] = orphanNode;
                if (removed == null || !removed.Contains(ball))
                    nodes.Add(orphanNode);
                continue;
            }

            var expr = MakeLeaf(ball);
            var node = new Node { expr = expr, position = ball.transform.position };
            byBall[ball] = node;

            if (removed != null && removed.Contains(ball)) continue;
            nodes.Add(node);
        }

        // Edges via grid adjacency. If two balls map to the same Node
        // (both in the same fragment), no self-loop. If one or both map to
        // fragment nodes, wire the fragment node to the other.
        for (int i = 0; i < cluster.Count; i++)
        {
            if (removed != null && removed.Contains(cluster[i])) continue;

            for (int j = i + 1; j < cluster.Count; j++)
            {
                if (removed != null && removed.Contains(cluster[j])) continue;

                if (!GridConnectionRules.AreConnected(board, cluster[i], cluster[j]))
                    continue;

                if (!byBall.TryGetValue(cluster[i], out var a)) continue;
                if (!byBall.TryGetValue(cluster[j], out var b)) continue;

                if (a == b) continue;

                if (!a.neighbors.Contains(b)) a.neighbors.Add(b);
                if (!b.neighbors.Contains(a)) b.neighbors.Add(a);
            }
        }

        return nodes;
    }
    internal static ExprNode MakeLeaf(BallNumber ball)
    {
        string text = ball.GetMathContent().Trim();

        if (text.Length == 0)
        {
            var u = new UnknownNode();
            u.sourceBalls.Add(ball);
            return u;
        }

        if (text == "=")
        {
            var m = new EqualsMarker();
            m.sourceBalls.Add(ball);
            return m;
        }



        if (DirectionalOperator.IsDirectionalOperatorText(text))
        {
            var op = new OpNode
            {
                op = text[0],
                directionalOperator = ball.GetComponent<DirectionalOperator>(),
            };
            op.sourceBalls.Add(ball);
            return op;
        }

        if (MathSyntax.IsFractionBall(text))
        {
            string suffix = MathSyntax.UnaryPrefixBoundValue(text);

            if (double.TryParse(suffix,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double denom) && denom != 0)
            {
                var n = new NumberNode { value = 1.0 / denom, display = "1/" + suffix };
                n.sourceBalls.Add(ball);
                return n;
            }

            if (suffix.Length == 1 && MathSyntax.IsVariableLetter(suffix[0]))
            {
                var v = new VarNode { name = suffix[0] };
                v.sourceBalls.Add(ball);
                var f = new FuncNode { name = "1/x", arg = v };
                f.sourceBalls.Add(ball);
                return f;
            }

            if (MathSyntax.IsConstantName(suffix))
            {
                double cv = suffix.ToLowerInvariant() == "pi" ? System.Math.PI : System.Math.E;
                var n = new NumberNode { value = 1.0 / cv, display = "1/" + suffix };
                n.sourceBalls.Add(ball);
                return n;
            }

            var bad = new UnknownNode();
            bad.sourceBalls.Add(ball);
            return bad;
        }

        if (MathSyntax.IsPowerBall(text))
        {
            string suffix = MathSyntax.UnaryPrefixBoundValue(text);
            ExprNode exponentExpr;

            if (double.TryParse(suffix, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double exp))
            {
                exponentExpr = new NumberNode { value = exp, display = suffix };
            }
            else if (suffix.Length == 1 && MathSyntax.IsVariableLetter(suffix[0]))
            {
                exponentExpr = new VarNode { name = suffix[0] };
            }
            else
            {
                var bad = new UnknownNode();
                bad.sourceBalls.Add(ball);
                return bad;
            }

            var power = new OpNode
            {
                op = '^',
                fixedExponent = exponentExpr,
                hasFixedExponent = true,
            };
            power.sourceBalls.Add(ball);
            return power;
        }

        if (MathSyntax.IsFractionLiteral(text, out double fracValue))
        {
            var n = new NumberNode { value = fracValue, display = text };
            n.sourceBalls.Add(ball);
            return n;
        }

        if (IsFunctionText(text))
        {
            var f = new FuncNode { name = text.ToLowerInvariant() };
            f.sourceBalls.Add(ball);
            return f;
        }

        if (text == "*" || text == "\u00d7")
        {
            var op = new OpNode { op = '*' };
            op.sourceBalls.Add(ball);
            return op;
        }

        if (text == "+")
        {
            var op = new OpNode { op = '+' };
            op.sourceBalls.Add(ball);
            return op;
        }

        if (double.TryParse(text, NumberStyles.Float,
                CultureInfo.InvariantCulture, out double num))
        {
            var n = new NumberNode { value = num, display = text };
            n.sourceBalls.Add(ball);
            return n;
        }

        string lowerText = text.ToLowerInvariant();
        if (lowerText == "pi" || lowerText == "e")
        {
            double cv = lowerText == "pi" ? System.Math.PI : System.Math.E;
            var c = new NumberNode { value = cv, display = text };
            c.sourceBalls.Add(ball);
            return c;
        }

        if (text.Length == 1 && MathSyntax.IsVariableLetter(text[0]))
        {
            var v = new VarNode { name = text[0] };
            v.sourceBalls.Add(ball);
            return v;
        }

        // Walls (stop/immovable/pause) are barriers, not unknowns.
        // They should never be treated as blanks or merge with anything.
        {
            string norm = BallShapes.Normalize(text);
            if (norm == "stop" || norm == "immovable" || norm == "pause")
            {
                var w = new WallMarker();
                w.sourceBalls.Add(ball);
                return w;
            }
        }

        var unknown = new UnknownNode();
        unknown.sourceBalls.Add(ball);
        return unknown;
    }

    private static bool IsFunctionText(string text)
        => MathSyntax.IsUnaryFunctionName(text) ||
        text == "%" || text == "!" || text == "1/x";

    // ============================================================
    // Helpers
    // ============================================================
}
