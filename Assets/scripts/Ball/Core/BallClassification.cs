/// <summary>
/// Gameplay-facing semantic categories for ball content.
/// These are deliberately independent of BallShape and game modes.
/// </summary>
public enum BallCategory
{
    Unknown,
    Numbers,
    MathOperators,
    MathFunctions,
    AlgebraicLetters,
    Text,
    SquareFunctionalBalls, // Legacy category values; use FunctionalBalls with a subcategory.
    TriangleFunctionalBalls, // Legacy category values; use FunctionalBalls with a subcategory.
    FunctionalBalls
}

/// <summary>
/// Gameplay subcategories. A subcategory belongs to the category returned
/// alongside it by BallClassification; enum values are not a mathematical
/// hierarchy and are intended for independent gameplay toggles.
/// </summary>
public enum BallSubcategory
{
    None,

    // Numbers
    WholeNumbers,
    NegativeIntegers,
    Fractions,
    Decimals,
    IrrationalNumbers,
    ImaginaryNumbers,

    // Math operators
    ArithmeticOperators,
    PowerOperators,
    ComparisonOperators,
    OtherOperators,

    // Math functions
    TrigonometricFunctions,
    InverseTrigonometricFunctions,
    LogarithmicFunctions,
    RootFunctions,
    OtherFunctions,

    // Algebra
    SingleLetters,

    // Text
    Words,
    OtherText,

    // Square functional balls
    CreateDelete,
    Movement,
    StateControl,
    OtherSquareFunctions,

    // Triangle functional balls
    InputOutput,
    Copy,
    Direction,
    OtherTriangleFunctions
}

public struct BallClassification
{
    public BallCategory Category { get; }
    public BallSubcategory Subcategory { get; }

    public BallClassification(BallCategory category, BallSubcategory subcategory)
    {
        Category = category;
        Subcategory = subcategory;
    }

    public override string ToString() => $"{Category}/{Subcategory}";
}
