/// <summary>
/// Resolves how content is interpreted in the active mode.
/// Mathematical recognition happens first. Only when functional balls are
/// enabled is the functional-token registry queried. When they are disabled,
/// unrecognized non-mathematical content becomes ordinary text immediately.
/// </summary>
public static class BallInterpreter
{
    public static BallClassification Interpret(string content, BallAvailabilityProfile profile)
    {
        BallClassification math = BallClassifier.ClassifyMath(content);
        if (math.Category != BallCategory.Unknown)
            return math;

        // Important: do not query BallShapes / FunctionalBallRegistry before
        // this gate. In Play, e.g. "push", "in" and "out" are plain text.
        if (profile != null && !profile.AreFunctionalBallsEnabled)
            return BallClassifier.ClassifyText(content);

        if (FunctionalBallRegistry.TryClassify(content, out BallClassification functional))
            return functional;

        return BallClassifier.ClassifyText(content);
    }
}

/// <summary>
/// The functional-token registry. This is intentionally reached only after
/// BallInterpreter has checked the active mode's FunctionalBalls setting.
/// </summary>
public static class FunctionalBallRegistry
{
    public static bool TryClassify(string content, out BallClassification classification)
    {
        string token = BallShapes.Normalize(content);

        if (BallShapes.IsSquareContent(token))
        {
            BallSubcategory subcategory = token switch
            {
                "create" or "delete" or "deleter" => BallSubcategory.CreateDelete,
                "push" or "pull" or "puller" or "rocket" or "rocketpush" or
                "rocketpull" or "rocketpuller" or "walk" or "walker" => BallSubcategory.Movement,
                "on" or "off" or "immovable" or "stop" or "pause" or "lock" or "locker" => BallSubcategory.StateControl,
                _ => BallSubcategory.OtherSquareFunctions
            };
            classification = new BallClassification(BallCategory.FunctionalBalls, subcategory);
            return true;
        }

        // Math directional tokens and comparison operators have already been
        // classified by BallClassifier. The remaining triangles are functional.
        if (BallShapes.IsTriangleContent(token) && !DirectionalOperator.IsDirectionalOperatorText(token))
        {
            BallSubcategory subcategory = token switch
            {
                "in" or "input" or "out" or "output" => BallSubcategory.InputOutput,
                "copy" or "copyer" => BallSubcategory.Copy,
                "direction" => BallSubcategory.Direction,
                _ => BallSubcategory.OtherTriangleFunctions
            };
            classification = new BallClassification(BallCategory.FunctionalBalls, subcategory);
            return true;
        }

        classification = new BallClassification(BallCategory.Unknown, BallSubcategory.None);
        return false;
    }
}
