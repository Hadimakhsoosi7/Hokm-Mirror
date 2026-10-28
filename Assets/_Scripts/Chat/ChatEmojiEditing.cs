using System;
using System.Globalization;

public static class ChatEmojiEditing
{
    // Unity's legacy StringInfo can split ZWJ families, skin tones and flags.
    public static int PreviousElementStart(string text, int caret)
    {
        caret = Math.Max(0, Math.Min(caret, text.Length));
        int position = 0;
        while (position < caret)
        {
            int start = position;
            position = NextElementEnd(text, position);
            if (position >= caret) return start;
        }
        return caret;
    }

    public static int NextElementEnd(string text, int position)
    {
        if (position >= text.Length) return text.Length;
        int first = Read(text, ref position);
        if (first == '\r' && position < text.Length && text[position] == '\n') position++;
        if (IsRegional(first) && position < text.Length)
        {
            int next = position;
            if (IsRegional(Read(text, ref next))) position = next;
        }
        while (position < text.Length)
        {
            int next = position;
            int code = Read(text, ref next);
            var category = CharUnicodeInfo.GetUnicodeCategory(text, position);
            if (category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark ||
                category == UnicodeCategory.EnclosingMark || (code >= 0x1f3fb && code <= 0x1f3ff) ||
                (code >= 0xe0020 && code <= 0xe007f))
            { position = next; continue; }
            if (code == 0x200d && next < text.Length)
            { Read(text, ref next); position = next; continue; }
            break;
        }
        return position;
    }

    private static bool IsRegional(int code) => code >= 0x1f1e6 && code <= 0x1f1ff;
    private static int Read(string text, ref int position)
    {
        int code = text[position++];
        if (char.IsHighSurrogate((char)code) && position < text.Length && char.IsLowSurrogate(text[position]))
            code = char.ConvertToUtf32((char)code, text[position++]);
        return code;
    }
}
