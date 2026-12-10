using System;
using System.Collections.Generic;
using UnityEngine;
using BallPlacement = TestSpawner.BallPlacement;
using TestSetup = TestSpawner.TestSetup;

internal static class TestCaseCatalog
{
    internal static List<TestSetup> CreateAll()
    {
        var tests = new List<TestSetup>();
        // ---------- SUM ----------
        tests.Add(new TestSetup("SUM", "Two numbers", "2 + 3 = 5",
            Row("2", "+", "3", "=")));
        tests.Add(new TestSetup("SUM", "Three terms", "2 + 3 + 4 = 9",
            Row("2", "+", "3", "+", "4", "=")));
        tests.Add(new TestSetup("SUM", "Subtraction", "8 - 3 = 5",
            Row("8", "-", "3", "=")));
        tests.Add(new TestSetup("SUM", "Mixed precedence", "2 + 3 * 4 = 14",
            Row("2", "+", "3", "*", "4", "=")));
        tests.Add(new TestSetup("SUM", "Branched sum", "Check branch traversal and grouping",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 0, "+"),
            new BallPlacement(2, 0, "3"),
            new BallPlacement(1, 1, "+"),
            new BallPlacement(1, 2, "4"),
            new BallPlacement(3, 0, "="),
            new BallPlacement(4, 0, "")));
        tests.Add(new TestSetup("SUM", "number and + touching", "Expected result",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(0, 1, "+"),
            new BallPlacement(1, 0, "="),
            new BallPlacement(2, 0, ""),
            new BallPlacement(-1, 1, "3")));
        tests.Add(new TestSetup("SUM", "T Fork", "Expected result",
            new BallPlacement(0, 0, ""),
            new BallPlacement(-2, 0, "3"),
            new BallPlacement(-2, -1, "-"),
            new BallPlacement(-2, -2, "1"),
            new BallPlacement(-3, 2, "2"),
            new BallPlacement(-1, 0, "="),
            new BallPlacement(-2, 1, "+")));
        tests.Add(new TestSetup("SUM", "2 touching number groups", "Expected result",
            new BallPlacement(0, 0, "+"),
            new BallPlacement(2, 2, "+"),
            new BallPlacement(4, 1, ""),
            new BallPlacement(3, 1, "="),
            new BallPlacement(-1, 0, "2"),
            new BallPlacement(2, 3, "2"),
            new BallPlacement(2, 1, "3"),
            new BallPlacement(1, 0, "2")));
        tests.Add(new TestSetup("SUM", "minus then plus", "Expected result",
            new BallPlacement(0, 0, "5"),
            new BallPlacement(6, -1, ""),
            new BallPlacement(2, 0, "2"),
            new BallPlacement(5, -1, "="),
            new BallPlacement(1, 0, "-"),
            new BallPlacement(4, -1, "162"),
            new BallPlacement(3, 0, "+")));

