    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using UnityEngine;
    using Object = UnityEngine.Object;


    // Converts grid-adjacent ball clusters into expression trees and solves them.
    // Rewrite-based: balls form a graph; priority-ordered rules collapse the graph
    // into a single ExprNode per side of '='. The ball GameObjects are never touched.
    //
    // Grid version: all "are these two balls connected?" decisions go through
    // GridConnectionRules, which uses cell adjacency and triangle facing.
    // All "which side of a triangle is this neighbor on?" decisions use the
    // triangle's TipDirection / BaseDirection, not collider geometry.
    public static class MathEquationBuilder
    {
        // ============================================================
        // Change versioning (used to cache solver results)
        // ============================================================

        private static int _structuralVersion;
        private static bool _connectionDirty;
        private static bool _contentDirty;

        public static void MarkBallSpawned()        => _structuralVersion++;
        public static void MarkBallDespawned()      => _structuralVersion++;
        public static void MarkContentChanged()     => _contentDirty = true;
        public static void MarkConnectionsChanged() => _connectionDirty = true;

        public static int CurrentStructuralVersion => _structuralVersion;

        public static bool ConsumeContentDirty()
        {
            bool d = _contentDirty;
            _contentDirty = false;
            return d;
        }

        public static bool ConsumeConnectionDirty()
        {
            bool d = _connectionDirty;
            _connectionDirty = false;
            return d;
        }

        public static bool IsContentDirty()     => _contentDirty;
        public static bool IsConnectionDirty()  => _connectionDirty;
        public static void ClearContentDirty()    => _contentDirty = false;
        public static void ClearConnectionDirty() => _connectionDirty = false;


        // ============================================================
        // Partitioning
        // ============================================================

        /// <summary>
        /// Partitions activeBalls into connected components using the grid's
        /// adjacency rules.
        /// </summary>
        public static List<List<BallNumber>> PartitionClusters(
            GridBoard board, List<BallNumber> activeBalls)
        {
            var clusters = new List<List<BallNumber>>();
            if (board == null || activeBalls == null || activeBalls.Count == 0)
                return clusters;

            var activeSet = new HashSet<BallNumber>(activeBalls);
            var visited  = new HashSet<BallNumber>();

            foreach (var start in activeBalls)
            {
                if (start == null || visited.Contains(start)) continue;

                var group = new List<BallNumber>();
                var queue = new Queue<BallNumber>();
                queue.Enqueue(start);
                visited.Add(start);
                group.Add(start);

                while (queue.Count > 0)
                {
                    var cur = queue.Dequeue();
                    foreach (var nb in GridConnectionRules.NeighborsOf(board, cur))
                    {
                        if (visited.Contains(nb)) continue;
                        if (!activeSet.Contains(nb)) continue;   // only stay inside this board's balls
                        visited.Add(nb);
                        queue.Enqueue(nb);
                        group.Add(nb);
                    }
                }

                clusters.Add(group);
            }

            return clusters;
        }



        // ============================================================
        // Public result types
        // ============================================================

        public sealed class ConnectedEquation
        {
            public ExprNode left;
            public ExprNode right;
            public List<BallNumber> balls = new List<BallNumber>();
            public BallNumber equalsBall;
            public HashSet<BallNumber> ambiguousBalls = new HashSet<BallNumber>();
            public string expression;

            public List<ExprNode> slots = new List<ExprNode>();
            public List<List<BallNumber>> slotBalls = new List<List<BallNumber>>();
            public byte equationState = 0;   // 0 blue, 1 green, 2 red
        }

        public sealed class BuildResult
        {
            public List<ConnectedEquation> equations = new List<ConnectedEquation>();
            public HashSet<BallNumber> allAmbiguousBalls = new HashSet<BallNumber>();
            public HashSet<BallNumber> filledBalls = new HashSet<BallNumber>();

            public List<(BallNumber a, BallNumber b)> connectedPairs =
                new List<(BallNumber, BallNumber)>();

            // Bracket groups discovered this pass. Each entry = (level, full footprint cells).
            // Used by GridBoardManager to paint groups red when one of their cells
            // ended up in allAmbiguousBalls.
            public List<(int level, List<Vector2Int> cells)> bracketGroups =
                new List<(int, List<Vector2Int>)>();

            // Bracket groups whose local equation folded to a numeric
            // pair that disagreed (e.g. [2+3=4]). These paint red
            // regardless of parent-level ambiguity.
            public List<List<Vector2Int>> failedLocalBracketGroups =
                new List<List<Vector2Int>>();
        }

        /// <summary>
    /// Output of the propose pass. Carries the ConnectedEquation list (built
    /// once in ProposeCluster) so FinalizeCluster can run the blank solver
    /// and equation-state classification against the same slot objects.
    /// </summary>
       public sealed class ClusterProposal
    {
        public List<ConnectedEquation> equations = new();
        public HashSet<BallNumber> ambiguousBalls = new();
        public List<(BallNumber a, BallNumber b)> connectedPairs = new();
        public List<BallNumber> clusterBalls;

        // ---- Bracket-group metadata ----
        public List<ClusterProposal> bracketChildren = new();

        // Fragments this group collapses to after solving its own cells
        // (with sub-group fragments substituted). One entry per surviving
        // operand fragment: fully-folded sub-clusters become a single
        // NumberNode fragment; dangling operators and unresolved operands
        // stay as their own fragment, at their own cells.
        public List<Fragment> bracketFragments = new();

        /// <summary>Level of this bracket group (1..3). 0 for the parent proposal.</summary>
        public int bracketLevel = 0;

        /// <summary>Cells of this group (empty for parent proposals).</summary>
        public List<Vector2Int> bracketCells = new();

        // ---- Local equation state (B1) ----
        // True iff this group's local graph contained an '=' that folded to
        // a numeric pair (both sides numeric). The fragments then carry the
        // LHS value only.
        public bool bracketResolvedLocally = false;

        // True iff bracketResolvedLocally and the two sides disagreed.
        // Used by the error painter to red the group.
        public bool bracketLocalFailed = false;
    }

    /// <summary>
    /// One surviving fragment from a bracket group's local solve. The parent's
    /// BuildGraph emits each fragment as its own Node; the fragment's cells
    /// determine adjacency to other fragments and to parent cells.
    /// </summary>
    public sealed class Fragment
    {
        public ExprNode expr;
        public Vector2 position;
        public List<Vector2Int> cells = new();
        public List<BallNumber> sourceBalls = new();
    }

        // ============================================================
        // Expression nodes
        // ============================================================

        public abstract class ExprNode
        {
            public List<BallNumber> sourceBalls = new List<BallNumber>();
        }

        public sealed class NumberNode : ExprNode
        {
            public double value;
            public string display;
        }

        public sealed class VarNode : ExprNode
        {
            public char name;
        }

        public sealed class UnknownNode : ExprNode { }

        public sealed class UnaryNode : ExprNode
        {
            public char op;
            public ExprNode operand;
        }

        public sealed class OpNode : ExprNode
        {
            public char op;
            public ExprNode left;
            public ExprNode right;
            public ExprNode fixedExponent;
            public bool hasFixedExponent;
            public DirectionalOperator directionalOperator;   // non-null for '-', '/', '^'
            public bool implicitMultiplication;
        }

        public sealed class FuncNode : ExprNode
        {
            public string name;
            public ExprNode arg;
        }
        internal sealed class EqualsMarker : ExprNode { }
        internal sealed class WallMarker : ExprNode { }

        // ============================================================
        // Internal graph
        // ============================================================
        internal sealed class Node
        {
            public ExprNode expr;
            public List<Node> neighbors = new List<Node>();
            public Vector2 position;
            public bool alive = true;
        }

        // ============================================================
        // Phase A: propose — extract bracket fragments, then build the
        // top-level equation set over the fragment-substituted graph.
        // ============================================================

public static ClusterProposal ProposeCluster(GridBoard board, List<BallNumber> cluster)
{
    var proposal = new ClusterProposal { clusterBalls = cluster };

    if (board == null || cluster == null || cluster.Count < 2)
        return proposal;

    // 1. Extract bracket groups bottom-up. Each group runs its own
    //    interior solver and emits fragments (folded values + anything
    //    that couldn't resolve, passed through unchanged). Groups do
    //    NOT build equations; that's the top-level pass's job.
    ExtractBracketGroups(board, proposal);

    // 2. connectedPairs for the tendril layer.
    for (int i = 0; i < cluster.Count; i++)
    {
        if (cluster[i] == null) continue;
        for (int j = i + 1; j < cluster.Count; j++)
        {
            if (cluster[j] == null) continue;
            if (GridConnectionRules.AreConnected(board, cluster[i], cluster[j]))
                proposal.connectedPairs.Add((cluster[i], cluster[j]));
        }
    }

    // 3. Top-level equation build over the whole cluster with bracket
    //    fragments substituted as single nodes.
    TryBuildConnectedEquation(
        board, cluster,
        proposal.bracketChildren,
        out var eqs,
        out var clusterAmbiguous);

    proposal.equations.AddRange(eqs);
    proposal.ambiguousBalls.UnionWith(clusterAmbiguous);

    VariableClusterSolver.ProposeForCluster(board, cluster, proposal.equations);

    return proposal;
}

// ============================================================
// Bracket extraction (bottom-up)
// ============================================================

private static void ExtractBracketGroups(GridBoard board, ClusterProposal proposal)
{
    if (board == null || proposal.clusterBalls == null) return;

    int maxLevel = 0;
    foreach (var b in proposal.clusterBalls)
    {
        if (b == null) continue;
        var cell = board.CellOf(b);
        if (cell == null) continue;
        int lvl = board.GetBracketLevel(cell.Value);
        if (lvl > maxLevel) maxLevel = lvl;
    }
    if (maxLevel < 1) return;

    for (int level = maxLevel; level >= 1; level--)
        ExtractGroupsAtLevel(board, proposal, level);
}

private static void ExtractGroupsAtLevel(
    GridBoard board, ClusterProposal proposal, int level)
{
    // cell -> ball, only for this cluster.
    var ballByCell = new Dictionary<Vector2Int, BallNumber>();
    foreach (var b in proposal.clusterBalls)
    {
        if (b == null) continue;
        var cell = board.CellOf(b);
        if (cell == null) continue;
        ballByCell[cell.Value] = b;
    }

    // Cells already claimed by a deeper group. Under Model B, a group's
    // footprint is operand ∪ all descendant cells, so this excludes
    // every cell inside any already-built deeper group.
    var claimedCells = new HashSet<Vector2Int>();
    foreach (var child in proposal.bracketChildren)
        foreach (var c in child.bracketCells)
            claimedCells.Add(c);

    // Cells at exactly this level (>= level, not claimed by a deeper group).
    var cellsAtLevel = new HashSet<Vector2Int>();
    foreach (var kv in ballByCell)
    {
        if (board.GetBracketLevel(kv.Key) < level) continue;
        if (claimedCells.Contains(kv.Key)) continue;
        cellsAtLevel.Add(kv.Key);
    }
    if (cellsAtLevel.Count == 0) return;

    // Connected components (4-adjacency) of those cells.
    var visited = new HashSet<Vector2Int>();
    foreach (var start in cellsAtLevel)
    {
        if (visited.Contains(start)) continue;

        var componentCells = new List<Vector2Int>();
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        visited.Add(start);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            componentCells.Add(cur);
            foreach (var d in GridBoard.FourNeighbors)
            {
                var nb = cur + d;
                if (!cellsAtLevel.Contains(nb)) continue;
                if (visited.Contains(nb)) continue;
                visited.Add(nb);
                queue.Enqueue(nb);
            }
        }

        // Cells already claimed by a deeper group that "touch" this
        // component — these become nested children of this group and
        // their footprints are part of this group's full footprint.
        var componentSet = new HashSet<Vector2Int>(componentCells);
        var nestedChildren = new List<ClusterProposal>();
        var fullFootprint = new HashSet<Vector2Int>(componentCells);
        foreach (var child in proposal.bracketChildren)
        {
            bool touches = false;
            foreach (var cc in child.bracketCells)
            {
                if (componentSet.Contains(cc)) { touches = true; break; }
                foreach (var d in GridBoard.FourNeighbors)
                    if (componentSet.Contains(cc + d)) { touches = true; break; }
                if (touches) break;
            }
            if (!touches) continue;
            nestedChildren.Add(child);
            foreach (var c in child.bracketCells) fullFootprint.Add(c);
        }

        // Group balls = operand balls of the component's cells
        //             + every ball in a nested child's footprint.
        var groupBallSet = new HashSet<BallNumber>();
        var groupBalls = new List<BallNumber>();
        foreach (var c in componentCells)
            if (ballByCell.TryGetValue(c, out var ob) && groupBallSet.Add(ob))
                groupBalls.Add(ob);
        foreach (var child in nestedChildren)
            foreach (var cb in child.clusterBalls)
                if (cb != null && groupBallSet.Add(cb))
                    groupBalls.Add(cb);
        if (groupBalls.Count == 0) continue;

        var childProposal = new ClusterProposal
        {
            clusterBalls = groupBalls,
            bracketChildren = nestedChildren,
            bracketLevel = level,
            bracketCells = new List<Vector2Int>(fullFootprint),
        };

        // B1 only collapses when the group is a proper sub-region of a
        // bigger cluster. If the group IS the whole cluster (e.g. a
        // player brackets their entire equation), let the equation
        // structure pass through so the parent's TryBuildConnectedEquation
        // can light up the '=' — hiding the '=' would be confusing.
        bool entireCluster = (groupBalls.Count == proposal.clusterBalls.Count);

        // Run the group's interior solver. No equations — just fragments.
        childProposal.bracketFragments =
            ComputeFragments(board, childProposal, entireCluster)
            ?? new List<Fragment>();

        proposal.bracketChildren.Add(childProposal);
    }
}

