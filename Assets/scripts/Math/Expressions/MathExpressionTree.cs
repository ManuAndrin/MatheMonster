using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ExprNode = MathEquationBuilder.ExprNode;
using FuncNode = MathEquationBuilder.FuncNode;
using NumberNode = MathEquationBuilder.NumberNode;
using OpNode = MathEquationBuilder.OpNode;
using UnaryNode = MathEquationBuilder.UnaryNode;
using UnknownNode = MathEquationBuilder.UnknownNode;
using VarNode = MathEquationBuilder.VarNode;

internal static class MathExpressionTree
{
    internal static bool TryEvaluateNode(ExprNode node, out double value)
    {
        value = 0;
        switch (node)
        {
            case VarNode v:
                if (v.sourceBalls != null)
                {
                    foreach (var ball in v.sourceBalls)
                    {
                        if (ball == null || !ball.HasResolvedVariable) continue;
                        value = ball.ResolvedVariableValue;
                        return true;
                    }
                }
                return false;

            case NumberNode n:
                value = n.value;
                return true;

            case OpNode o when o.left != null && o.right != null:
                if (!TryEvaluateNode(o.left, out double left) ||
                    !TryEvaluateNode(o.right, out double right)) return false;
                switch (o.op)
                {
                    case '+': value = left + right; return true;
                    case '-': value = left - right; return true;
                    case '*': value = left * right; return true;
                    case '/':
                        if (right == 0) return false;
                        value = left / right;
                        return true;
                    case '^': value = System.Math.Pow(left, right); return true;
                }
                return false;

            case OpNode o when o.left != null && o.hasFixedExponent:
                if (!TryEvaluateNode(o.left, out double basis) ||
                    !TryEvaluateNode(o.fixedExponent, out double exponent)) return false;
                value = System.Math.Pow(basis, exponent);
                return true;

            case FuncNode f when f.arg != null:
                if (!TryEvaluateNode(f.arg, out double argument)) return false;
                return TryEvaluateFunction(f.name, argument, out value);

            default:
                return false;
        }
    }

    internal static string FormatFunctionDisplay(string name, string argDisplay, double value)
    {
        switch (name)
        {
            case "%":   return "(" + argDisplay + "%)";
            case "!":   return "(" + argDisplay + "!)";
            case "1/x": return "(1/(" + argDisplay + "))";
            default:    return name + "(" + argDisplay + ")";
        }
    }

    internal static bool TryEvaluateFunction(string name, double arg, out double result)
    {
        string expr;
        switch (name)
        {
            case "%":   expr = "(" + arg.ToString("G", CultureInfo.InvariantCulture) + "%)"; break;
            case "!":   expr = "(" + arg.ToString("G", CultureInfo.InvariantCulture) + "!)"; break;
            case "1/x": expr = "(1/(" + arg.ToString("G", CultureInfo.InvariantCulture) + "))"; break;
            default:    expr = name + "(" + arg.ToString("G", CultureInfo.InvariantCulture) + ")"; break;
        }

        var empty = new Dictionary<char, double>();
        if (MathEquationSolver.TryEvaluateNumericExpression(expr, empty, out result))
            return true;

        if (MathEquationSolver.TryEvaluateNumericExpressionComplex(expr, empty, out var complex) &&
            System.Math.Abs(complex.Imaginary) < 1e-10)
        {
            result = complex.Real;
            return true;
        }

        result = 0;
        return false;
    }

    internal static Func<double, (bool ok, double val)> CompileForRootFinding(
        ExprNode lhs,
        ExprNode rhs,
        char targetLetter,
        IReadOnlyDictionary<char, double> otherVarValues)
    {
        return x =>
        {
            if (!TryEvaluateCompiled(lhs, targetLetter, x, otherVarValues, out double left))
                return (false, 0);
            if (!TryEvaluateCompiled(rhs, targetLetter, x, otherVarValues, out double right))
                return (false, 0);
            double difference = left - right;
            return (double.IsFinite(difference), difference);
        };
    }

    private static bool TryEvaluateCompiled(
        ExprNode node,
        char targetLetter,
        double targetValue,
        IReadOnlyDictionary<char, double> otherVars,
        out double value)
    {
        value = 0;
        switch (node)
        {
            case NumberNode n:
                value = n.value; return true;

            case VarNode v:
                if (v.name == targetLetter) { value = targetValue; return true; }
                if (otherVars != null && otherVars.TryGetValue(v.name, out double otherValue))
                { value = otherValue; return true; }
                return false;

            case UnknownNode _:
                return false;

            case OpNode o when o.left != null && o.right != null:
                if (!TryEvaluateCompiled(o.left, targetLetter, targetValue, otherVars, out double left) ||
                    !TryEvaluateCompiled(o.right, targetLetter, targetValue, otherVars, out double right))
                    return false;
                switch (o.op)
                {
                    case '+': value = left + right; return true;
                    case '-': value = left - right; return true;
                    case '*': value = left * right; return true;
                    case '/':
                        if (right == 0) return false;
                        value = left / right; return true;
                    case '^':
                        value = System.Math.Pow(left, right);
                        return double.IsFinite(value);
                    default: return false;
                }

            case OpNode o when o.left != null && o.hasFixedExponent:
                if (!TryEvaluateCompiled(o.left, targetLetter, targetValue, otherVars, out double basis) ||
                    !TryEvaluateCompiled(o.fixedExponent, targetLetter, targetValue, otherVars, out double exponent))
                    return false;
                value = System.Math.Pow(basis, exponent);
                return double.IsFinite(value);

            case FuncNode f when f.arg != null:
                if (!TryEvaluateCompiled(f.arg, targetLetter, targetValue, otherVars, out double argument))
                    return false;
                return TryEvaluateFunction(f.name, argument, out value);

            case UnaryNode u when u.operand != null:
                if (!TryEvaluateCompiled(u.operand, targetLetter, targetValue, otherVars, out double unaryArgument))
                    return false;
                value = u.op == '-' ? -unaryArgument : unaryArgument;
                return true;

            default:
                return false;
        }
    }

    internal static string Render(ExprNode node)
    {
        switch (node)
        {
            case NumberNode n:  return n.display.Contains("/") ? "(" + n.display + ")" : n.display;
            case VarNode v:     return v.name.ToString();
            case UnknownNode _: return MathEquationSolver.UnknownSymbol.ToString();
            case UnaryNode u:   return u.op + Render(u.operand);
            case OpNode o:      return RenderOp(o);
            case FuncNode f:    return RenderFunc(f);
            default:            return string.Empty;
        }
    }

    private static string RenderOp(OpNode op)
    {
        string left = Render(op.left);
        string right = Render(op.right);
        // Keep operators explicit so adjacent variable sentinels don't parse as one identifier.
        string separator = op.op.ToString();
        return "(" + left + separator + right + ")";
    }

    private static string RenderFunc(FuncNode function)
    {
        string argument = function.arg != null ? Render(function.arg) : "";
        switch (function.name)
        {
            case "%":   return "(" + argument + "%)";
            case "!":   return "(" + argument + "!)";
            case "1/x": return "(1/(" + argument + "))";
            default:    return function.name + "(" + argument + ")";
        }
    }

    internal static string RenderSlots(List<ExprNode> slots)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < slots.Count; i++)
        {
            if (i > 0) builder.Append('=');
            builder.Append(Render(slots[i]));
        }
        return builder.ToString();
    }
}
