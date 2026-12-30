using System.Globalization;

namespace OldBit.Spectron.Emulation.Devices.Keyboard;

/// <summary>
/// Parses text into a sequence of key presses and pauses.
/// </summary>
/// <remarks>
/// Every character is a key press, for example "10P" presses 1, 0 and P. The case of letters does not matter.
/// Symbols are pressed together with SYMBOL SHIFT. Braces contain either a pause in milliseconds, "{500}",
/// or named keys pressed together, "{ENTER}" or "{CAPS+5}". Braces starting with # are a comment, "{# Level 1}".
/// </remarks>
public static class KeySequenceParser
{
    /// <summary>
    /// Parses the text into steps.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="ignoreWhitespace">
    /// If true, spaces and new lines are only layout. Otherwise, they press SPACE and ENTER.
    /// </param>
    /// <exception cref="FormatException">The text contains something that is not a key or a pause.</exception>
    public static IReadOnlyList<KeySequenceStep> Parse(string text, bool ignoreWhitespace = false)
    {
        var steps = new List<KeySequenceStep>();

        text = text.ReplaceLineEndings("\n");

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (ignoreWhitespace && char.IsWhiteSpace(c))
            {
                continue;
            }

            if (IsComment(text, i))
            {
                var isLineStart = i == 0 || text[i - 1] == '\n';

                i = FindCommentEnd(text, i);

                // A comment on its own line should not press ENTER
                if (isLineStart && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                continue;
            }

            if (c == '{')
            {
                var end = text.IndexOf('}', i);

                if (end == -1)
                {
                    throw CreateError("Missing closing '}'", text, i);
                }

                steps.Add(ParseBraces(text, i, end));
                i = end;

                continue;
            }

            var keys = KeyMapper.FromChar(char.ToLowerInvariant(c)) ??
                       throw CreateError($"Character '{c}' cannot be typed on the Spectrum keyboard", text, i);

            steps.Add(new KeySequenceStep(keys));
        }

        return steps;
    }

    private static bool IsComment(string text, int position) =>
        text.AsSpan(position).StartsWith("{#", StringComparison.Ordinal);

    // Braces can be nested, so a part of the sequence can be commented out
    private static int FindCommentEnd(string text, int start)
    {
        var depth = 0;

        for (var i = start; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                depth++;
            }
            else if (text[i] == '}' && --depth == 0)
            {
                return i;
            }
        }

        throw CreateError("Missing closing '}' of the comment", text, start);
    }

    private static KeySequenceStep ParseBraces(string text, int start, int end)
    {
        var content = text[(start + 1)..end].Trim();

        if (int.TryParse(content, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds))
        {
            return new KeySequenceStep([], milliseconds);
        }

        try
        {
            return new KeySequenceStep(KeyMapper.ParseCombination(content));
        }
        catch (ArgumentException ex)
        {
            throw CreateError(ex.Message.TrimEnd('.'), text, start);
        }
    }

    private static FormatException CreateError(string message, string text, int position)
    {
        var before = text.AsSpan(0, position);
        var line = before.Count('\n') + 1;
        var column = position - before.LastIndexOf('\n');

        return new FormatException($"{message} (line {line}, column {column}).");
    }
}
