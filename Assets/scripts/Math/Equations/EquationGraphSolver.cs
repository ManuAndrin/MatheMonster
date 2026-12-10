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

internal static class EquationGraphSolver
{
    /// <summary>
    /// Runs the rewrite rules on `nodes` and returns the list of surviving
    /// (alive) Nodes, with their positions and sourceBalls intact.
    ///
    /// `preserveDangling` controls what happens to operators that don't
    /// have enough live operands:
    ///   - false (normal parent-cluster pass): the operator is killed and
    ///     its source balls are added to `ambiguous` (red).
    ///   - true (bracket-group pass): the operator stays alive as a pending
    ///     OpNode, so the parent can supply operands later.
    /// </summary>
    internal static List<Node> SolveRegionFragments(
                List<Node> nodes,
                HashSet<BallNumber> ambiguous,
                bool preserveDangling)
    {
        if (nodes == null || nodes.Count == 0) return new List<Node>();

        MergeAdjacent(nodes);
        ApplyFunctions(nodes, ambiguous);
        ApplyPowers(nodes, ambiguous, preserveDangling);
        ApplyProducts(nodes, ambiguous, preserveDangling);
        ApplySums(nodes, ambiguous, preserveDangling);

        var result = new List<Node>();
        foreach (var n in nodes)
        {
            if (!n.alive) continue;
            result.Add(n);
        }
        return result;
    }

    /// <summary>
    /// Wraps SolveRegionFragments for the normal (parent) pass: returns a
    /// single ExprNode if the region folds to one value, or an UnknownNode
    /// fallback otherwise.
    /// </summary>
    internal static ExprNode SolveRegion(List<Node> nodes, HashSet<BallNumber> ambiguous)
    {
        if (nodes == null || nodes.Count == 0) return null;

        var alive = SolveRegionFragments(nodes, ambiguous, preserveDangling: false);

        int liveCount = 0;
        Node only = null;
        foreach (var n in alive)
        {
            if (n.expr is UnknownNode) continue;
            liveCount++;
            only = n;
        }

        if (liveCount == 1 && only != null) return only.expr;

        // ── FIX 2a — liveCount == 0 branch ──────────────────────────────
        if (liveCount == 0)
        {
            // All alive nodes are UnknownNodes. DO NOT collapse them into a
            // single α (that mis-solves αⁿ = k as α = k). Fold them into an
            // implicit product so the rendered equation is α^n = k.
            ExprNode combinedBlanks = null;
            foreach (var n in alive)
            {
                if (!(n.expr is UnknownNode)) continue;
                if (combinedBlanks == null)
                {
                    combinedBlanks = n.expr;
                }
                else
                {
                    var product = new OpNode
                    {
                        op = '*',
                        left = combinedBlanks,
                        right = n.expr,
                        implicitMultiplication = true,
                    };
                    product.sourceBalls.AddRange(combinedBlanks.sourceBalls);
                    product.sourceBalls.AddRange(n.expr.sourceBalls);
                    combinedBlanks = product;
                }
            }
            return combinedBlanks ?? new UnknownNode();
        }

        // ── FIX 2b — liveCount > 1 branch ───────────────────────────────
        // Some folded nodes plus possibly some UnknownNodes survived. Fold
        // everything into a product tree; mark the non-Unknown operands as
        // ambiguous (same as the old code did).
        ExprNode combined = null;
        foreach (var n in alive)
        {
            if (!(n.expr is UnknownNode))
            {
                foreach (var b in n.expr.sourceBalls) ambiguous.Add(b);
            }

            if (combined == null)
            {
                combined = n.expr;
            }
            else
            {
                var product = new OpNode
                {
                    op = '*',
                    left = combined,
                    right = n.expr,
                    implicitMultiplication = true,
                };
                product.sourceBalls.AddRange(combined.sourceBalls);
                product.sourceBalls.AddRange(n.expr.sourceBalls);
                combined = product;
            }
        }
        return combined ?? new UnknownNode();
    }

    // ============================================================
    // Adjacency merge
    // ============================================================

