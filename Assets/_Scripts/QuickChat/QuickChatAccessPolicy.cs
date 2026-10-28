using System;
using System.Globalization;

public static class QuickChatAccessPolicy
{
    public static bool TryExpiry(string value, out DateTime expiryUtc)
    {
        if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out expiryUtc))
            return false;
        expiryUtc = expiryUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(expiryUtc, DateTimeKind.Utc) : expiryUtc.ToUniversalTime();
        return true;
    }
    public static bool IsActive(bool paid, bool golden, string expiry, DateTime nowUtc)
        => !paid || golden || (TryExpiry(expiry, out var until) && until > nowUtc);
}
