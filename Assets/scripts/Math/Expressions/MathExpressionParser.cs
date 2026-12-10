using System;
using System.Globalization;
using System.Numerics;

internal static class MathExpressionParser
{
    internal enum NodeKind
    {
        Number,
        Variable,
        Unknown,
        Unary,
        Binary,
        Function,
        Postfix,
        Limit
    }

    internal sealed class Node
    {
        public NodeKind kind;
        public string operation;
        public Complex number;
        public char variable;
        public Node left;
        public Node right;
    }

    private sealed class Parser
    {
        private readonly string expression;
        private int index;

        public Parser(string expression)
        {
            this.expression = expression;
        }

        public bool TryParse(out Node left, out Node right)
        {
            left = null;
            right = null;
            if (!TryParseAdditive(out left))
            {
                return false;
            }

            SkipWhitespace();
            if (TryConsume('='))
            {
                if (!TryParseAdditive(out right))
                {
                    return false;
                }

                SkipWhitespace();
                if (index < expression.Length && expression[index] == '=')
                {
                    return false;
                }
            }

            SkipWhitespace();
            return index == expression.Length;
        }

        private bool TryParseAdditive(out Node result)
        {
            if (!TryParseMultiplicative(out result))
            {
                return false;
            }

            while (true)
            {
                SkipWhitespace();
                if (!TryConsume('+') && !TryConsume('-'))
                {
                    return true;
                }

                string operation = expression[index - 1].ToString();
                if (!TryParseMultiplicative(out Node right))
                {
                    return false;
                }

                result = CreateNode(NodeKind.Binary, operation, result, right);
            }
        }

        private bool TryParseMultiplicative(out Node result)
        {
            if (!TryParseUnary(out result))
            {
                return false;
            }

            while (true)
            {
                SkipWhitespace();
                if (TryConsume('*') || TryConsume('\u00d7') ||
                    TryConsume(MathEquationSolver.ImplicitMultiplicationSymbol))
                {
                    if (!TryParseUnary(out Node right))
                    {
                        return false;
                    }

                    result = CreateNode(NodeKind.Binary, "*", result, right);
                }
                else if (TryConsume('/') || TryConsume('\u00f7'))
                {
                    if (!TryParseUnary(out Node right))
                    {
                        return false;
                    }

                    result = CreateNode(NodeKind.Binary, "/", result, right);
                }
                else if (StartsPrimary())
                {
                    if (!TryParseUnary(out Node right))
                    {
                        return false;
                    }

                    result = CreateNode(NodeKind.Binary, "*", result, right);
                }
                else
                {
                    return true;
                }
            }
        }

        private bool TryParseUnary(out Node result)
        {
            SkipWhitespace();
            if (TryConsume('+') || TryConsume('-'))
            {
                string operation = expression[index - 1].ToString();

                if (!TryParsePower(out Node operand))
                {
                    result = null;
                    return false;
                }

                result = CreateNode(NodeKind.Unary, operation, operand, null);
                return true;
            }

            return TryParsePower(out result);
        }

        private bool TryParsePower(out Node result)
        {
            if (!TryParsePostfix(out result))
            {
                return false;
            }

            SkipWhitespace();
            if (TryConsume('^'))
            {
                if (!TryParseUnary(out Node exponent))
                {
                    return false;
                }

                result = CreateNode(NodeKind.Binary, "^", result, exponent);
            }

            return true;
        }

        private bool TryParsePostfix(out Node result)
        {
            if (!TryParsePrimary(out result))
            {
                return false;
            }

            while (true)
            {
                SkipWhitespace();
                if (TryConsume('!'))
                {
                    result = CreateNode(NodeKind.Postfix, "!", result, null);
                }
                else if (TryConsume('%'))
                {
                    result = CreateNode(NodeKind.Postfix, "%", result, null);
                }
                else
                {
                    return true;
                }
            }
        }