// ============================================================
// Interior solve: fold what folds, pass the rest through as fragments.
// ============================================================

private static List<Fragment> ComputeFragments(
    GridBoard board, ClusterProposal proposal, bool entireCluster = false)
{
    if (proposal == null || proposal.clusterBalls == null) return new List<Fragment>();
    if (board == null) return new List<Fragment>();

    // Under Model B, no local syntax filtering: every ball that can't
    // be folded passes through as a fragment at its own cells. The
    // top-level syntax check decides red.

    var removed = new HashSet<BallNumber>();   // never remove here
    var ambiguousLocal = new HashSet<BallNumber>();   // ignored; top level decides
    var graph = EquationGraphBuilder.BuildGraph(board, proposal.clusterBalls, removed,
                           proposal.bracketChildren);
    if (graph.Count == 0) return new List<Fragment>();

    // ---- B1: if the group's local graph has an '=', try to resolve
    //      it into a single value fragment before falling back to
    //      pass-through. See header comment on ClusterProposal. ----
    var equalsNodes = new List<Node>();
    foreach (var n in graph)
        if (n.expr is EqualsMarker) equalsNodes.Add(n);

    if (!entireCluster && equalsNodes.Count == 1)
    {
        var resolved = TryResolveLocalEquation(board, graph, equalsNodes[0],
                                               proposal);
        if (resolved != null)
        {
            proposal.bracketResolvedLocally = true;
            return resolved;
        }
        // If it didn't resolve numerically, fall through to pass-through.
        // The '=' fragment will be handed up as-is, so the parent sees
        // the equation structure and can drive variable proposals.
    }
    else if (equalsNodes.Count > 1)
    {
        // Defensive: two '=' inside one group is too ambiguous to
        // resolve locally. Pass everything through; parent handles it.
    }

    var alive = EquationGraphSolver.SolveRegionFragments(graph, ambiguousLocal, preserveDangling: true);

    var fragments = new List<Fragment>();
    foreach (var node in alive)
    {
        var frag = new Fragment
        {
            expr = node.expr,
            position = node.position,
            sourceBalls = new List<BallNumber>(node.expr.sourceBalls),
        };

        foreach (var b in frag.sourceBalls)
        {
            if (b == null) continue;
            var c = board.CellOf(b);
            if (c != null && !frag.cells.Contains(c.Value))
                frag.cells.Add(c.Value);
        }

        fragments.Add(frag);
    }
    return fragments;
}

