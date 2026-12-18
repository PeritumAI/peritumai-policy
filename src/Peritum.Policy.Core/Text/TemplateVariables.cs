namespace Peritum.Policy.Core.Text;

public static class TemplateVariables
{
    public static (IReadOnlyList<string> Names, IReadOnlyList<string> Errors) Scan(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return ([], []);

        var names = new List<string>();
        var errors = new List<string>();
        var index = 0;
        while (index < text.Length)
        {
            var open = text.IndexOf("{{", index, StringComparison.Ordinal);
            if (open < 0)
                break;

            var close = text.IndexOf("}}", open + 2, StringComparison.Ordinal);
            if (close < 0)
            {
                errors.Add("Unclosed '{{'.");
                break;
            }

            var inner = text[(open + 2)..close].Trim();
            if (!IsName(inner))
                errors.Add($"Variable '{{{{{inner}}}}}' is not a registry name.");
            else if (!names.Contains(inner, StringComparer.Ordinal))
                names.Add(inner);

            index = close + 2;
        }

        return (names, errors);
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;

        var count = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }

        return count;
    }

    private static bool IsName(string value)
    {
        if (value.Length == 0)
            return false;
        if (!IsStart(value[0]))
            return false;
        foreach (var ch in value)
        {
            if (!IsStart(ch) && !char.IsDigit(ch))
                return false;
        }

        return true;
    }

    private static bool IsStart(char ch) => char.IsLetter(ch) || ch is '_' or '.';
}
