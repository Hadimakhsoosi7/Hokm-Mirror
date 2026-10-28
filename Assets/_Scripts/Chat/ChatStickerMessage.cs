using System.Globalization;

public static class ChatStickerMessage
{
    public const string Prefix = "[STICKER]:";
    public const string LegacyPlaceholder = "[STICKER]:placeholder";
    public static bool TryParse(string body, out int id)
    {
        id = 0;
        return body != null && body.StartsWith(Prefix, System.StringComparison.Ordinal) &&
            body.Length > Prefix.Length && body.Length <= Prefix.Length + 9 &&
            int.TryParse(body.Substring(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
    }
    public static bool IsSticker(string body) => body == LegacyPlaceholder || TryParse(body, out _);
    public static string Create(int id) => Prefix + id.ToString(CultureInfo.InvariantCulture);
}