// ============================================================
// B1: local equation resolution inside a bracket group.
// ============================================================

private static List<Fragment> TryResolveLocalEquation(
    GridBoard board,
    List<Node> graph,
    Node equalsNode,
    ClusterProposal proposal)
{
    // Partition the group's local graph by this one '='.
    var equalsSet = new HashSet<Node> { equalsNode };

    // Build the regions without killing anything yet.
    var regions = PartitionByEquals(graph, new List<Node> { equalsNode });

    // PartitionByEquals kills equalsNode.alive — restore it so we can
    // reason about the neighbors below. (We're operating on a local
    // graph that we'll discard if this fails; the caller rebuilds.)
    equalsNode.alive = true;

    // A well-formed local equation has exactly two slots.
    // Collect the regions adjacent to the '='.
    var adjacentRegions = new List<List<Node>>();
    var seen = new HashSet<int>();
    foreach (var nb in equalsNode.neighbors)
    {
        if (nb == null) continue;
        int idx = regionIndexOf(regions, nb);
        if (idx < 0) continue;
        if (!seen.Add(idx)) continue;
        adjacentRegions.Add(regions[idx]);
    }

    if (adjacentRegions.Count != 2) return null;

    // Evaluate each side.
    var lhsValue = EquationGraphSolver.SolveRegion(adjacentRegions[0], new HashSet<BallNumber>());
    var rhsValue = EquationGraphSolver.SolveRegion(adjacentRegions[1], new HashSet<BallNumber>());

    if (!TryEvaluateNode(lhsValue, out double lhsNum)) return null;
    if (!TryEvaluateNode(rhsValue, out double rhsNum)) return null;

    // Both sides are numeric. Decide whether they agree.
    bool agree = EquationGraphSolver.ValuesAreEquivalent(lhsNum, rhsNum);
    proposal.bracketLocalFailed = !agree;

    // The group's "value" is the LHS, folded to a clean NumberNode so
    // the parent never has to re-evaluate the inner equation. This is
    // the whole point of B1: hand up a resolved scalar, not a tree.
    var frag = new Fragment
    {
        expr = new NumberNode
        {
            value = lhsNum,
            display = FractionFormatter.Format(lhsNum),
        },
        position = equalsNode.position,
        sourceBalls = new List<BallNumber>(),
    };

    // Source balls = union of everything in the group's graph (both sides
    // + the '=' itself), so cell-mapping by the parent is faithful.
    var ballSet = new HashSet<BallNumber>();
    foreach (var n in graph)
    {
        if (n.expr == null) continue;
        foreach (var b in n.expr.sourceBalls)
            if (b != null && ballSet.Add(b))
                frag.sourceBalls.Add(b);
    }

    foreach (var b in frag.sourceBalls)
    {
        var c = board.CellOf(b);
        if (c != null && !frag.cells.Contains(c.Value))
            frag.cells.Add(c.Value);
    }

    return new List<Fragment> { frag };
}

