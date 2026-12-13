public class EntityCode
{
    private const long DayMs = 86400000L;
    private const long TehranOffsetMs = 210L * 60000;

    private long UnixMs(long utcTicks)
    {
        return (utcTicks - 621355968000000000L) / TimeSpan.TicksPerMillisecond;
    }

    private JObject Load(User user)
    {
        return JObject.Parse(user.ServerFlexData["DailyWinStreak"].asStringDef("{}"));
    }

    // Called only under the settlement account lock. A retry retains the original win date.
    public void RecordWin(User user, long utcTicks)
    {
        long day = (UnixMs(utcTicks) + TehranOffsetMs) / DayMs;
        var saved = Load(user);
        long last = (long?)saved["Day"] ?? -1;
        if (day <= last) return;
        int count = day == last + 1 ? ((int?)saved["Count"] ?? 0) + 1 : 1;
        user.ServerFlexData["DailyWinStreak"].asString = new JObject {
            {"Day", day}, {"Count", count}
        }.ToString(Newtonsoft.Json.Formatting.None);
    }

    public JObject ReadState(User user)
    {
        var saved = Load(user);
        long now = UnixMs(DateTime.UtcNow.Ticks);
        long today = (now + TehranOffsetMs) / DayMs;
        long last = (long?)saved["Day"] ?? -1;
        int count = (int?)saved["Count"] ?? 0;
        bool active = last == today || last == today - 1;
        return new JObject {
            {"Status", "Success"}, {"Count", active ? count : 0},
            {"WonToday", last == today}, {"HadStreak", count > 0},
            {"ServerUnixMs", now}, {"NextDayUnixMs", (today + 1) * DayMs - TehranOffsetMs},
            {"ExpiresUnixMs", count > 0 ? (last + 2) * DayMs - TehranOffsetMs : 0L}
        };
    }

    [RPC]
    public void GetState(RPCResponse response, User user, FlexData request)
    {
        response.Echo(ReadState(user));
    }
}
