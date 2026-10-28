using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Display-only conversion. The input, saved draft and network payload stay Unicode.
public sealed class ChatEmojiTextRenderer
{
    private readonly Dictionary<string, int> indices = new Dictionary<string, int>();
    public void Add(string emoji, int index)
    {
        indices[emoji] = index;
        indices[emoji.Replace("\ufe0f", "")] = index;
    }

    public string Format(string text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length;)
        {
            // Keep existing TMP markup intact, including already-converted sprites.
            if (text[i] == '<')
            {
                int close = text.IndexOf('>', i);
                if (close >= 0) { result.Append(text, i, close - i + 1); i = close + 1; continue; }
            }
            int end = ChatEmojiEditing.NextElementEnd(text, i);
            string element = text.Substring(i, end - i);
            if (indices.TryGetValue(element, out int index))
                result.Append("<sprite index=").Append(index.ToString(CultureInfo.InvariantCulture)).Append(" tint=0>");
            else result.Append(element);
            i = end;
        }
        return result.ToString();
    }
}