// ============================================================
// Top-level equation build (unchanged shape, but must be aware that
// bracket children are just fragment nodes; they carry no equations).
// ============================================================

private static bool TryBuildConnectedEquation(
    GridBoard board,
    List<BallNumber> cluster,
    List<ClusterProposal> bracketChildren,
    out List<ConnectedEquation> equations,
    out HashSet<BallNumber> clusterAmbiguous)
{
    equations = new List<ConnectedEquation>();
    clusterAmbiguous = new HashSet<BallNumber>();

    // Unparseable tokens become ambiguous. (Empty balls and '=' excluded.)
            foreach (var ball in cluster)
        {
            if (ball == null) continue;
            string raw = ball.GetMathContent().Trim();
            if (raw.Length == 0 || raw == "=") continue;

            // Functional shapes are not math. Skip them entirely so
            // MakeLeaf's UnknownNode fallback never marks them ambiguous.
            if (BallShapes.IsFunctionalShape(raw))
                continue;

            if (EquationGraphBuilder.MakeLeaf(ball) is UnknownNode)
                clusterAmbiguous.Add(ball);
        }

    // Local syntax check on the full cluster. Because the cluster
    // includes all bracket-group cells, this is the ONLY place a
    // bracket-interior ball can go red — matching Model B.
    var neighborsByBall = GridConnectionRules.BuildNeighborMap(board, cluster);
    HashSet<BallNumber> localSyntaxErrors = new HashSet<BallNumber>();
    BallSyntaxChecker.MarkLocalSyntaxErrors(cluster, neighborsByBall, localSyntaxErrors);

    var removed = new HashSet<BallNumber>(localSyntaxErrors);
            foreach (var ball in cluster)
        {
            if (ball == null) continue;
            string raw = ball.GetMathContent().Trim();
            if (raw.Length == 0 || raw == "=") continue;

            // Functional shapes are never part of an equation; keep them
            // out of the graph entirely so no downstream pass sees them.
            if (BallShapes.IsFunctionalShape(raw))
            {
                removed.Add(ball);
                continue;
            }

            if (EquationGraphBuilder.MakeLeaf(ball) is UnknownNode) removed.Add(ball);
        }
        clusterAmbiguous.UnionWith(localSyntaxErrors);

    var liveAmbiguous = new HashSet<BallNumber>();
    foreach (var b in clusterAmbiguous)
        if (!removed.Contains(b)) liveAmbiguous.Add(b);

    var graph = EquationGraphBuilder.BuildGraph(board, cluster, removed, bracketChildren);

    var equalsNodes = new List<Node>();
    foreach (var n in graph)
        if (n.expr is EqualsMarker) equalsNodes.Add(n);

    if (equalsNodes.Count == 0) return false;

    var regions = PartitionByEquals(graph, equalsNodes);

    var regionResults = new List<ExprNode>();
    var regionBalls = new List<List<BallNumber>>();
    foreach (var region in regions)
    {
        if (region.Count == 0) continue;
        var value = EquationGraphSolver.SolveRegion(region, clusterAmbiguous);
        regionResults.Add(value);
        var bl = new List<BallNumber>();
        foreach (var n in region) bl.AddRange(n.expr.sourceBalls);
        regionBalls.Add(bl);
    }

    foreach (var equalsNode in equalsNodes)
    {
        var slotRegions = new List<ExprNode>();
        var slotBalls = new List<List<BallNumber>>();
        var seenRegionIndexes = new HashSet<int>();

        foreach (var nb in equalsNode.neighbors)
        {
            if (nb == null || !nb.alive) continue;
            int idx = regionIndexOf(regions, nb);
            if (idx < 0) continue;
            if (!seenRegionIndexes.Add(idx)) continue;
            slotRegions.Add(regionResults[idx]);
            slotBalls.Add(regionBalls[idx]);
        }

        var eqBalls = new List<BallNumber>();
        var eqBallSet = new HashSet<BallNumber>();
        foreach (var bl in slotBalls)
            foreach (var b in bl)
                if (b != null && eqBallSet.Add(b)) eqBalls.Add(b);
        if (equalsNode.expr.sourceBalls.Count > 0)
        {
            var eqBall = equalsNode.expr.sourceBalls[0];
            if (eqBall != null && eqBallSet.Add(eqBall)) eqBalls.Add(eqBall);
        }

        equations.Add(new ConnectedEquation
        {
            left = slotRegions.Count > 0 ? slotRegions[0] : null,
            right = slotRegions.Count > 1 ? slotRegions[1] : null,
            balls = eqBalls,
            equalsBall = equalsNode.expr.sourceBalls.Count > 0
                ? equalsNode.expr.sourceBalls[0] : null,
            slots = slotRegions,
            slotBalls = slotBalls,
            ambiguousBalls = liveAmbiguous,
            expression = RenderSlots(slotRegions),
            equationState = 0,
        });
    }

    return true;
}

