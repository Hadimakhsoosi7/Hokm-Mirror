public class EntityCode
{
    private static readonly object Gate = new object();
    private static readonly System.Collections.Generic.Dictionary<string, MatchReports> Reports =
        new System.Collections.Generic.Dictionary<string, MatchReports>();
    private static System.DateTime nextCleanup;
    private static readonly System.DateTime Epoch =
        new System.DateTime(1970, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);

    private sealed class MatchReports
    {
        public readonly System.DateTime Created = System.DateTime.UtcNow;
        public readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.Dictionary<int, float>> Scores =
            new System.Collections.Generic.Dictionary<int, System.Collections.Generic.Dictionary<int, float>>();
    }

    // Called only by the eligible session's runtime script, never by client RPC.
    public void ObserveFinish(TetraEngine.Runtime.GameSession session, TetraEngine.Runtime.SessionMember member)
    {
        if (session == null || string.IsNullOrEmpty(session.Id) || !IsHuman(member)) return;
        var scores = new System.Collections.Generic.Dictionary<int, float>();
        foreach (var team in session.Teams)
        {
            if (float.IsNaN(team.Score) || float.IsInfinity(team.Score) || team.Score < 0 || scores.ContainsKey(team.Id))
                return;
            scores.Add(team.Id, team.Score);
        }

        lock (Gate)
        {
            var now = System.DateTime.UtcNow;
            if (now >= nextCleanup)
            {
                var expired = new System.Collections.Generic.List<string>();
                foreach (var entry in Reports)
                    if (entry.Value.Created < now.AddHours(-2)) expired.Add(entry.Key);
                foreach (string key in expired) Reports.Remove(key);
                nextCleanup = now.AddMinutes(5);
            }

            MatchReports reports;
            if (!Reports.TryGetValue(session.Id, out reports))
            {
                reports = new MatchReports();
                Reports.Add(session.Id, reports);
            }
            if (!reports.Scores.ContainsKey(member.PlayerId))
                reports.Scores.Add(member.PlayerId, scores);
            TrySettle(session, reports);
        }
    }

    private static void TrySettle(TetraEngine.Runtime.GameSession session, MatchReports reports)
    {
        var humans = new System.Collections.Generic.List<TetraEngine.Runtime.SessionMember>();
        foreach (var member in session.Memebers)
            if (IsHuman(member)) humans.Add(member);
        if (session.Teams.Count != 4 || humans.Count < 2) return;

        System.Collections.Generic.Dictionary<int, float> result = null;
        foreach (var member in humans)
        {
            System.Collections.Generic.Dictionary<int, float> report;
            if (!reports.Scores.TryGetValue(member.PlayerId, out report) || report.Count != 4) return;
            if (result == null) result = report;
            else if (!SameScores(result, report)) return;
        }

        float highest = -1;
        foreach (float score in result.Values) highest = System.Math.Max(highest, score);
        int winningSeats = 0;
        foreach (float score in result.Values) if (score == highest) winningSeats++;
        if (winningSeats != 2 || highest <= 0) return;

        var winners = new System.Collections.Generic.List<User>();
        bool humanOpponent = false;
        foreach (var member in humans)
        {
            float score;
            if (!result.TryGetValue(member.TeamId, out score)) return;
            if (score == highest) winners.Add(member.User);
            else humanOpponent = true;
        }
        if (!humanOpponent || winners.Count == 0) return;

        Reports.Remove(session.Id);
        System.DateTime day = IranDay(System.DateTime.UtcNow);
        foreach (User winner in winners)
            Record(winner, day);
    }

    private static bool IsHuman(TetraEngine.Runtime.SessionMember member)
    {
        return member != null && !member.IsGiveup && member.User != null && !member.User.IsBot
            && !string.IsNullOrEmpty(member.User.Id);
    }

    private static bool SameScores(System.Collections.Generic.Dictionary<int, float> first,
        System.Collections.Generic.Dictionary<int, float> second)
    {
        foreach (var item in first)
        {
            float score;
            if (!second.TryGetValue(item.Key, out score) || item.Value != score) return false;
        }
        return true;
    }

    private static void Record(User user, System.DateTime day)
    {
        System.DateTime lastDay;
        int count;
        Read(user, out lastDay, out count);
        if (lastDay >= day) return;
        int updated = lastDay == day.AddDays(-1) ? (count == int.MaxValue ? count : count + 1) : 1;
        user.ServerFlexData["DailyWinStreak"]["State"].asString =
            day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "|" +
            updated.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    [RPC]
    public void GetState(RPCResponse response, User user, FlexData request)
    {
        var now = System.DateTime.UtcNow;
        var day = IranDay(now);
        System.DateTime lastDay;
        int count;
        lock (Gate) Read(user, out lastDay, out count);

        bool wonToday = lastDay == day;
        bool hadStreak = count > 0;
        long expires = hadStreak ? UnixMs(lastDay.AddDays(2).AddMinutes(-270)) : 0L;
        if (!wonToday && lastDay != day.AddDays(-1)) count = 0;
        response.Echo(new Newtonsoft.Json.Linq.JObject
        {
            { "Status", "Success" },
            { "Count", count },
            { "HadStreak", hadStreak },
            { "WonToday", wonToday },
            { "ServerUnixMs", UnixMs(now) },
            { "NextDayUnixMs", UnixMs(day.AddDays(1).AddMinutes(-270)) },
            { "ExpiresUnixMs", expires }
        });
    }

    private static void Read(User user, out System.DateTime day, out int count)
    {
        string[] fields = user.ServerFlexData["DailyWinStreak"]["State"].asStringDef("").Split('|');
        if (fields.Length != 2 || !System.DateTime.TryParseExact(fields[0], "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out day)
            || !int.TryParse(fields[1], out count) || count < 1)
        {
            day = System.DateTime.MinValue;
            count = 0;
        }
    }

    private static System.DateTime IranDay(System.DateTime utc) { return utc.AddMinutes(270).Date; }
    private static long UnixMs(System.DateTime value) { return (long)(value - Epoch).TotalMilliseconds; }
}
