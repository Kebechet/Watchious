namespace Watchious.Essentials;

internal static class SpeechText
{
    /// <summary>
    /// Splits a text into parts of at most maxLength characters: after a sentence, so that the pause between two parts is
    /// where a reader makes one, else between two words, and within a word only when it is longer than that.
    /// </summary>
    public static List<string> Split(string text, int maxLength)
    {
        var parts = new List<string>();
        var start = 0;
        while (text.Length - start > maxLength)
        {
            var length = FindPartLength(text, start, maxLength);
            AddPart(parts, text.Substring(start, length));
            start += length;
        }

        AddPart(parts, text[start..]);
        return parts;
    }

    private static int FindPartLength(string text, int start, int maxLength)
    {
        var lengthToWordEnd = 0;
        for (var length = maxLength; length > 0; length--)
        {
            var last = text[start + length - 1];
            var isBeforeSpace = char.IsWhiteSpace(text[start + length]);
            // Chinese and Japanese have no space after a sentence.
            if (last is '\n' or '。' or '！' or '？' || (isBeforeSpace && last is '.' or '!' or '?' or '…'))
            {
                return length;
            }

            if (isBeforeSpace && lengthToWordEnd == 0)
            {
                lengthToWordEnd = length;
            }
        }

        if (lengthToWordEnd > 0)
        {
            return lengthToWordEnd;
        }

        var cutsPair = maxLength > 1 && char.IsHighSurrogate(text[start + maxLength - 1]);
        return cutsPair ? maxLength - 1 : maxLength;
    }

    private static void AddPart(List<string> parts, string part)
    {
        if (!string.IsNullOrWhiteSpace(part))
        {
            parts.Add(part.Trim());
        }
    }
}