// ============================================================
// Phase B: fill blanks + classify on the top-level equations only.
// Bracket children contribute no equations; they only contributed
// fragments, which are now folded into `proposal.equations` via the
// shared ExprNode references. Blank patches propagate to fragments
// automatically because `eq.slots` and `frag.expr` point at the
// same ExprNode instances.
// ============================================================

public static BuildResult FinalizeCluster(ClusterProposal proposal)
{
    var result = new BuildResult();
    if (proposal == null) return result;

    var filledBalls = new HashSet<BallNumber>();
    FillAndColorCluster(proposal.equations, filledBalls);

    result.equations.AddRange(proposal.equations);
    result.filledBalls.UnionWith(filledBalls);
    result.allAmbiguousBalls.UnionWith(proposal.ambiguousBalls);
    result.connectedPairs.AddRange(proposal.connectedPairs);

    // Expose bracket cells so GridBoardManager can paint them red when
    // they contain an ambiguous ball from the parent pass.
    CollectBracketFootprints(proposal, result);

    return result;
}

private static void CollectBracketFootprints(
    ClusterProposal proposal, BuildResult result)
{
    if (proposal == null) return;
    foreach (var child in proposal.bracketChildren)
    {
        if (child.bracketLevel > 0 && child.bracketCells != null)
        {
            result.bracketGroups.Add((child.bracketLevel, child.bracketCells));
            if (child.bracketLocalFailed && child.bracketCells.Count > 0)
                result.failedLocalBracketGroups.Add(child.bracketCells);
        }
        CollectBracketFootprints(child, result);
    }
}

            /// <summary>
    /// Recursively replace any UnknownNode in `root` whose sourceBalls contains
    /// `blankBall` with `replacement`. Used after BlankEquationSolver fills a
    /// blank, so nested blanks (e.g. "2 [blank]") become evaluable numbers.
    /// </summary>
    private static void ReplaceUnknownNode(
        ExprNode root, BallNumber blankBall, NumberNode replacement)
    {
        if (root == null) return;

        switch (root)
        {
            case OpNode o:
                if (o.left != null)
                {
                    if (o.left is UnknownNode lu && lu.sourceBalls.Contains(blankBall))
                        o.left = replacement;
                    else ReplaceUnknownNode(o.left, blankBall, replacement);
                }
                if (o.right != null)
                {
                    if (o.right is UnknownNode ru && ru.sourceBalls.Contains(blankBall))
                        o.right = replacement;
                    else ReplaceUnknownNode(o.right, blankBall, replacement);
                }
                if (o.fixedExponent != null)
                {
                    if (o.fixedExponent is UnknownNode eu && eu.sourceBalls.Contains(blankBall))
                        o.fixedExponent = replacement;
                    else ReplaceUnknownNode(o.fixedExponent, blankBall, replacement);
                }
                break;

            case FuncNode f:
                if (f.arg != null)
                {
                    if (f.arg is UnknownNode au && au.sourceBalls.Contains(blankBall))
                        f.arg = replacement;
                    else ReplaceUnknownNode(f.arg, blankBall, replacement);
                }
                break;

            case UnaryNode u:
                if (u.operand != null)
                {
                    if (u.operand is UnknownNode ou && ou.sourceBalls.Contains(blankBall))
                        u.operand = replacement;
                    else ReplaceUnknownNode(u.operand, blankBall, replacement);
                }
                break;
        }
    }

        // ============================================================
        // Fill + color
        // ============================================================

        private static void FillAndColorCluster(
            List<ConnectedEquation> eqs, HashSet<BallNumber> filledBalls)
        {
            var blankResult = BlankEquationSolver.Solve(eqs);

            foreach (var kv in blankResult.filled)
            {
                var blankBall = kv.Key;
                double value = kv.Value;
                string display = FractionFormatter.Format(value);

                blankBall.SetSolverOutput(display);
                filledBalls.Add(blankBall);

                var replacement = new NumberNode { value = value, display = display };
                replacement.sourceBalls.Add(blankBall);

                            for (int ei = 0; ei < eqs.Count; ei++)
            {
                var eq = eqs[ei];
                for (int si = 0; si < eq.slots.Count; si++)
                {
                    if (!eq.slotBalls[si].Contains(blankBall)) continue;

                    // Blank is the whole slot.
                    if (eq.slots[si] is UnknownNode)
                    {
                        eq.slots[si] = replacement;
                        continue;
                    }

                    // Blank is nested inside the slot's expression tree.
                    ReplaceUnknownNode(eq.slots[si], blankBall, replacement);
                }
            }
            }

            foreach (var b in blankResult.ambiguous)
                if (b != null) b.SetAmbiguousOperand(true);

                        BallAppearance.SolveTint tint = blankResult.classification switch
            {
                MathEquationSolver.SolveClassification.Identity          => BallAppearance.SolveTint.DarkGreen,
                MathEquationSolver.SolveClassification.MultipleSolutions => BallAppearance.SolveTint.LightGreen,
                MathEquationSolver.SolveClassification.UniqueSolution    => BallAppearance.SolveTint.BrightGreen,
                _                                                          => BallAppearance.SolveTint.None,
            };

            foreach (var kv in blankResult.filled)
                if (kv.Key != null) kv.Key.SetSolveTint(tint);
#if UNITY_EDITOR
            if (blankResult.classification == MathEquationSolver.SolveClassification.Identity)
                Debug.Log($"[BlankIdentityVisual] tint={tint}, filled={blankResult.filled.Count}");
#endif

            foreach (var eq in eqs)
                eq.equationState = ClassifyEquation(eq);
        }

        private static byte ClassifyEquation(ConnectedEquation eq)
        {
            if (eq.slots.Count < 2) return 0;

            var values = new List<double>(eq.slots.Count);
            foreach (var slot in eq.slots)
            {
                if (!TryEvaluateNode(slot, out double v)) return 0;
                values.Add(v);
            }

            for (int i = 1; i < values.Count; i++)
                if (!EquationGraphSolver.ValuesAreEquivalent(values[0], values[i])) return 2;

            return 1;
        }

                private static List<List<Node>> PartitionByEquals(
            List<Node> graph, List<Node> equalsNodes)
        {
            var regions = new List<List<Node>>();
            var equalsSet = new HashSet<Node>(equalsNodes);
            var visited = new HashSet<Node>();

            foreach (var start in graph)
            {
                if (visited.Contains(start)) continue;
                if (start.expr is WallMarker)
                {
                    visited.Add(start);
                    continue;
                }
                if (equalsSet.Contains(start))
                {
                    visited.Add(start);
                    continue;
                }

                var region = new List<Node>();
                var queue = new Queue<Node>();
                queue.Enqueue(start);
                visited.Add(start);

                while (queue.Count > 0)
                {
                    var cur = queue.Dequeue();
                    region.Add(cur);
                    foreach (var nb in cur.neighbors)
                    {
                        if (visited.Contains(nb)) continue;
                        if (equalsSet.Contains(nb)) continue;
                        if (nb.expr is WallMarker) continue;
                        visited.Add(nb);
                        queue.Enqueue(nb);
                    }
                }

                if (region.Count > 0) regions.Add(region);
            }

            // Kill each equals node so LiveNeighbors (used inside SolveRegion)
            // does not see it as a live operand. SolveRegion runs on each region
            // separately; the '=' balls have already done their job via the
            // neighbor lookups above.
            foreach (var eq in equalsNodes)
                if (eq != null) eq.alive = false;

            return regions;
        }



        // ============================================================
        // Region solver
        // ============================================================

    private static bool TryEvaluateNode(ExprNode node, out double value) =>
        MathExpressionTree.TryEvaluateNode(node, out value);

    private static string FormatFunctionDisplay(string name, string argDisplay, double value) =>
        MathExpressionTree.FormatFunctionDisplay(name, argDisplay, value);

    private static bool TryEvaluateFunction(string name, double arg, out double result) =>
        MathExpressionTree.TryEvaluateFunction(name, arg, out result);

    public static Func<double, (bool ok, double val)> CompileForRootFinding(
        ExprNode lhs,
        ExprNode rhs,
        char targetLetter,
        IReadOnlyDictionary<char, double> otherVarValues) =>
        MathExpressionTree.CompileForRootFinding(lhs, rhs, targetLetter, otherVarValues);

    public static string Render(ExprNode node) => MathExpressionTree.Render(node);

    private static string RenderSlots(List<ExprNode> slots) =>
        MathExpressionTree.RenderSlots(slots);

        private static int regionIndexOf(List<List<Node>> regions, Node node)
        {
            for (int i = 0; i < regions.Count; i++)
                if (regions[i].Contains(node)) return i;
            return -1;
        }

        
    }