    private static void MergeAdjacent(List<Node> nodes)
    {
        // Repeatedly merge any two live leaves (or already-folded implicit
        // products) that are neighbors. A do-while guarantees we keep folding
        // chains of arbitrary length, not just pairwise. Fresh neighbor
        // collection each pass prevents stale references from blocking the
        // merge at depth 3+.
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int i = 0; i < nodes.Count && !merged; i++)
            {
                var a = nodes[i];
                if (!a.alive) continue;
                if (!IsAdjacencyLeaf(a.expr) && !IsImplicitProduct(a.expr)) continue;

                for (int j = 0; j < a.neighbors.Count; j++)
                {
                    var b = a.neighbors[j];
                    if (b == null || !b.alive) continue;
                    if (!IsAdjacencyLeaf(b.expr) && !IsImplicitProduct(b.expr)) continue;

                    var product = MakeProduct(a.expr, b.expr, implicitMultiplication: true);
                    MergeInto(nodes, new List<Node> { a, b }, product);
                    merged = true;
                    break;
                }
            }
        }
    }

    private static bool IsAdjacencyLeaf(ExprNode expr)
        => expr is NumberNode || expr is VarNode || expr is UnknownNode;

    // ============================================================
    // Functions
    // ============================================================

    private static void ApplyFunctions(List<Node> nodes, HashSet<BallNumber> ambiguous)
    {
        while (true)
        {
            Node fn = null;
            foreach (var n in nodes)
            {
                if (!n.alive || !(n.expr is FuncNode f)) continue;
                if (f.name == "1/x" && f.arg != null) continue;
                if (f.arg != null) continue;
                fn = n; break;
            }
            if (fn == null) return;

            var func = (FuncNode)fn.expr;
            var neighbors = LiveNeighbors(fn);

            var operands = new List<Node>();
            foreach (var nb in neighbors)
            {

                if (nb.expr is OpNode) continue;
                if (nb.expr is EqualsMarker) continue;
                operands.Add(nb);
            }

            if (operands.Count != 1)
            {
                foreach (var b in func.sourceBalls) ambiguous.Add(b);
                fn.alive = false;
                continue;
            }

            var arg = operands[0];

            var collapsed = TryCollapseFunction(func, arg.expr);
            if (collapsed != null)
            {
                collapsed.sourceBalls.AddRange(func.sourceBalls);
                collapsed.sourceBalls.AddRange(arg.expr.sourceBalls);
                AbsorbInto(nodes, fn, new List<Node> { arg });
                fn.expr = collapsed;
            }
            else
            {
                func.arg = arg.expr;
                AbsorbInto(nodes, fn, new List<Node> { arg });
            }
        }
    }

    private static ExprNode TryCollapseFunction(FuncNode func, ExprNode arg)
    {
        if (func.name == "1/x" && func.arg != null)
        {
            if (arg is NumberNode an && an.value != 0)
            {
                return new NumberNode { value = 1.0 / an.value, display = "(1/" + an.display + ")" };
            }
            return null;
        }

        if (arg is NumberNode num &&
            MathExpressionTree.TryEvaluateFunction(func.name, num.value, out double result))
        {
            return new NumberNode
            {
                value = result,
                display = MathExpressionTree.FormatFunctionDisplay(func.name, num.display, result),
            };
        }
        return null;
    }

    // ============================================================
    // Powers
    // ============================================================

    private static void ApplyPowers(List<Node> nodes, HashSet<BallNumber> ambiguous, bool preserveDangling = false)
    {
        ApplyExplicitPowers(nodes, ambiguous, preserveDangling);
        ApplyDirectionalOperators(nodes, '^', ambiguous, preserveDangling);
    }

    private static void ApplyExplicitPowers(List<Node> nodes, HashSet<BallNumber> ambiguous, bool preserveDangling)
    {
        while (true)
        {
            Node powerNode = null;
            foreach (var node in nodes)
            {
                if (!node.alive || !(node.expr is OpNode op)) continue;
                if (op.op != '^' || !op.hasFixedExponent) continue;
                if (op.left != null || op.right != null) continue;
                powerNode = node; break;
            }
            if (powerNode == null) return;

            var power = (OpNode)powerNode.expr;
            Node argument = null;
            bool invalidNeighbor = false;
            foreach (var neighbor in LiveNeighbors(powerNode))
            {
                if (IsPendingOperator(neighbor.expr)) continue;
                if (argument != null) invalidNeighbor = true;
                argument = neighbor;
            }

            if (invalidNeighbor || argument == null)
            {
                if (!preserveDangling)
                {
                    foreach (var b in power.sourceBalls) ambiguous.Add(b);
                    powerNode.alive = false;
                    continue;
                }
                // preserveDangling: leave the pending power node alive; stop
                // this pass so the outer solver can supply the operand.
                return;
            }

            var folded = FoldNumeric(argument.expr, power.fixedExponent, '^');
            ExprNode result = folded;
            if (result == null)
            {
                result = new OpNode
                {
                    op = '^',
                    left = argument.expr,
                    right = power.fixedExponent,
                };
            }
            result.sourceBalls.AddRange(power.sourceBalls);
            powerNode.expr = result;
            AbsorbInto(nodes, powerNode, new List<Node> { argument });
        }
    }

    // ============================================================
    // Products
    // ============================================================

    private static void ApplyProducts(List<Node> nodes, HashSet<BallNumber> ambiguous, bool preserveDangling = false)
    {
        ApplyDirectionalOperators(nodes, '/', ambiguous, preserveDangling);

        while (true)
        {
            Node star = null;
            foreach (var n in nodes)
            {
                if (!n.alive || !(n.expr is OpNode op) || op.op != '*') continue;
                if (op.left != null || op.right != null) continue;
                int foldable = 0;
                foreach (var nb in LiveNeighbors(n))
                {
                    if (IsPendingOperator(nb.expr)) continue;

                    foldable++;
                }
                if (foldable >= 2) { star = n; break; }
            }

            if (star != null)
            {
                // Exclude pending operators (dangling fragments) and any
                // other operator nodes; only real operands can be folded.
                var operands = new List<Node>();
                foreach (var nb in LiveNeighbors(star))
                {
                    if (IsPendingOperator(nb.expr)) continue;

                    operands.Add(nb);
                }
                // Candidate filter guarantees operands.Count >= 2 here.

                ExprNode acc = operands[0].expr;
                for (int i = 1; i < operands.Count; i++)
                {
                    var folded = FoldNumeric(acc, operands[i].expr, '*');
                    if (folded != null) { acc = folded; continue; }
                    var op = new OpNode { op = '*' };
                    op.left = acc;
                    op.right = operands[i].expr;
                    acc = op;
                }
                acc.sourceBalls.AddRange(star.expr.sourceBalls);
                // Same ordering fix as ApplySums: reassign before absorb.
                star.expr = acc;
                AbsorbInto(nodes, star, operands);
                continue;
            }


            // No live '*' had >=2 foldable operands (the candidate loop
            // above proved it). Every live pending '*' is dangling.
            if (!preserveDangling)
            {
                foreach (var n in nodes)
                {
                    if (!n.alive || !(n.expr is OpNode op) || op.op != '*') continue;
                    if (op.left != null || op.right != null) continue;
                    ambiguous.Add(n.expr.sourceBalls[0]);
                    n.alive = false;
                }
            }
            return;
        }
    }

    // ============================================================
    // Sums
    // ============================================================

    private static void ApplySums(List<Node> nodes, HashSet<BallNumber> ambiguous, bool preserveDangling = false)
    {
        ApplyDirectionalOperators(nodes, '-', ambiguous, preserveDangling);

        while (true)
        {
            Node plus = null;
            foreach (var node in nodes)
            {
                if (!node.alive || !(node.expr is OpNode op) || op.op != '+') continue;
                if (op.left != null || op.right != null) continue;
                int foldable = 0;
                foreach (var nb in LiveNeighbors(node))
                {
                    if (IsPendingOperator(nb.expr)) continue;

                    foldable++;
                }
                if (foldable >= 2) { plus = node; break; }
            }

            if (plus != null)
            {
                var operands = new List<Node>();
                foreach (var nb in LiveNeighbors(plus))
                {
                    if (IsPendingOperator(nb.expr)) continue;

                    operands.Add(nb);
                }
                // Candidate filter guarantees operands.Count >= 2 here.

                ExprNode acc = operands[0].expr;
                for (int i = 1; i < operands.Count; i++)
                {
                    var folded = FoldNumeric(acc, operands[i].expr, '+');
                    if (folded != null) { acc = folded; continue; }
                    var op = new OpNode { op = '+' };
                    op.left = acc;
                    op.right = operands[i].expr;
                    acc = op;
                }
                acc.sourceBalls.AddRange(plus.expr.sourceBalls);
                // Assign the folded node BEFORE absorbing, so AbsorbInto
                // accumulates the operands' sourceBalls into the folded
                // node (not into the discarded old plus.expr).
                plus.expr = acc;
                AbsorbInto(nodes, plus, operands);
                continue;
            }

            // No live '+' had >=2 foldable operands (the candidate loop
            // above proved it). Every live pending '+' is dangling.
            if (!preserveDangling)
            {
                foreach (var node in nodes)
                {
                    if (!node.alive || !(node.expr is OpNode op) || op.op != '+') continue;
                    if (op.left != null || op.right != null) continue;
                    ambiguous.Add(node.expr.sourceBalls[0]);
                    node.alive = false;
                }
            }
            return;
        }
    }

    // ============================================================
    // Directional operators (grid-aware)
    // ============================================================
    private static void ApplyDirectionalOperators(
List<Node> nodes, char operation, HashSet<BallNumber> ambiguous, bool preserveDangling = false)
    {
        MarkSharedInputTriangles(nodes, operation, ambiguous);

        while (true)
        {
            var triangles = CollectUnboundTriangles(nodes, operation);
            if (triangles.Count == 0) return;

            Node readyTriangle = null;
            foreach (var t in triangles)
            {
                if (IsReadyToFold(t, triangles))
                {
                    readyTriangle = t;
                    break;
                }
            }

            if (readyTriangle == null)
            {
                if (!preserveDangling)
                {
                    foreach (var t in triangles)
                    {
                        foreach (var ball in t.expr.sourceBalls)
                            if (ball != null) ambiguous.Add(ball);
                        t.alive = false;
                    }
                }
                return;
            }

            var opExpr = (OpNode)readyTriangle.expr;
            // Base is now the first operand, Tip is the second operand.
            Node firstNode = FindSingleOperand(readyTriangle, opExpr, wantTipSide: false);
            Node secondNode = FindSingleOperand(readyTriangle, opExpr, wantTipSide: true);

            if (firstNode == null || secondNode == null)
            {
                if (!preserveDangling)
                {
                    foreach (var ball in opExpr.sourceBalls)
                        if (ball != null) ambiguous.Add(ball);
                    readyTriangle.alive = false;
                }
                continue;
            }

            // First OP Second
            var folded = FoldNumeric(firstNode.expr, secondNode.expr, operation);
            ExprNode result = folded;
            if (result == null)
            {
                result = new OpNode
                {
                    op = operation,
                    left = firstNode.expr,
                    right = secondNode.expr,
                    directionalOperator = opExpr.directionalOperator,
                };
            }
            result.sourceBalls.AddRange(opExpr.sourceBalls);
            readyTriangle.expr = result;
            AbsorbInto(nodes, readyTriangle, new List<Node> { firstNode, secondNode });
        }
    }


    /// <summary>
    /// Grid-aware classification: which of the triangle's two sides is the
    /// neighbor on? Uses cell deltas, not collider geometry.
    /// </summary>
    private static bool ClassifyNeighbor(
DirectionalOperator triangle, Node neighbor, out bool isTipSide)
    {
        isTipSide = false;
        if (triangle == null) return false;
        if (neighbor?.expr?.sourceBalls == null || neighbor.expr.sourceBalls.Count == 0)
            return false;

        var triBall = triangle.GetComponent<BallNumber>();
        if (triBall == null) return false;

        var triBoard = FindBoardOf(triBall);
        if (triBoard == null) return false;

        var triCell = triBoard.CellOf(triBall);
        if (triCell == null) return false;

        bool anyTip = false;
        bool anyBase = false;
        bool anyInRange = false;

        foreach (var ball in neighbor.expr.sourceBalls)
        {
            if (ball == null) continue;
            var neighborCell = triBoard.CellOf(ball);
            if (neighborCell == null) continue;

            Vector2Int delta = neighborCell.Value - triCell.Value;

            // Only consider operands exactly 1 cell away.
            // This prevents folded nodes (which have multiple sourceBalls) from
            // triggering a false "anyTip && anyBase" ambiguity.
            if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) != 1) continue;

            anyInRange = true;

            if (triangle.IsTipSide(delta)) anyTip = true;
            else if (triangle.IsBaseSide(delta)) anyBase = true;
        }

        if (!anyInRange) return false;
        // Mixed (some on tip, some on base) is ambiguous. Reject.
        if (anyTip && anyBase) return false;

        isTipSide = anyTip;
        return true;
    }


    // Simple board lookup helper. With a single board per scene in the
    // grid world, this is cheap. If multiple boards exist, we could cache
    // the mapping but for now just search.
    private static GridBoard FindBoardOf(BallNumber ball)
    {
        var gb = ball.GetComponent<GridBall>();
        if (gb != null && gb.Board != null) return gb.Board.Board;

        foreach (var mgr in UnityEngine.Object.FindObjectsByType<GridBoardManager>(
                    UnityEngine.FindObjectsSortMode.None))
            if (mgr.CellOf(ball) != null) return mgr.Board;
        return null;
    }

    private static List<Node> CollectUnboundTriangles(List<Node> nodes, char operation)
    {
        var result = new List<Node>();
        foreach (var n in nodes)
        {
            if (!n.alive) continue;
            if (!(n.expr is OpNode op)) continue;
            if (op.directionalOperator == null) continue;
            if (op.op != operation) continue;
            if (op.left != null || op.right != null) continue;
            result.Add(n);
        }
        return result;
    }

    private static bool IsReadyToFold(Node t, List<Node> triangles)
    {
        var opExpr = (OpNode)t.expr;
        // Base = First, Tip = Second
        Node firstNode = FindSingleOperand(t, opExpr, wantTipSide: false);
        Node secondNode = FindSingleOperand(t, opExpr, wantTipSide: true);

        if (firstNode == null || secondNode == null) return false;

        foreach (var other in triangles)
        {
            if (other == t) continue;
            var otherExpr = (OpNode)other.expr;
            Node otherFirst = FindSingleOperand(other, otherExpr, wantTipSide: false);
            Node otherSecond = FindSingleOperand(other, otherExpr, wantTipSide: true);

            // Second-Second sharing -> Ambiguous
            if (otherSecond == secondNode) return false;

            // T's First is other's Second -> T waits for other
            if (otherSecond == firstNode) return false;

            // First-First sharing -> leftmost folds first
            if (otherFirst == firstNode)
            {
                if (t.position.x > other.position.x) return false;
                if (Mathf.Approximately(t.position.x, other.position.x) && t.position.y > other.position.y) return false;
            }

            // Note: if otherFirst == secondNode, other waits for T, so T is ready.
        }

        return true;
    }


    private static Node FindSingleOperand(
        Node t, OpNode opExpr, bool wantTipSide)
    {
        Node found = null;
        foreach (var neighbor in LiveNeighbors(t))
        {
            if (neighbor.expr is EqualsMarker) continue;

            if (neighbor.expr is OpNode nbOp &&
                nbOp.directionalOperator != null &&
                nbOp.left == null && nbOp.right == null)
                continue;

            if (IsPendingOperator(neighbor.expr)) continue;
            if (neighbor.expr.sourceBalls.Count == 0) continue;

            if (!ClassifyNeighbor(opExpr.directionalOperator, neighbor, out bool isTipSide))
                continue;

            if (isTipSide == wantTipSide)
            {
                if (found != null) return null;
                found = neighbor;
            }
        }
        return found;
    }

    private static void MarkSharedInputTriangles(
        List<Node> nodes, char operation, HashSet<BallNumber> ambiguous)
    {
        var triangles = new List<Node>();
        foreach (var n in nodes)
        {
            if (!n.alive) continue;
            if (!(n.expr is OpNode op)) continue;
            if (op.directionalOperator == null) continue;
            if (op.op != operation) continue;
            if (op.left != null || op.right != null) continue;
            triangles.Add(n);
        }
        if (triangles.Count < 2) return;

        var toKill = new HashSet<Node>();

        foreach (var candidate in nodes)
        {
            if (!candidate.alive) continue;
            if (toKill.Contains(candidate)) continue;

            if (candidate.expr is OpNode co &&
                co.directionalOperator != null &&
                co.op == operation &&
                co.left == null && co.right == null)
                continue;

            if (candidate.expr.sourceBalls.Count == 0) continue;

            var consumers = new List<Node>();
            foreach (var t in triangles)
            {
                if (t == candidate) continue;
                if (!t.alive) continue;

                if (ClassifyNeighbor(
                        ((OpNode)t.expr).directionalOperator,
                        candidate, out bool isTipSide)
                    && isTipSide)
                {
                    consumers.Add(t);
                }
            }

            if (consumers.Count >= 2)
            {
                foreach (var ball in candidate.expr.sourceBalls)
                    if (ball != null) ambiguous.Add(ball);

                foreach (var t in consumers)
                {
                    foreach (var ball in t.expr.sourceBalls)
                        if (ball != null) ambiguous.Add(ball);
                    toKill.Add(t);

                    // Kill the operands so they don't accidentally get multiplied
                    var first = FindSingleOperand(t, (OpNode)t.expr, wantTipSide: false);
                    var second = FindSingleOperand(t, (OpNode)t.expr, wantTipSide: true);
                    if (first != null) toKill.Add(first);
                    if (second != null) toKill.Add(second);
                }
                toKill.Add(candidate);
            }
        }

        foreach (var n in toKill) n.alive = false;
    }

    private static bool IsPendingOperator(ExprNode expression)
        => expression is OpNode op && op.left == null && op.right == null;



    // ============================================================
    // Graph construction (grid)
    // ============================================================
    private static bool IsImplicitProduct(ExprNode expr)
    => expr is OpNode op
    && op.op == '*'
    && op.implicitMultiplication
    && !op.hasFixedExponent;

    private static List<Node> LiveNeighbors(Node n)
    {
        var list = new List<Node>();
        foreach (var nb in n.neighbors) if (nb.alive) list.Add(nb);
        return list;
    }

    private static Node MergeInto(
        List<Node> allNodes, List<Node> toMerge, ExprNode replacement)
    {
        var mergedSet = new HashSet<Node>(toMerge);
        var newNeighbors = new List<Node>();

        foreach (var m in toMerge)
            foreach (var nb in m.neighbors)
                if (!mergedSet.Contains(nb) && !newNeighbors.Contains(nb))
                    newNeighbors.Add(nb);

        Vector2 mergedPosition = Vector2.zero;
        foreach (var node in toMerge) mergedPosition += node.position;
        if (toMerge.Count > 0) mergedPosition /= toMerge.Count;

        var mergedNode = new Node { expr = replacement, position = mergedPosition };

        foreach (var nb in newNeighbors)
        {
            nb.neighbors.RemoveAll(x => mergedSet.Contains(x));
            nb.neighbors.Add(mergedNode);
            mergedNode.neighbors.Add(nb);
        }

        foreach (var m in toMerge)
            foreach (var b in m.expr.sourceBalls)
                replacement.sourceBalls.Add(b);

        foreach (var m in toMerge) m.alive = false;

        allNodes.Add(mergedNode);
        return mergedNode;
    }

    private static void AbsorbInto(
        List<Node> allNodes, Node keeper, List<Node> absorbed)
    {
        var absorbedSet = new HashSet<Node>(absorbed);

        foreach (var a in absorbed)
        {
            foreach (var b in a.expr.sourceBalls)
                keeper.expr.sourceBalls.Add(b);

            foreach (var nb in a.neighbors)
            {
                if (absorbedSet.Contains(nb) || nb == keeper) continue;
                if (!keeper.neighbors.Contains(nb)) keeper.neighbors.Add(nb);
                nb.neighbors.RemoveAll(x => absorbedSet.Contains(x) || x == a);
                if (!nb.neighbors.Contains(keeper)) nb.neighbors.Add(keeper);
            }

            a.alive = false;
        }
    }

    private static ExprNode MakeProduct(ExprNode a, ExprNode b, bool implicitMultiplication = false)
    {
        if (a is NumberNode na && b is NumberNode nb)
        {
            double v = na.value * nb.value;
            return new NumberNode
            {
                value = v,
                display = v.ToString("G", CultureInfo.InvariantCulture),
            };
        }

        var op = new OpNode { op = '*', implicitMultiplication = implicitMultiplication };
        op.left = a;
        op.right = b;
        return op;
    }

    private static ExprNode FoldNumeric(ExprNode a, ExprNode b, char op)
    {
        if (!(a is NumberNode na) || !(b is NumberNode nb)) return null;

        double v;
        switch (op)
        {
            case '+': v = na.value + nb.value; break;
            case '-': v = na.value - nb.value; break;
            case '*': v = na.value * nb.value; break;
            case '/':
                if (nb.value == 0) return null;
                v = na.value / nb.value;
                break;
            case '^': v = System.Math.Pow(na.value, nb.value); break;
            default: return null;
        }

        var n = new NumberNode
        {
            value = v,
            display = v.ToString("G", CultureInfo.InvariantCulture),
        };
        n.sourceBalls.AddRange(a.sourceBalls);
        n.sourceBalls.AddRange(b.sourceBalls);
        return n;
    }
    internal static bool ValuesAreEquivalent(double l, double r)
    {
        double t = 1e-9 * System.Math.Max(1d,
            System.Math.Max(System.Math.Abs(l), System.Math.Abs(r)));
        return System.Math.Abs(l - r) <= t;
    }

}
