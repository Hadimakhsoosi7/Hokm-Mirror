public class EntityCode
{
    // Script compiler is C# 5: keep this file free of newer syntax.
    private const int TopCount = 50;
    private const int UtcOffsetMinutes = 270;
    private const string BoardPrefix = "clan_weekly_";
    private const string CurrentType = "clan_weekly";
    private const string PreviousType = "previous_clan_weekly";

    // Same clock as the player weekly board: the week starts Saturday 00:00, UTC + 270 minutes.
    private string BoardId(System.DateTime utc, int weeks)
    {
        var local = utc.AddMinutes(UtcOffsetMinutes);
        int days = (7 + (local.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        return BoardPrefix + local.Date.AddDays(-days + 7 * weeks)
            .ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    // Pending applicants may have a clan reference, but only real members score.
    private Clan ActiveClan(User user)
    {
        var clan = user.Clan;
        if (clan == null || string.IsNullOrEmpty(clan.Id)) return null;
        return (int)clan.GetUserAccess(user) <= (int)ClanUserAccess.User ? clan : null;
    }

    private string ClanMetaData(Clan clan)
    {
        int emblem = 0;
        try
        {
            if (!string.IsNullOrEmpty(clan.Avatar))
                emblem = (int?)Newtonsoft.Json.Linq.JObject.Parse(clan.Avatar)["HokmEmblemIndex"] ?? 0;
        }
        catch { }

        return new Newtonsoft.Json.Linq.JObject {
            {"Name", clan.Name ?? ""}, {"UniqueId", clan.UniqueId ?? ""}, {"EmblemIndex", emblem}
        }.ToString(Newtonsoft.Json.Formatting.None);
    }

    // SERVER-ONLY: intentionally no [RPC]. Manager>Economy calls it after a match reward is
    // accepted and deduplicated, passing the same signed trophy change as the player boards.
    public void RecordMatchScore(User user, string sessionId, int trophyDelta)
    {
        if (trophyDelta <= 0 || string.IsNullOrEmpty(sessionId)) return;

        var clan = ActiveClan(user);
        if (clan == null) return;

        CustomLeaderboardManager.IncValue(
            BoardId(System.DateTime.UtcNow, 0), clan.Id, trophyDelta, ClanMetaData(clan));
    }

    [RPC]
    public async void Global(RPCResponse response, User user, FlexData request)
    {
        try
        {
            string type = request["Type"].asStringDef(CurrentType);
            if (type != CurrentType && type != PreviousType)
            {
                Error(response, "InvalidType");
                return;
            }

            var now = System.DateTime.UtcNow;
            string board = BoardId(now, type == PreviousType ? -1 : 0);
            var mine = ActiveClan(user);
            string myClanId = mine != null ? mine.Id : null;

            int page = System.Math.Max(1, System.Math.Min(request["Page"].asIntDef(1), int.MaxValue / 50));
            long total = 0;
            if (page == 1 && type == CurrentType)
            {
                try
                {
                    total = await TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance.GetEntriesCount(board);
                }
                catch (System.Exception error) { Debug.Log("Leaderboard count: " + error.Message); }
            }
            CustomLeaderboardManager.Get(board, leaderboard =>
            {
                try
                {
                    if (leaderboard == null)
                    {
                        response.Echo(Response(board, type, now, new Newtonsoft.Json.Linq.JArray(), null));
                        return;
                    }

                    leaderboard.GetPagination(page, TopCount, rows => OnTopList(response, leaderboard, board, type, now, page == 1 ? myClanId : null, rows, page, total));
                }
                catch (System.Exception ex)
                {
                    Fail(response, ex);
                }
            });
        }
        catch (System.Exception ex)
        {
            Fail(response, ex);
        }
    }

    private void OnTopList(
        RPCResponse response, CustomLeaderboard leaderboard, string board, string type, System.DateTime now,
        string myClanId, System.Collections.Generic.List<CustomLeaderboardRow> rows, int page, long total)
    {
        try
        {
            var resultRows = new Newtonsoft.Json.Linq.JArray();
            Newtonsoft.Json.Linq.JObject myRow = null;
            int rank = (page - 1) * TopCount + 1;
            int firstEngineRank = -1;

            if (rows != null) foreach (var row in rows)
            {
                if (rank > page * TopCount) break;
                if (firstEngineRank < 0) firstEngineRank = row.rank;

                var item = Row(row, rank++);
                resultRows.Add(item);
                if (row.entityId == myClanId) myRow = item;
            }

            // A clan outside the top list needs its own lookup. An empty board has no such clan.
            if (myClanId == null || myRow != null || firstEngineRank < 0)
            {
                response.Echo(Response(board, type, now, resultRows, myRow, total));
                return;
            }

            leaderboard.GetItem(myClanId, own =>
            {
                try
                {
                    var ownRow = own != null ? Row(own, own.rank - firstEngineRank + 1) : null;
                    response.Echo(Response(board, type, now, resultRows, ownRow, total));
                }
                catch (System.Exception ex)
                {
                    Fail(response, ex);
                }
            });
        }
        catch (System.Exception ex)
        {
            Fail(response, ex);
        }
    }

    private Newtonsoft.Json.Linq.JObject Row(CustomLeaderboardRow row, int rank)
    {
        Newtonsoft.Json.Linq.JObject meta;
        try { meta = Newtonsoft.Json.Linq.JObject.Parse(row.metaData ?? "{}"); }
        catch { meta = new Newtonsoft.Json.Linq.JObject(); }

        var clanInfo = new Newtonsoft.Json.Linq.JObject {
            {"ClanId", row.entityId}, {"UniqueId", meta["UniqueId"] ?? ""},
            {"Name", meta["Name"] ?? ""}, {"EmblemIndex", meta["EmblemIndex"] ?? 0}
        };

        return new Newtonsoft.Json.Linq.JObject {
            {"Rank", rank}, {"Delta", row.deltaRank},
            {"Score", System.Convert.ToInt32(row.score)}, {"ClanInfo", clanInfo}
        };
    }

    private Newtonsoft.Json.Linq.JObject Response(
        string board, string type, System.DateTime now,
        Newtonsoft.Json.Linq.JArray rows, Newtonsoft.Json.Linq.JObject myClan, long total = 0)
    {
        var startLocal = System.DateTime.ParseExact(board.Substring(BoardPrefix.Length),
            "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var result = new Newtonsoft.Json.Linq.JObject {
            {"Status", "Success"}, {"rows", rows}, {"Type", type}, {"LeaderboardId", board},
            {"UtcOffsetMinutes", UtcOffsetMinutes},
            {"ServerTimeUtc", now.ToString("o")},
            {"StartsAtUtc", startLocal.AddMinutes(-UtcOffsetMinutes).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")},
            {"EndsAtUtc", startLocal.AddDays(7).AddMinutes(-UtcOffsetMinutes).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")}
        };

        result["TotalRows"] = System.Math.Max(total, rows.Count);
        // Absent when the player has no active clan or their clan has no score this period.
        if (myClan != null) result["MyClan"] = myClan.DeepClone();
        return result;
    }

    private void Error(RPCResponse response, string code)
    {
        response.Echo(new Newtonsoft.Json.Linq.JObject {
            {"Status", "Error"}, {"Code", code}, {"rows", new Newtonsoft.Json.Linq.JArray()}
        });
    }

    private void Fail(RPCResponse response, System.Exception ex)
    {
        Debug.Log("ClanWeekly read failed: " + ex.Message);
        Error(response, "ClanWeeklyError");
    }
}