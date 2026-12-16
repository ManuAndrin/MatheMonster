using System.Text;

public static class BallLabelFormatter
{
    private const int MaxVisibleSymbols = 3;
    private const char ContinuationMarker = '\u203A';

    /// <summary>
    /// Keeps the actual ball content untouched while producing a short label.
    /// Decimal points do not count toward the three-symbol display limit.
    /// When more than three symbols exist, the third visible slot becomes ›.
    /// Examples: 1234 -> 12›, 9.98 -> 9.98, 123.45 -> 12›.
    /// </summary>
    public static string ToDisplayString(string fullText)
    {
        if (string.IsNullOrEmpty(fullText))
            return string.Empty;

        int visibleSymbols = 0;
        foreach (char character in fullText)
            if (character != '.')
                visibleSymbols++;

        if (visibleSymbols <= MaxVisibleSymbols)
            return fullText;

        var result = new StringBuilder(fullText.Length);
        visibleSymbols = 0;

        foreach (char character in fullText)
        {
            if (character == '.')
            {
                // Keep a decimal point only when it separates the first
                // two visible symbols (for example, 1.234 -> 1.2›).
                if (visibleSymbols < 2)
                    result.Append(character);
                continue;
            }

            visibleSymbols++;
            if (visibleSymbols > 2)
            {
                result.Append(ContinuationMarker);
                break;
            }

            result.Append(character);
        }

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
