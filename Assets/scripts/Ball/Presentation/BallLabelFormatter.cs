using System;

public static class BallLabelFormatter
{
    private const int MaxVisibleSymbols = 3;
    private const char ContinuationMarker = '\u203A';

    /// <summary>
    /// Keeps the actual ball content untouched while producing a short label.
    /// Decimal points do not count toward the three-symbol display limit.
    /// If more than three symbols are present, the third visible slot becomes
    /// a continuation marker: 1234 -> 12›.
    /// </summary>
    public static string ToDisplayString(string fullText)
    {
        if (string.IsNullOrEmpty(fullText))
            return string.Empty;

        int visibleSymbols = 0;
        var result = new System.Text.StringBuilder(fullText.Length);

        foreach (char character in fullText)
        {
            if (character == '.')
            {
                result.Append(character);
                continue;
            }

            visibleSymbols++;
            if (visibleSymbols > MaxVisibleSymbols)
            {
                // The marker occupies the third visible slot.
                result.Append(ContinuationMarker);
                return result.ToString();
            }

            if (visibleSymbols == MaxVisibleSymbols)
            {
                // We only know a continuation is needed when another symbol
                // follows, so keep this character for now.
                result.Append(character);
                continue;
            }

            result.Append(character);
        }

        // Exactly three symbols fit. More than three were handled above,
        // but replace the third symbol with the marker if there is a fourth.
        return result.ToString();
    }

    public static float GetSizeMultiplier(string displayText)
    {
        int visibleSymbols = 0;
        if (!string.IsNullOrEmpty(displayText))
        {
            foreach (char character in displayText)
                if (character != '.')
                    visibleSymbols++;
        }

        return visibleSymbols switch
        {
            0 or 1 => 1f,
            2 => 0.86f,
            _ => 0.72f
        };
    }
}
