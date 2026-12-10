using System;
using System.Collections.Generic;
using System.Numerics;
using Node = MathExpressionParser.Node;
using NodeKind = MathExpressionParser.NodeKind;

internal static class MathExpressionEvaluator
{
    internal static bool TryEvaluateNumericExpression(
        string expression,
        IDictionary<char, double> variables,
        out double value)
    {
        value = 0d;
        if (!TryEvaluateNumericExpressionComplex(expression, variables, out Complex result) ||
            Math.Abs(result.Imaginary) > 1e-10 * Math.Max(1d, Math.Abs(result.Real)))
        {
            return false;
        }

        value = result.Real;
        return IsFinite(value);
    }

    internal static bool TryEvaluateNumericExpressionComplex(
        string expression,
        IDictionary<char, double> variables,
        out Complex value)
    {
        value = Complex.Zero;
        if (variables == null)
        {
            throw new ArgumentNullException(nameof(variables));
        }

        if (!MathExpressionParser.TryParse(expression, out Node parsedExpression, out Node right) || right != null)
        {
            return false;
        }

        return !ContainsUnknown(parsedExpression) &&
               TryEvaluate(parsedExpression, Complex.Zero, ToComplexVariables(variables), out value);
    }

    private static Dictionary<char, Complex> ToComplexVariables(IDictionary<char, double> variables)
    {
        Dictionary<char, Complex> converted = new Dictionary<char, Complex>();
        foreach (KeyValuePair<char, double> variable in variables)
        {
            converted.Add(variable.Key, new Complex(variable.Value, 0d));
        }

        return converted;
    }

    private static bool TryEvaluate(
        Node node,
        Complex unknownValue,
        IDictionary<char, Complex> variables,
        out Complex value)
    {
        value = Complex.Zero;
        if (node.kind == NodeKind.Number)
        {
            value = node.number;
            return true;
        }

        if (node.kind == NodeKind.Unknown)
        {
            value = unknownValue;
            return true;
        }

        if (node.kind == NodeKind.Variable)
        {
            return variables.TryGetValue(node.variable, out value) && IsFinite(value);
        }

        if (node.kind == NodeKind.Limit)
        {
            return TryEvaluateLimit(node, unknownValue, variables, out value);
        }

        if (!TryEvaluate(node.left, unknownValue, variables, out Complex leftValue))
        {
            return false;
        }

        if (node.kind == NodeKind.Unary)
        {
            value = node.operation == "-" ? -leftValue : leftValue;
            return IsFinite(value);
        }

        if (node.kind == NodeKind.Postfix)
        {
            if (node.operation == "%")
            {
                value = leftValue / 100d;
                return IsFinite(value);
            }

            if (node.operation == "!" &&
                Math.Abs(leftValue.Imaginary) < 1e-12 &&
                leftValue.Real >= 0d &&
                leftValue.Real <= 170d &&
                Math.Floor(leftValue.Real) == leftValue.Real)
            {
                double factorial = 1d;
                for (int factor = 2; factor <= (int)leftValue.Real; factor++)
                {
                    factorial *= factor;
                }

                value = new Complex(factorial, 0d);
                return true;
            }

            return false;
        }

        if (node.kind == NodeKind.Function)
        {
            return TryEvaluateFunction(node.operation, leftValue, out value);
        }

        if (!TryEvaluate(node.right, unknownValue, variables, out Complex rightValue))
        {
            return false;
        }

        switch (node.operation)
        {
            case "+":
                value = leftValue + rightValue;
                break;
            case "-":
                value = leftValue - rightValue;
                break;
            case "*":
                value = leftValue * rightValue;
                break;
            case "/":
                if (rightValue == Complex.Zero)
                {
                    return false;
                }

                value = leftValue / rightValue;
                break;
            case "^":
                value = Complex.Pow(leftValue, rightValue);
                break;
            default:
                return false;
        }

        return IsFinite(value);
    }

    private static bool TryEvaluateFunction(string function, Complex argument, out Complex value)
    {
        switch (function)
        {
            case "factorial":
                if (Math.Abs(argument.Imaginary) >= 1e-12 ||
                    argument.Real < 0d ||
                    argument.Real > 170d ||
                    Math.Floor(argument.Real) != argument.Real)
                {
                    value = Complex.Zero;
                    return false;
                }

                double factorial = 1d;
                for (int factor = 2; factor <= (int)argument.Real; factor++)
                {
                    factorial *= factor;
                }

                value = new Complex(factorial, 0d);
                return true;
            case "root":
                value = Complex.Sqrt(argument);
                break;
            case "sqrt":
                value = Complex.Sqrt(argument);
                break;
            case "log":
                value = Complex.Log(argument) / Math.Log(10d);
                break;
            case "ln":
                value = Complex.Log(argument);
                break;
            case "sin":
                value = Complex.Sin(argument);
                break;
            case "cos":
                value = Complex.Cos(argument);
                break;
            case "tan":
                value = Complex.Tan(argument);
                break;
            case "asin":
                value = Complex.Asin(argument);
                break;
            case "acos":
                value = Complex.Acos(argument);
                break;
            case "atan":
                value = Complex.Atan(argument);
                break;
            default:
                value = Complex.Zero;
                return false;
        }

        return IsFinite(value);
    }

    private static bool TryEvaluateLimit(
        Node node,
        Complex unknownValue,
        IDictionary<char, Complex> variables,
        out Complex value)
    {
        value = Complex.Zero;
        if (!TryEvaluate(node.right, unknownValue, variables, out Complex point) ||
            Math.Abs(point.Imaginary) > 1e-12)
        {
            return false;
        }

        char variable = node.operation[0];
        Complex? previousAverage = null;
        double initialStep = Math.Max(1d, Math.Abs(point.Real)) * 0.1d;
        for (int iteration = 0; iteration < 9; iteration++)
        {
            double step = initialStep * Math.Pow(0.1d, iteration);
            Dictionary<char, Complex> leftVariables = new Dictionary<char, Complex>(variables)
            {
                [variable] = new Complex(point.Real - step, 0d)
            };
            Dictionary<char, Complex> rightVariables = new Dictionary<char, Complex>(variables)
            {
                [variable] = new Complex(point.Real + step, 0d)
            };
            if (!TryEvaluate(node.left, unknownValue, leftVariables, out Complex leftValue) ||
                !TryEvaluate(node.left, unknownValue, rightVariables, out Complex rightValue))
            {
                continue;
            }

            Complex average = (leftValue + rightValue) / 2d;
            double scale = Math.Max(1d, Math.Max(leftValue.Magnitude, rightValue.Magnitude));
            bool sidesAgree = (leftValue - rightValue).Magnitude <= 1e-5d * scale;
            bool stable = previousAverage.HasValue &&
                (average - previousAverage.Value).Magnitude <= 1e-5d * Math.Max(1d, average.Magnitude);
            if (sidesAgree && stable && IsFinite(average))
            {
                value = average;
                return true;
            }

            previousAverage = average;
        }

        return false;
    }

    private static bool ContainsUnknown(Node node)
    {
        return node != null &&
               (node.kind == NodeKind.Unknown ||
                ContainsUnknown(node.left) ||
                ContainsUnknown(node.right));
    }

    private static bool IsFinite(Complex value)
    {
        return IsFinite(value.Real) && IsFinite(value.Imaginary);
    }

    private static bool IsFinite(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