        private bool TryParsePrimary(out Node result)
        {
            SkipWhitespace();
            result = null;
            if (index >= expression.Length)
            {
                return false;
            }

            if (expression[index] == MathEquationSolver.UnknownSymbol)
            {
                index++;
                result = new Node { kind = NodeKind.Unknown };
                return true;
            }

            if (expression[index] == '(')
            {
                index++;
                if (!TryParseAdditive(out result))
                {
                    return false;
                }

                SkipWhitespace();
                return TryConsume(')');
            }

            if (char.IsLetter(expression[index]))
            {
                int start = index;
                while (index < expression.Length && char.IsLetter(expression[index]))
                {
                    index++;
                }

                string identifier = expression.Substring(start, index - start).ToLowerInvariant();
                if (identifier == "pi")
                {
                    result = new Node { kind = NodeKind.Number, number = new Complex(Math.PI, 0d) };
                    return true;
                }

                if (identifier == "e")
                {
                    result = new Node { kind = NodeKind.Number, number = new Complex(Math.E, 0d) };
                    return true;
                }

                if (identifier == "i")
                {
                    result = new Node { kind = NodeKind.Number, number = Complex.ImaginaryOne };
                    return true;
                }

                if (IsFunction(identifier))
                {
                    return TryParseFunction(identifier, out result);
                }

                if (identifier.Length == 1)
                {
                    result = new Node { kind = NodeKind.Variable, variable = expression[start] };
                    return true;
                }

                return false;
            }

            int numberStart = index;
            bool hasDigit = false;
            while (index < expression.Length && char.IsDigit(expression[index]))
            {
                hasDigit = true;
                index++;
            }

            if (index < expression.Length && expression[index] == '.')
            {
                index++;
                while (index < expression.Length && char.IsDigit(expression[index]))
                {
                    hasDigit = true;
                    index++;
                }
            }

            if (!hasDigit ||
                !double.TryParse(
                    expression.Substring(numberStart, index - numberStart),
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out double number))
            {
                index = numberStart;
                return false;
            }

            result = new Node { kind = NodeKind.Number, number = new Complex(number, 0d) };
            return true;
        }

        private bool TryParseFunction(string name, out Node result)
        {
            result = null;
            SkipWhitespace();
            if (name == "lim")
            {
                if (!TryConsume('(') ||
                    !TryParseAdditive(out Node body))
                {
                    return false;
                }

                SkipWhitespace();
                if (!TryConsume(','))
                {
                    return false;
                }

                SkipWhitespace();
                if (index >= expression.Length || !char.IsLetter(expression[index]))
                {
                    return false;
                }

                char variable = expression[index++];
                SkipWhitespace();
                if (!TryConsume('-') || !TryConsume('>') ||
                    !TryParseAdditive(out Node point))
                {
                    return false;
                }

                SkipWhitespace();
                if (!TryConsume(')'))
                {
                    return false;
                }

                result = CreateNode(NodeKind.Limit, variable.ToString(), body, point);
                return true;
            }

            if (TryConsume('('))
            {
                if (!TryParseAdditive(out Node argument))
                {
                    return false;
                }

                SkipWhitespace();
                if (!TryConsume(')'))
                {
                    return false;
                }

                result = CreateNode(NodeKind.Function, name, argument, null);
                return true;
            }

            if (!TryParseUnary(out Node firstArgument))
            {
                return false;
            }

            Node combinedArgument = firstArgument;
            while (true)
            {
                SkipWhitespace();
                if (TryConsume(MathEquationSolver.ImplicitMultiplicationSymbol))
                {
                    if (!TryParsePostfix(out Node markedAdjacentArgument))
                    {
                        return false;
                    }

                    combinedArgument = CreateNode(
                        NodeKind.Binary,
                        "*",
                        combinedArgument,
                        markedAdjacentArgument);
                    continue;
                }

                if (!StartsPrimary())
                {
                    break;
                }

                if (!TryParsePostfix(out Node adjacentArgument))
                {
                    return false;
                }

                combinedArgument = CreateNode(
                    NodeKind.Binary,
                    "*",
                    combinedArgument,
                    adjacentArgument);
            }

            result = CreateNode(NodeKind.Function, name, combinedArgument, null);
            return true;
        }

        private bool StartsPrimary()
        {
            return index < expression.Length &&
                   (expression[index] == '(' ||
                    expression[index] == MathEquationSolver.UnknownSymbol ||
                    char.IsDigit(expression[index]) ||
                    char.IsLetter(expression[index]) ||
                    expression[index] == '.');
        }

        private bool TryConsume(char character)
        {
            if (index >= expression.Length || expression[index] != character)
            {
                return false;
            }

            index++;
            return true;
        }

        private void SkipWhitespace()
        {
            while (index < expression.Length && char.IsWhiteSpace(expression[index]))
            {
                index++;
            }
        }
    }

    internal static bool TryParse(string expression, out Node left, out Node right) =>
        new Parser(expression).TryParse(out left, out right);

    internal static bool IsReservedIdentifier(string identifier)
    {
        string name = identifier.ToLowerInvariant();
        return name == "pi" || name == "e" || name == "i" || IsFunction(name);
    }

    private static bool IsFunction(string name)
    {
        switch (name)
        {
            case "root":
            case "log":
            case "factorial":
            case "sqrt":
            case "ln":
            case "sin":
            case "cos":
            case "tan":
            case "asin":
            case "acos":
            case "atan":
            case "lim":
                return true;
            default:
                return false;
        }
    }

    private static Node CreateNode(NodeKind kind, string operation, Node left, Node right)
    {
        return new Node
        {
            kind = kind,
            operation = operation,
            left = left,
            right = right
        };
    }
}
