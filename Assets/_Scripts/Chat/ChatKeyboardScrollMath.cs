using System;

public static class ChatKeyboardScrollMath
{
    public static float ClampOffset(float offset, float contentHeight, float viewportHeight)
        => Math.Max(0, Math.Min(offset, Math.Max(0, contentHeight - viewportHeight)));
    public static int BottomPadding(float viewportHeight, float lastSectionHeight)
        => Math.Max(16, (int)Math.Ceiling(viewportHeight - lastSectionHeight));
    public static int SectionAt(float offset, float[] tops)
    {
        int result = 0;
        for (int i = 1; i < tops.Length; i++) { if (tops[i] > offset) break; result = i; }
        return result;
    }
}