        // ---------- PRODUCT ----------
        tests.Add(new TestSetup("PRODUCT", "touching numbers test", "Expected result",
            new BallPlacement(0, 0, "/"),
            new BallPlacement(1, 0, "2"),
            new BallPlacement(-1, -1, "2"),
            new BallPlacement(1, -1, "2"),
            new BallPlacement(-1, 0, "8"),
            new BallPlacement(3, 0, ""),
            new BallPlacement(2, 0, "=")));
        tests.Add(new TestSetup("PRODUCT", "Multiplication", "2 * 3 = 6",
            Row("2", "*", "3", "=")));
        tests.Add(new TestSetup("PRODUCT", "Implicit multiplication", "2 touching 3 means 2 * 3 = 6",
            Row("2", "3", "=")));
        tests.Add(new TestSetup("PRODUCT", "Division", "8 / 2 = 4",
            Row("8", "/", "2", "=")));
        tests.Add(new TestSetup("PRODUCT", "Power", "2 ^ 3 = 8",
            Row("2", "^", "3", "=")));
        tests.Add(new TestSetup("PRODUCT", "Branched product", "Check branch traversal around multiplication",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 0, "*"),
            new BallPlacement(2, 0, "3"),
            new BallPlacement(1, 1, "*"),
            new BallPlacement(1, 2, "4"),
            new BallPlacement(3, 0, "="),
            new BallPlacement(4, 0, "")));

        // ---------- FUNCTIONS ----------
        tests.Add(new TestSetup("FUNCTIONS", "sin", "sin(0) = 0",
            Row("sin", "0", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "cos", "cos(0) = 1",
            Row("cos", "0", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "tan", "tan(0) = 0",
            Row("tan", "0", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "log", "log(1) = 0",
            Row("log", "1", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "root", "root(9) = 3",
            Row("root", "9", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "factorial", "factorial(5) = 120",
            Row("factorial", "5", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "Inverse trig", "asin(0) = 0",
            Row("asin", "0", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "Function with two touching numbers",
            "Check whether function captures adjacent numbers until the next operator",
            Row("sin", "2", "3", "+", "4", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "Function branch", "Check function input when a number branches off",
            new BallPlacement(0, 0, "sin"),
            new BallPlacement(1, 0, "3"),
            new BallPlacement(1, 1, "2"),
            new BallPlacement(2, 0, "+"),
            new BallPlacement(3, 0, "4"),
            new BallPlacement(4, 0, "="),
            new BallPlacement(5, 0, "")));
        tests.Add(new TestSetup("FUNCTIONS", "2 touch f()", "Expected result",
            new BallPlacement(0, 0, "sin"),
            new BallPlacement(2, 0, "="),
            new BallPlacement(-1, 0, "pi"),
            new BallPlacement(1, 0, "0"),
            new BallPlacement(3, 0, "")));



        // ---------- SYNTAX ----------
        tests.Add(new TestSetup("SYNTAX", "Function with two numbers (sin 2 3)", "sin red",
            Row("sin", "2", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Function with three numbers (sin 2 3 4)", "sin red",
            Row("sin", "2", "3", "4", "=")));
        tests.Add(new TestSetup("SYNTAX", "Function with no argument (sin =)", "sin red, nothing to apply to",
            Row("sin", "=")));
        tests.Add(new TestSetup("SYNTAX", "Function touching operator (sin + 2)", "sin red, + red",
            Row("sin", "+", "2", "=")));
        tests.Add(new TestSetup("SYNTAX", "Multiplication with one operand (2 * =)", "* red",
            Row("2", "*", "=")));
        tests.Add(new TestSetup("SYNTAX", "Division with one operand (2 / =)", "/ red",
            Row("2", "/", "=")));
        tests.Add(new TestSetup("SYNTAX", "Power with one operand (2 ^ =)", "^ red",
            Row("2", "^", "=")));
        tests.Add(new TestSetup("SYNTAX", "Multiplication with three operands (2 * 3 * 4)", "nothing red — chainable",
            Row("2", "*", "3", "*", "4", "=")));
        tests.Add(new TestSetup("SYNTAX", "Division with three operands (2 / 3 / 4)", "/ red (both), ambiguous chain",
            Row("2", "/", "3", "/", "4", "=")));
        tests.Add(new TestSetup("SYNTAX", "Power with three operands (2 ^ 3 ^ 4)", "^ red, ambiguous chain",
            Row("2", "^", "3", "^", "4", "=")));
        tests.Add(new TestSetup("SYNTAX", "Plus with one operand (2 + =)", "nothing red — unary allowed",
            Row("2", "+", "=")));
        tests.Add(new TestSetup("SYNTAX", "Minus with one operand (2 - =)", "nothing red — unary allowed",
            Row("2", "-", "=")));
        tests.Add(new TestSetup("SYNTAX", "Two unary pluses (2 + + 3)", "nothing red — unary chain valid",
            Row("2", "+", "+", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Three unary pluses (2 + + + 3)", "no red, solves to 5",
            Row("2", "+", "+", "+", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Three unary minuses (2 - - - 3)", "no red, solves to -1",
            Row("2", "-", "-", "-", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Mixed unary chain (2 + - + 3)", "no red, solves to -1",
            Row("2", "+", "-", "+", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Times unary minus (2 * - 3)", "no red, solves to -6",
            Row("2", "*", "-", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Divide unary minus (8 / - 2)", "no red, solves to -4",
            Row("8", "/", "-", "2", "=")));
        tests.Add(new TestSetup("SYNTAX", "Power unary minus (2 ^ - 2)", "no red, solves to 0.25",
            Row("2", "^", "-", "2", "=")));
        tests.Add(new TestSetup("SYNTAX", "Two unary minuses (2 - - 3)", "nothing red — unary chain valid",
            Row("2", "-", "-", "3", "=")));
        tests.Add(new TestSetup("SYNTAX", "Number between two functions", "number red",
            new BallPlacement(-1, 0, "sin"),
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 0, "cos"),
            new BallPlacement(2, 0, "=")));
        tests.Add(new TestSetup("SYNTAX", "Number between three functions", "number red",
            new BallPlacement(-1, 0, "sin"),
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 0, "cos"),
            new BallPlacement(0, 1, "tan"),
            new BallPlacement(2, 0, "=")));

        // ---------- VALID ----------
        tests.Add(new TestSetup("VALID", "Simple sum", "no red, solves",
            Row("2", "+", "3", "=")));
        tests.Add(new TestSetup("VALID", "Simple product", "no red, solves",
            Row("2", "*", "3", "=")));
        tests.Add(new TestSetup("VALID", "Simple division", "no red, solves",
            Row("8", "/", "2", "=")));
        tests.Add(new TestSetup("VALID", "Simple power", "no red, solves",
            Row("2", "^", "3", "=")));
        tests.Add(new TestSetup("VALID", "Simple brackets", "no red, solves",
            Row("(", "2", "+", "3", ")", "=")));
        tests.Add(new TestSetup("VALID", "Bracket times number", "no red, solves",
            Row("(", "2", "+", "3", ")", "*", "4", "=")));
        tests.Add(new TestSetup("VALID", "Number times bracket", "no red, solves",
            Row("4", "*", "(", "2", "+", "3", ")", "=")));
        tests.Add(new TestSetup("VALID", "Function with brackets", "no red, solves",
            Row("sin", "(", "0", "+", "0", ")", "=")));
        tests.Add(new TestSetup("VALID", "Nested brackets", "no red, solves",
            Row("(", "(", "2", "+", "3", ")", "*", "4", ")", "=")));
        tests.Add(new TestSetup("VALID", "Chain of plus", "no red, solves",
            Row("2", "+", "3", "+", "4", "=")));
        tests.Add(new TestSetup("VALID", "Chain of times", "no red, solves",
            Row("2", "*", "3", "*", "4", "=")));
        tests.Add(new TestSetup("VALID", "Mixed plus and times", "no red, solves",
            Row("2", "+", "3", "*", "4", "=")));
        tests.Add(new TestSetup("VALID", "Minus then plus", "no red, solves",
            Row("5", "-", "2", "+", "162", "=")));
        tests.Add(new TestSetup("VALID", "Division then times", "no red, solves",
            Row("8", "/", "2", "*", "4", "=")));

        // ---------- STUCK ----------
        tests.Add(new TestSetup("STUCK", "Operator with no operands", "stuck, operator red via stuck",
            Row("+", "=")));
        tests.Add(new TestSetup("STUCK", "Two numbers with no operator", "number pair merges, side stuck, red",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 0, "3"),
            new BallPlacement(3, 0, "=")));
        tests.Add(new TestSetup("STUCK", "Only operators", "all stuck, red",
            Row("+", "*", "=")));
        tests.Add(new TestSetup("STUCK", "Two equals", "invalid, no equations built",
            Row("2", "=", "3", "=")));
        tests.Add(new TestSetup("STUCK", "No equals", "invalid cluster, nothing red (or everything red)",
            Row("2", "+", "3")));
        tests.Add(new TestSetup("STUCK", "Dangling operator before equals", "operator red via stuck",
            Row("2", "+", "=")));


        // ---------- COMPLEX ----------
        tests.Add(new TestSetup("COMPLEX", "Function result plus number", "no red, solves",
            Row("sin", "0", "+", "4", "=")));
        tests.Add(new TestSetup("COMPLEX", "Number times function", "no red, solves",
            Row("2", "*", "sin", "0", "=")));
        tests.Add(new TestSetup("COMPLEX", "Implicit multiplication of constants", "no red",
            Row("2", "pi", "=")));
        tests.Add(new TestSetup("COMPLEX", "Constant pi alone", "no red",
            Row("pi", "=")));
        tests.Add(new TestSetup("COMPLEX", "Constant e plus 1", "no red",
            Row("e", "+", "1", "=")));
        tests.Add(new TestSetup("COMPLEX", "Variable plus number", "no red",
            Row("x", "+", "2", "=")));

        // ---------- POSITIONAL ----------
        tests.Add(new TestSetup("POSITIONAL", "T-fork of plus", "some balls red — ambiguous",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 0, "+"),
            new BallPlacement(2, 0, "3"),
            new BallPlacement(1, 1, "+"),
            new BallPlacement(1, 2, "4"),
            new BallPlacement(3, 0, "=")));
        tests.Add(new TestSetup("POSITIONAL", "Two functions fighting over a number", "middle number red",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 1, "sin"),
            new BallPlacement(2, 2, "5"),
            new BallPlacement(1, -1, "cos"),
            new BallPlacement(3, 1, "=")));

        tests.Add(new TestSetup("POSITIONAL", "Operators on both sides of a number", "number red if two functions",
            new BallPlacement(0, 0, "2"),
            new BallPlacement(1, 1, "sin"),
            new BallPlacement(1, -1, "cos"),
            new BallPlacement(2, 0, "=")));

        // ---------- FRACTIONS ----------
        tests.Add(new TestSetup("FRACTIONS", "'/3' = 1/3", "0.333...",
            Row("/3", "=")));
        tests.Add(new TestSetup("FRACTIONS", "'/x' symbolic", "1/x (unsolvable numeric)",
            Row("/x", "=")));
        tests.Add(new TestSetup("FRACTIONS", "2 touching 1/3 = 2/3", "0.666...",
            Row("2", "/3", "=")));
        tests.Add(new TestSetup("FRACTIONS", "1/3 * 1/4 = 1/12", "0.08333...",
            Row("/3", "/4", "=")));
        tests.Add(new TestSetup("FRACTIONS", "2 * 1/3 * 3 = 2", "2",
            Row("2", "/3", "*", "3", "=")));

        // ---------- POWERS ----------
        tests.Add(new TestSetup("POWERS", "Explicit '^2' squares operand", "2^2 = 4",
            Row("2", "^2", "=", "4")));
        tests.Add(new TestSetup("POWERS", "'^3' cubes operand", "2^3 = 8",
            Row("2", "^3", "=")));
        tests.Add(new TestSetup("POWERS", "'^x' symbolic", "2^x (unsolvable without x)",
            Row("2", "^x", "=")));

        // ---------- EQUALS ----------
        tests.Add(new TestSetup("EQUALS", "Equals with 1 slot → blue", "2 = (blue)",
            Row("2", "=")));
        tests.Add(new TestSetup("EQUALS", "Equals with 2 equal slots → green", "2 = 2",
            Row("2", "=", "2")));
        tests.Add(new TestSetup("EQUALS", "Equals with 2 disagreeing slots → red", "2 = 3",
            Row("2", "=", "3")));
        tests.Add(new TestSetup("EQUALS", "Empty ball solved to 4", "2+2 = [4]",
            Row("2", "+", "2", "=", "")));

        // ---------- DANGLING ----------
        tests.Add(new TestSetup("DANGLING", "Dangling '+' → red", "2 + =",
            Row("2", "+", "=")));
        tests.Add(new TestSetup("DANGLING", "Dangling '*' → red", "2 * =",
            Row("2", "*", "=")));
        tests.Add(new TestSetup("DANGLING", "Dangling function → red", "sin =",
            Row("sin", "=")));

                // ---------- BRACKETS3 (Stage 3.1 — bracket collapse) ----------
        //
        // Row layout for these tests is left-to-right at y = 0.
        // BallPlacement bracketLevel is applied by SpawnTestAt after the ball
        // is placed, so bracket groups are formed from the spawned cells.

        tests.Add(new TestSetup("BRACKETS3", "[2+3]*4=20 (green)", "5*4=20, green",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 1),
            new BallPlacement(3, 0, "*", null, 0),
            new BallPlacement(4, 0, "4", null, 0),
            new BallPlacement(5, 0, "=", null, 0),
            new BallPlacement(6, 0, "20", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2+3]=5 (green)", "5=5, green",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 1),
            new BallPlacement(3, 0, "=", null, 0),
            new BallPlacement(4, 0, "5", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2+3]*4=21 (red)", "5*4=21, red",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 1),
            new BallPlacement(3, 0, "*", null, 0),
            new BallPlacement(4, 0, "4", null, 0),
            new BallPlacement(5, 0, "=", null, 0),
            new BallPlacement(6, 0, "21", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2+3]+4=9 (green)", "5+4=9, green",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 1),
            new BallPlacement(3, 0, "+", null, 0),
            new BallPlacement(4, 0, "4", null, 0),
            new BallPlacement(5, 0, "=", null, 0),
            new BallPlacement(6, 0, "9", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2]*[3]=6 (green, two groups)", "2*3=6, green",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "*", null, 0),
            new BallPlacement(2, 0, "3", null, 1),
            new BallPlacement(3, 0, "=", null, 0),
            new BallPlacement(4, 0, "6", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2+3]+[x]=10 (blue, x unresolved)", "5+?=10, blue",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 1),
            new BallPlacement(3, 0, "+", null, 0),
            new BallPlacement(4, 0, "x", null, 1),
            new BallPlacement(5, 0, "=", null, 0),
            new BallPlacement(6, 0, "10", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2+] (invalid group → parent red)", "group fails, parent red",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "=", null, 0),
            new BallPlacement(3, 0, "3", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "[2+3] alone (no effect, no equals)", "no equals, no solve",
            new BallPlacement(0, 0, "2", null, 1),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 1)));

        tests.Add(new TestSetup("BRACKETS3", "2+3=5 (no brackets, control)", "green, unchanged",
            new BallPlacement(0, 0, "2", null, 0),
            new BallPlacement(1, 0, "+", null, 0),
            new BallPlacement(2, 0, "3", null, 0),
            new BallPlacement(3, 0, "=", null, 0),
            new BallPlacement(4, 0, "5", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "level 2 bracket treated as level 1", "5=5, green",
            new BallPlacement(0, 0, "2", null, 2),
            new BallPlacement(1, 0, "+", null, 2),
            new BallPlacement(2, 0, "3", null, 2),
            new BallPlacement(3, 0, "=", null, 0),
            new BallPlacement(4, 0, "5", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "level 3 bracket treated as level 1", "5*2=10, green",
            new BallPlacement(0, 0, "2", null, 3),
            new BallPlacement(1, 0, "+", null, 3),
            new BallPlacement(2, 0, "3", null, 3),
            new BallPlacement(3, 0, "*", null, 0),
            new BallPlacement(4, 0, "2", null, 0),
            new BallPlacement(5, 0, "=", null, 0),
            new BallPlacement(6, 0, "10", null, 0)));

                // ---------- BRACKETS3 — Stage 3.3 (stacked levels) ----------
        //
        // Nested bracket: level 3 group inside a level 1 group.
        // Row:  2(L3) +(L3) 3(L3) *(L1) 4(L1) =(L0) 20(L0)
        // Level 3: {2, +, 3} = 5
        // Level 1: {5, *, 4}  = 20
        // Parent:  20 = 20    -> green
        tests.Add(new TestSetup("BRACKETS3", "Nested: [[2+3]*4]=20 (green)", "5*4=20, green",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "3",  null, 3),
            new BallPlacement(3, 0, "*",  null, 1),
            new BallPlacement(4, 0, "4",  null, 1),
            new BallPlacement(5, 0, "=",  null, 0),
            new BallPlacement(6, 0, "20", null, 0)));

        tests.Add(new TestSetup("BRACKETS3", "Nested: [[2+3]*4]=24 (red)", "5*4=24, red",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "3",  null, 3),
            new BallPlacement(3, 0, "*",  null, 1),
            new BallPlacement(4, 0, "4",  null, 1),
            new BallPlacement(5, 0, "=",  null, 0),
            new BallPlacement(6, 0, "24", null, 0)));

        // Sibling sub-groups at the same level:
        //   2(L3) +(L3) 3(L3) *(L1) 4(L3) -(L3) 1(L3) =(L0) 15(L0)
        // Level 3: {2,+,3} = 5, {4,-,1} = 3
        // Level 1: {5, *, 3} = 15
        // Parent:  15 = 15 -> green
        tests.Add(new TestSetup("BRACKETS3", "Siblings: [2+3]*[4-1]=15 (green)", "5*3=15, green",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "3",  null, 3),
            new BallPlacement(3, 0, "*",  null, 1),
            new BallPlacement(4, 0, "4",  null, 3),
            new BallPlacement(5, 0, "-",  null, 3),
            new BallPlacement(6, 0, "1",  null, 3),
            new BallPlacement(7, 0, "=",  null, 0),
            new BallPlacement(8, 0, "15", null, 0)));

        // Three levels deep:
        //   [[[2+3] * 4] + 5] = 25
        //   2(L3) +(L3) 3(L3) *(L2) 4(L2) +(L1) 5(L1) =(L0) 25(L0)
        // L3: {2,+,3} = 5
        // L2: {5,*,4} = 20
        // L1: {20,+,5} = 25
        // Parent: 25 = 25 -> green
        tests.Add(new TestSetup("BRACKETS3", "Three levels: [[[2+3]*4]+5]=25 (green)", "25=25, green",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "3",  null, 3),
            new BallPlacement(3, 0, "*",  null, 2),
            new BallPlacement(4, 0, "4",  null, 2),
            new BallPlacement(5, 0, "+",  null, 1),
            new BallPlacement(6, 0, "5",  null, 1),
            new BallPlacement(7, 0, "=",  null, 0),
            new BallPlacement(8, 0, "25", null, 0)));

        // Inner group has a dangling operator -> collapse fails -> parent blue.
        //   2(L3) +(L3) *(L1) 4(L1) =(L0) 8(L0)
        // L3: {2, +} -> dangling + -> null
        // L1: {null, *, 4} -> can't evaluate -> null
        // Parent: null = 8 -> blue
        tests.Add(new TestSetup("BRACKETS3", "Broken inner: [[2+]*4]=8 (blue)", "inner null, blue",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "*",  null, 1),
            new BallPlacement(3, 0, "4",  null, 1),
            new BallPlacement(4, 0, "=",  null, 0),
            new BallPlacement(5, 0, "8",  null, 0)));

        // Variable inside a nested bracket:
        //   [[x + 2 = 5] * 3] = 15
        //   x(L3) +(L3) 2(L3) =(L3) 5(L3) *(L1) 3(L1) =(L0) 15(L0)
        // L3: {x, +, 2, =, 5} -> x = 3, RHS = 5
        // L1: {5, *, 3} = 15
        // Parent: 15 = 15 -> green
        tests.Add(new TestSetup("BRACKETS3", "Nested with var: [[x+2=5]*3]=15 (green)", "x=3, 5*3=15",
            new BallPlacement(0, 0, "x",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "2",  null, 3),
            new BallPlacement(3, 0, "=",  null, 3),
            new BallPlacement(4, 0, "5",  null, 3),
            new BallPlacement(5, 0, "*",  null, 1),
            new BallPlacement(6, 0, "3",  null, 1),
            new BallPlacement(7, 0, "=",  null, 0),
            new BallPlacement(8, 0, "15", null, 0)));

        // A level-1 cell breaking a level-3 chain:
        //   3(L3) +(L3) 4(L1) 5(L3) ... the L3 cells on either side of the L1
        //   cell form separate L3 groups.
        //   Simpler:  2(L3) +(L3) 3(L1) 4(L3) =(L0) ...we want a test where
        //   L3 groups split cleanly. Use: [2](L3) + (L1) [3](L3) = 5
        //   Level 3: {2} alone = 2, {3} alone = 3
        //   Level 1: {2, +, 3} = 5
        //   Parent: 5 = 5 -> green
        tests.Add(new TestSetup("BRACKETS3", "Split L3 groups: [2]+[3]=5 (green)", "2+3=5, green",
            new BallPlacement(0, 0, "2", null, 3),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 3),
            new BallPlacement(3, 0, "=", null, 0),
            new BallPlacement(4, 0, "5", null, 0)));

        // Wrong answer with the split-groups layout.
        tests.Add(new TestSetup("BRACKETS3", "Split L3 groups, wrong answer (red)", "2+3=6, red",
            new BallPlacement(0, 0, "2", null, 3),
            new BallPlacement(1, 0, "+", null, 1),
            new BallPlacement(2, 0, "3", null, 3),
            new BallPlacement(3, 0, "=", null, 0),
            new BallPlacement(4, 0, "6", null, 0)));

        // Level 3 group alone with a variable that doesn't resolve -> null.
        //   [x + 2] * 3 = 15
        //   L3: {x, +, 2} -> x unresolved -> null
        //   Parent: null * 3 = 15 -> blue
        tests.Add(new TestSetup("BRACKETS3", "L3 var unresolved: [x+2]*3=15 (blue)", "x null, blue",
            new BallPlacement(0, 0, "x", null, 3),
            new BallPlacement(1, 0, "+", null, 3),
            new BallPlacement(2, 0, "2", null, 3),
            new BallPlacement(3, 0, "*", null, 1),
            new BallPlacement(4, 0, "3", null, 1),
            new BallPlacement(5, 0, "=", null, 0),
            new BallPlacement(6, 0, "15", null, 0)));

        // Level 3 group with a variable that resolves elsewhere.
        // Row A: [x + 2] * 3 = 15   (bracket level 3)
        // Row B: x = 3             (no brackets)
        // L3 in row A: {x, +, 2} -> x resolves (from row B) = 3, expression = 5
        // Parent row A: 5 * 3 = 15 -> green
        // Row B: 3 = 3 -> green
        tests.Add(new TestSetup("BRACKETS3", "L3 var resolved elsewhere (green)", "x=3 from row B, both green",
            new BallPlacement(0, 0, "x",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "2",  null, 3),
            new BallPlacement(3, 0, "*",  null, 1),
            new BallPlacement(4, 0, "3",  null, 1),
            new BallPlacement(5, 0, "=",  null, 0),
            new BallPlacement(6, 0, "15", null, 0),
            // Separate row B below, defines x = 3
            new BallPlacement(0, 2, "x", null, 0),
            new BallPlacement(1, 2, "=", null, 0),
            new BallPlacement(2, 2, "3", null, 0)));

        // Nested with wrong outer answer:
        //   [[2+3]*4] = 21
        // L3: 5, L1: 20, parent: 20 = 21 -> red
        tests.Add(new TestSetup("BRACKETS3", "Nested wrong outer: [[2+3]*4]=21 (red)", "20=21, red",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "3",  null, 3),
            new BallPlacement(3, 0, "*",  null, 1),
            new BallPlacement(4, 0, "4",  null, 1),
            new BallPlacement(5, 0, "=",  null, 0),
            new BallPlacement(6, 0, "21", null, 0)));

        // Three-level nested, wrong outer answer:
        //   [[[2+3]*4]+5] = 24
        // L3: 5, L2: 20, L1: 25, parent 25=24 -> red
        tests.Add(new TestSetup("BRACKETS3", "Three levels wrong: [[[2+3]*4]+5]=24 (red)", "25=24, red",
            new BallPlacement(0, 0, "2",  null, 3),
            new BallPlacement(1, 0, "+",  null, 3),
            new BallPlacement(2, 0, "3",  null, 3),
            new BallPlacement(3, 0, "*",  null, 2),
            new BallPlacement(4, 0, "4",  null, 2),
            new BallPlacement(5, 0, "+",  null, 1),
            new BallPlacement(6, 0, "5",  null, 1),
            new BallPlacement(7, 0, "=",  null, 0),
            new BallPlacement(8, 0, "24", null, 0)));

        // ---------- FUNCTIONS (new cases) ----------
        tests.Add(new TestSetup("FUNCTIONS", "sin sees two numbers → red", "sin red",
            Row("2", "sin", "3", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "sin sees two with bracket → red", "sin red",
            Row("2", "sin", "(", "8", "+", "2", ")", "=")));
        tests.Add(new TestSetup("FUNCTIONS", "sin with one bracket group → ok", "sin(10)",
            Row("sin", "(", "8", "+", "2", ")", "=")));



                    // ---------- MACHINES ----------
 

        tests.Add(new TestSetup("MACHINES", "Docking And Return Station", "right and left side",
    new BallPlacement(2, 0, "pull"),
    new BallPlacement(20, 0, "pull"),
    new BallPlacement(2, 1, "in", DirectionalOperator.Facing.North),
    new BallPlacement(20, 1, "in", DirectionalOperator.Facing.North),
    new BallPlacement(2, 2, "off"),
    new BallPlacement(3, 2, "in", DirectionalOperator.Facing.East),
    new BallPlacement(4, 2, "push"),
    new BallPlacement(5, 2, "in", DirectionalOperator.Facing.East),
    new BallPlacement(6, 2, "off"),
    new BallPlacement(8, 2, "in", DirectionalOperator.Facing.West),
    new BallPlacement(9, 2, "push"),
    new BallPlacement(13, 2, "push"),
    new BallPlacement(14, 2, "in", DirectionalOperator.Facing.East),
    new BallPlacement(16, 2, "off"),
    new BallPlacement(17, 2, "in", DirectionalOperator.Facing.West),
    new BallPlacement(18, 2, "push"),
    new BallPlacement(19, 2, "in", DirectionalOperator.Facing.West),
    new BallPlacement(20, 2, "off"),
    new BallPlacement(6, 3, "lock"),
    new BallPlacement(16, 3, "lock"),
    new BallPlacement(2, 4, "in", DirectionalOperator.Facing.South),
    new BallPlacement(5, 4, "push"),
    new BallPlacement(6, 4, "off"),
    new BallPlacement(16, 4, "off"),
    new BallPlacement(17, 4, "push"),
    new BallPlacement(20, 4, "in", DirectionalOperator.Facing.South),
    new BallPlacement(0, 5, "2"),
    new BallPlacement(1, 5, "in", DirectionalOperator.Facing.East),
    new BallPlacement(2, 5, "rocketpull"),
    new BallPlacement(5, 5, "in", DirectionalOperator.Facing.North),
    new BallPlacement(6, 5, "in", DirectionalOperator.Facing.North),
    new BallPlacement(7, 5, "stop"),
    new BallPlacement(15, 5, "stop"),
    new BallPlacement(16, 5, "in", DirectionalOperator.Facing.North),
    new BallPlacement(17, 5, "in", DirectionalOperator.Facing.North),
    new BallPlacement(20, 5, "rocketpuller"),
    new BallPlacement(21, 5, "in", DirectionalOperator.Facing.West),
    new BallPlacement(22, 5, "2"),
    new BallPlacement(2, 6, "in", DirectionalOperator.Facing.South),
    new BallPlacement(4, 6, "stop"),
    new BallPlacement(10, 6, "walk"),
    new BallPlacement(11, 6, "in", DirectionalOperator.Facing.East),
    new BallPlacement(18, 6, "stop"),
    new BallPlacement(20, 6, "in", DirectionalOperator.Facing.South),
    new BallPlacement(0, 7, "rocketpull"),
    new BallPlacement(1, 7, "in", DirectionalOperator.Facing.East),
    new BallPlacement(2, 7, "off"),
    new BallPlacement(6, 7, "rocketpull"),
    new BallPlacement(16, 7, "rocketpull"),
    new BallPlacement(20, 7, "off"),
    new BallPlacement(21, 7, "in", DirectionalOperator.Facing.West),
    new BallPlacement(22, 7, "rocketpull"),
    new BallPlacement(2, 8, "in", DirectionalOperator.Facing.North),
    new BallPlacement(4, 8, "stop"),
    new BallPlacement(5, 8, "in", DirectionalOperator.Facing.South),
    new BallPlacement(6, 8, "in", DirectionalOperator.Facing.South),
    new BallPlacement(7, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(8, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(9, 8, ""),
    new BallPlacement(10, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(11, 8, "push"),
    new BallPlacement(12, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(13, 8, ""),
    new BallPlacement(14, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(15, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(16, 8, "in", DirectionalOperator.Facing.South),
    new BallPlacement(17, 8, "in", DirectionalOperator.Facing.South),
    new BallPlacement(18, 8, "stop"),
    new BallPlacement(20, 8, "in", DirectionalOperator.Facing.North),
    new BallPlacement(0, 9, "2"),
    new BallPlacement(1, 9, "in", DirectionalOperator.Facing.East),
    new BallPlacement(2, 9, "pull"),
    new BallPlacement(5, 9, "deleter"),
    new BallPlacement(6, 9, "2"),
    new BallPlacement(7, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(8, 9, "copy", DirectionalOperator.Facing.South),
    new BallPlacement(9, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(11, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(13, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(14, 9, "copy", DirectionalOperator.Facing.South),
    new BallPlacement(15, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(16, 9, "2"),
    new BallPlacement(17, 9, "deleter"),
    new BallPlacement(20, 9, "pull"),
    new BallPlacement(21, 9, "in", DirectionalOperator.Facing.West),
    new BallPlacement(22, 9, "2"),
    new BallPlacement(2, 10, "in", DirectionalOperator.Facing.North),
    new BallPlacement(7, 10, "rocket"),
    new BallPlacement(8, 10, "in", DirectionalOperator.Facing.East),
    new BallPlacement(9, 10, "create"),
    new BallPlacement(10, 10, "in", DirectionalOperator.Facing.West),
    new BallPlacement(11, 10, "on"),
    new BallPlacement(12, 10, "in", DirectionalOperator.Facing.East),
    new BallPlacement(13, 10, "create"),
    new BallPlacement(14, 10, "in", DirectionalOperator.Facing.West),
    new BallPlacement(15, 10, "rocket"),
    new BallPlacement(20, 10, "in", DirectionalOperator.Facing.North),
    new BallPlacement(7, 11, "in", DirectionalOperator.Facing.South),
    new BallPlacement(11, 11, "off"),
    new BallPlacement(15, 11, "in", DirectionalOperator.Facing.South),
    new BallPlacement(2, 12, "off"),
    new BallPlacement(3, 12, "in", DirectionalOperator.Facing.East),
    new BallPlacement(4, 12, "pull"),
    new BallPlacement(5, 12, "in", DirectionalOperator.Facing.East),
    new BallPlacement(7, 12, "off"),
    new BallPlacement(8, 12, "in", DirectionalOperator.Facing.West),
    new BallPlacement(9, 12, "pull"),
    new BallPlacement(10, 12, "in", DirectionalOperator.Facing.West),
    new BallPlacement(11, 12, "on"),
    new BallPlacement(12, 12, "in", DirectionalOperator.Facing.East),
    new BallPlacement(13, 12, "pull"),
    new BallPlacement(14, 12, "in", DirectionalOperator.Facing.East),
    new BallPlacement(15, 12, "off"),
    new BallPlacement(17, 12, "in", DirectionalOperator.Facing.West),
    new BallPlacement(18, 12, "pull"),
    new BallPlacement(19, 12, "in", DirectionalOperator.Facing.West),
    new BallPlacement(20, 12, "off"),
    new BallPlacement(2, 13, "in", DirectionalOperator.Facing.South),
    new BallPlacement(4, 13, "in", DirectionalOperator.Facing.South),
    new BallPlacement(11, 13, "off"),
    new BallPlacement(18, 13, "in", DirectionalOperator.Facing.South),
    new BallPlacement(20, 13, "in", DirectionalOperator.Facing.South),
    new BallPlacement(2, 14, "pull"),
    new BallPlacement(4, 14, "2"),
    new BallPlacement(18, 14, "2"),
    new BallPlacement(20, 14, "pull")));


           
                tests.Add(new TestSetup("MACHINES", "Docking And Return Station", "flat train",
    new BallPlacement(5, 0, "push"),
    new BallPlacement(6, 0, "off"),
    new BallPlacement(28, 0, "off"),
    new BallPlacement(29, 0, "push"),
    new BallPlacement(5, 1, "in", DirectionalOperator.Facing.North),
    new BallPlacement(6, 1, "in", DirectionalOperator.Facing.North),
    new BallPlacement(11, 1, "stop"),
    new BallPlacement(23, 1, "stop"),
    new BallPlacement(28, 1, "in", DirectionalOperator.Facing.North),
    new BallPlacement(29, 1, "in", DirectionalOperator.Facing.North),
    new BallPlacement(4, 2, "stop"),
    new BallPlacement(15, 2, "walk"),
    new BallPlacement(16, 2, "lock"),
    new BallPlacement(17, 2, "on"),
    new BallPlacement(18, 2, "lock"),
    new BallPlacement(19, 2, "walk"),
    new BallPlacement(30, 2, "stop"),
    new BallPlacement(0, 3, "rocketpull"),
    new BallPlacement(1, 3, "in", DirectionalOperator.Facing.East),
    new BallPlacement(2, 3, "off"),
    new BallPlacement(6, 3, "rocketpull"),
    new BallPlacement(28, 3, "rocketpull"),
    new BallPlacement(32, 3, "off"),
    new BallPlacement(33, 3, "in", DirectionalOperator.Facing.West),
    new BallPlacement(34, 3, "rocketpull"),
    new BallPlacement(2, 4, "in", DirectionalOperator.Facing.North),
    new BallPlacement(5, 4, "in", DirectionalOperator.Facing.South),
    new BallPlacement(6, 4, "in", DirectionalOperator.Facing.South),
    new BallPlacement(10, 4, "stop"),
    new BallPlacement(11, 4, "in", DirectionalOperator.Facing.East),
    new BallPlacement(12, 4, "in", DirectionalOperator.Facing.East),
    new BallPlacement(13, 4, ""),
    new BallPlacement(14, 4, "in", DirectionalOperator.Facing.West),
    new BallPlacement(15, 4, "push"),
    new BallPlacement(19, 4, "push"),
    new BallPlacement(20, 4, "in", DirectionalOperator.Facing.East),
    new BallPlacement(21, 4, ""),
    new BallPlacement(22, 4, "in", DirectionalOperator.Facing.West),
    new BallPlacement(23, 4, "in", DirectionalOperator.Facing.West),
    new BallPlacement(24, 4, "stop"),
    new BallPlacement(28, 4, "in", DirectionalOperator.Facing.South),
    new BallPlacement(29, 4, "in", DirectionalOperator.Facing.South),
    new BallPlacement(32, 4, "in", DirectionalOperator.Facing.North),
    new BallPlacement(0, 5, "2"),
    new BallPlacement(1, 5, "in", DirectionalOperator.Facing.East),
    new BallPlacement(2, 5, "pull"),
    new BallPlacement(5, 5, "deleter"),
    new BallPlacement(6, 5, "2"),
    new BallPlacement(11, 5, "in", DirectionalOperator.Facing.South),
    new BallPlacement(12, 5, "copy", DirectionalOperator.Facing.South),
    new BallPlacement(13, 5, "in", DirectionalOperator.Facing.South),
    new BallPlacement(15, 5, "in", DirectionalOperator.Facing.South),
    new BallPlacement(19, 5, "in", DirectionalOperator.Facing.South),
    new BallPlacement(21, 5, "in", DirectionalOperator.Facing.South),
    new BallPlacement(22, 5, "copy", DirectionalOperator.Facing.South),
    new BallPlacement(23, 5, "in", DirectionalOperator.Facing.South),
    new BallPlacement(28, 5, "2"),
    new BallPlacement(29, 5, "deleter"),
    new BallPlacement(32, 5, "pull"),
    new BallPlacement(33, 5, "in", DirectionalOperator.Facing.West),
    new BallPlacement(34, 5, "2"),
    new BallPlacement(2, 6, "in", DirectionalOperator.Facing.North),
    new BallPlacement(11, 6, "rocket"),
    new BallPlacement(12, 6, "in", DirectionalOperator.Facing.East),
    new BallPlacement(13, 6, "create"),
    new BallPlacement(14, 6, "in", DirectionalOperator.Facing.West),
    new BallPlacement(15, 6, "on"),
    new BallPlacement(19, 6, "on"),
    new BallPlacement(20, 6, "in", DirectionalOperator.Facing.East),
    new BallPlacement(21, 6, "create"),
    new BallPlacement(22, 6, "in", DirectionalOperator.Facing.West),
    new BallPlacement(23, 6, "rocket"),
    new BallPlacement(32, 6, "in", DirectionalOperator.Facing.North),
    new BallPlacement(11, 7, "in", DirectionalOperator.Facing.South),
    new BallPlacement(15, 7, "off"),
    new BallPlacement(19, 7, "off"),
    new BallPlacement(23, 7, "in", DirectionalOperator.Facing.South),
    new BallPlacement(2, 8, "off"),
    new BallPlacement(3, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(4, 8, "rocketpull"),
    new BallPlacement(5, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(11, 8, "off"),
    new BallPlacement(12, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(13, 8, "rocketpull"),
    new BallPlacement(14, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(15, 8, "on"),
    new BallPlacement(19, 8, "on"),
    new BallPlacement(20, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(21, 8, "rocketpull"),
    new BallPlacement(22, 8, "in", DirectionalOperator.Facing.East),
    new BallPlacement(23, 8, "off"),
    new BallPlacement(29, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(30, 8, "rocketpull"),
    new BallPlacement(31, 8, "in", DirectionalOperator.Facing.West),
    new BallPlacement(32, 8, "off"),
    new BallPlacement(2, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(4, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(15, 9, "off"),
    new BallPlacement(19, 9, "off"),
    new BallPlacement(30, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(32, 9, "in", DirectionalOperator.Facing.South),
    new BallPlacement(2, 10, "pull"),
    new BallPlacement(4, 10, "2"),
    new BallPlacement(30, 10, "2"),
    new BallPlacement(32, 10, "pull")));


        return tests;
    }

    // Row helper: places items left-to-right on cell row y = 0.
    // Directional operators get a default West facing (flat side toward the
    // previous ball) unless the caller overrides via BallPlacement.
    private static BallPlacement[] Row(params string[] contents)
    {
        int equalsIndex = Array.LastIndexOf(contents, "=");
        bool hasEquals = equalsIndex >= 0;
        int totalCount = contents.Length + (hasEquals ? 1 : 0);
        var placements = new BallPlacement[totalCount];

        // Center on cell 0 using integer math. Mathf.RoundToInt uses
        // banker's rounding, which collapses -0.5 and 0.5 into the same
        // cell (0) and drops balls from even-length rows.
        int half = contents.Length / 2;

        for (int i = 0; i < contents.Length; i++)
        {
            string c = contents[i];
            DirectionalOperator.Facing? facing = null;
            if (DirectionalOperator.IsDirectionalOperatorText(c))
            {
                // '^' currently needs West to read "base^exponent" correctly;
                // '-' and '/' need East so Row("8","-","3") gives 8-3, not 3-8.
                facing = (c == "^")
                    ? DirectionalOperator.Facing.West
                    : DirectionalOperator.Facing.East;
            }

            placements[i] = new BallPlacement(i - half, 0, c, facing);
        }

        if (hasEquals)
            placements[contents.Length] = new BallPlacement(
                contents.Length - half, 0, "");

        return placements;
    }

    /// <summary>
    /// Like Row, but every placement gets the given bracket level.
    /// </summary>
    private static BallPlacement[] BracketRow(int bracketLevel, params string[] contents)
    {
        var placements = Row(contents);
        foreach (var p in placements) p.bracketLevel = bracketLevel;
        return placements;
    }

    /// <summary>
    /// Like Row, but only the contents at `bracketIndexes` get bracketed.
    /// </summary>
    private static BallPlacement[] RowWithBrackets(int bracketLevel, int[] bracketIndexes, params string[] contents)
    {
        var placements = Row(contents);
        foreach (int i in bracketIndexes)
            if (i >= 0 && i < placements.Length)
                placements[i].bracketLevel = bracketLevel;
        return placements;
    }
}
