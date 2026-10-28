using System;

public static class EmojiEditingTests
{
    public static void Main()
    {
        RtlAndInputTests.Run();
        string[] elements = { "😀", "👍🏽", "🇮🇷", "👨‍👩‍👧‍👦", "❤️", "1️⃣", "👩🏽‍💻", "بَ", "\r\n" };
        foreach (string element in elements)
        {
            string text = "سلام " + element;
            int start = ChatEmojiEditing.PreviousElementStart(text, text.Length);
            if (text.Substring(start) != element) throw new Exception("Split text element: " + element);
            if (ChatEmojiEditing.PreviousElementStart(element, element.Length) != 0)
                throw new Exception("Failed standalone element: " + element);
        }
        string flags = "🇮🇷🇹🇷";
        if (flags.Substring(ChatEmojiEditing.PreviousElementStart(flags, flags.Length)) != "🇹🇷")
            throw new Exception("Deleted more than one flag");
        if (ChatEmojiEditing.PreviousElementStart("", 0) != 0) throw new Exception("Empty input");
        if (ChatEmojiEditing.PreviousElementStart("abc", 2) != 1) throw new Exception("Middle caret");
        var renderer = new ChatEmojiTextRenderer();
        renderer.Add("😂", 0); renderer.Add("❤️", 1); renderer.Add("👍", 2);
        string source = "سلام 😂❤️";
        Check(renderer.Format(source), "سلام <sprite index=0 tint=0><sprite index=1 tint=0>");
        Check(source, "سلام 😂❤️");
        Check(renderer.Format("❤"), "<sprite index=1 tint=0>");
        Check(renderer.Format("👍🏽"), "👍🏽"); // Unknown full sequences must not be partly replaced.
        Check(renderer.Format("👨‍👩‍👧‍👦 🇮🇷"), "👨‍👩‍👧‍👦 🇮🇷");
        Check(renderer.Format("<b>😂</b>"), "<b><sprite index=0 tint=0></b>");
        Check(renderer.Format(renderer.Format(source)), renderer.Format(source));
        Check(renderer.Format("سَلام. 123"), "سَلام. 123");
        var now = new DateTime(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc);
        if (QuickChatAccessPolicy.IsActive(true, false, "", now)) throw new Exception("Unowned paid pack unlocked");
        if (QuickChatAccessPolicy.IsActive(true, false, now.ToString("O"), now)) throw new Exception("Expiry boundary unlocked");
        if (QuickChatAccessPolicy.IsActive(true, false, now.AddSeconds(-1).ToString("O"), now)) throw new Exception("Expired pack unlocked");
        if (!QuickChatAccessPolicy.IsActive(true, false, now.AddSeconds(1).ToString("O"), now)) throw new Exception("Valid purchase locked");
        if (!QuickChatAccessPolicy.IsActive(true, true, "", now)) throw new Exception("Gameplay golden entitlement changed");
        if (!QuickChatAccessPolicy.IsActive(false, false, "", now)) throw new Exception("Existing free gameplay pack changed");
        if (QuickChatAccessPolicy.IsActive(true, false, "broken-date", now)) throw new Exception("Invalid expiry unlocked");
        if (!QuickChatAccessPolicy.IsActive(true, false, "2026-10-28T15:31:00+03:30", now)) throw new Exception("Expiry offset mishandled");
        if (QuickChatAccessPolicy.IsActive(true, false, "2026-10-28T15:30:00+03:30", now)) throw new Exception("Offset expiry boundary unlocked");
        if (!QuickChatAccessPolicy.IsActive(true, false, "2026-10-28T12:01:00", now)) throw new Exception("Unspecified server UTC mishandled");
        foreach (int id in new[] { 2000, 2011, 2012, 2035, 2047 })
        {
            if (!ChatStickerMessage.TryParse(ChatStickerMessage.Create(id), out var parsed) || parsed != id)
                throw new Exception("Sticker payload failed round trip");
        }
        foreach (string invalid in new[] { "[STICKER]:-1", "[STICKER]:+2000", "[STICKER]:0", "[STICKER]:2000abc", "[STICKER]:2000\n", "[STICKER]:999999999999", "[STICKER]:placeholder" })
            if (ChatStickerMessage.TryParse(invalid, out _)) throw new Exception("Invalid paid-sticker payload accepted");
        if (!ChatStickerMessage.IsSticker(ChatStickerMessage.LegacyPlaceholder)) throw new Exception("Historical placeholder cannot be read");
        float[] tops = { 0, 600, 1200 };
        if (ChatKeyboardScrollMath.SectionAt(0, tops) != 0) throw new Exception("Initial section");
        if (ChatKeyboardScrollMath.SectionAt(599, tops) != 0) throw new Exception("Previous section boundary");
        if (ChatKeyboardScrollMath.SectionAt(600, tops) != 1) throw new Exception("Exact section boundary");
        if (ChatKeyboardScrollMath.SectionAt(2000, tops) != 2) throw new Exception("Last section selection");
        if (ChatKeyboardScrollMath.SectionAt(-20, tops) != 0) throw new Exception("Elastic top selection");
        if (ChatKeyboardScrollMath.ClampOffset(-20, 1000, 400) != 0) throw new Exception("Elastic top clamp");
        if (ChatKeyboardScrollMath.ClampOffset(100, 200, 400) != 0) throw new Exception("Short content clamp");
        if (ChatKeyboardScrollMath.ClampOffset(900, 1000, 400) != 600) throw new Exception("Bottom clamp");
        if (ChatKeyboardScrollMath.ClampOffset(12.5f, 1000, 400) != 12.5f) throw new Exception("Fractional position");
        if (ChatKeyboardScrollMath.BottomPadding(400, 120) != 280) throw new Exception("Short final section padding");
        if (ChatKeyboardScrollMath.BottomPadding(400, 400) != 16) throw new Exception("Equal final section padding");
        if (ChatKeyboardScrollMath.BottomPadding(400, 500) != 16) throw new Exception("Tall final section padding");
        float shortLastContent = 600 + 120 + ChatKeyboardScrollMath.BottomPadding(400, 120);
        if (ChatKeyboardScrollMath.ClampOffset(600, shortLastContent, 400) != 600) throw new Exception("Cannot reach final section heading");
        Console.WriteLine("PASS: 65 emoji, sticker access/expiry and continuous-section navigation cases");
    }
    private static void Check(string actual, string expected)
    { if (actual != expected) throw new Exception("Unexpected rendering: " + actual); }
}
