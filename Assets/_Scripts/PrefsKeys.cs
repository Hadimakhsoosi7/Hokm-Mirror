/// <summary>
/// PlayerPrefs keys shared by more than one call site. The values are stored on players' devices:
/// never change an existing value, or saved settings and progress are lost.
/// The active table mode key lives in Hokm.HokmMatchConfig.ActiveModePrefKey.
/// </summary>
public static class PrefsKeys
{
    public const string LastActiveTime = "LastActiveTime";
    public const string LastSessionIdHash = "LastSessionIdHash";
    public const string TermsAccepted = "TermsAccepted";
    public const string InstallDate = "InstallDate";

    public const string MusicSetting = "MusicSetting";
    public const string SfxSetting = "SFXSetting";

    public const string HasCompletedFirstGame = "HasCompletedFirstGame";
    public const string IsFirstMatchEverPlayed = "IsFirstMatchEverPlayed";
    public const string HasShownFirstAvatar = "HasShownFirstAvatar_Simple";

    public const string ChatRecentEmoji = "ChatRecentEmoji";
    public const string ChatUnreadSenders = "Chat_UnreadSenders";
    public const string ChatNotifProcessedCount = "Chat_NotifProcessedCount";

    /// <summary>Followed by the inbox message id.</summary>
    public const string InboxMessageReadPrefix = "MsgRead_";
}
