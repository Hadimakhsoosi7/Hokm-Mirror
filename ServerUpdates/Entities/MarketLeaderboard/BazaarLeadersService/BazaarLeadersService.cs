public class EntityCode
{
    private object Gate(User user)
    {
        return string.Intern("Hokm.MarketLeaderboard." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    private string BoardId(System.DateTime utc, int weeks)
    {
        // Deliberately matches the existing leaderboard clock: UTC + 270 minutes.
        var local = utc.AddMinutes(270);
        int days = (7 + (local.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        return "market_weekly_" + local.Date.AddDays(-days + 7 * weeks).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    private bool Enabled(User user)
    {
        var settings = user.GetEntity("BazaarLeadersConfig", "MarketLeaderboard");
        return settings != null && settings["Enabled"].AsBool;
    }

    private Newtonsoft.Json.Linq.JObject Load(User user)
    {
        string json = user.ServerFlexData["MarketLeaderboard"]["StateJson"].asStringDef("");
        if (string.IsNullOrEmpty(json))
            return new Newtonsoft.Json.Linq.JObject {
                {"Version", 1}, {"Weeks", new Newtonsoft.Json.Linq.JObject()},
                {"Orders", new Newtonsoft.Json.Linq.JObject()}
            };
        var state = Newtonsoft.Json.Linq.JObject.Parse(json);
        if ((int?)state["Version"] != 1 || !(state["Weeks"] is Newtonsoft.Json.Linq.JObject) ||
            !(state["Orders"] is Newtonsoft.Json.Linq.JObject))
            throw new System.InvalidOperationException("InvalidMarketLeaderboardState");
        return state;
    }

    private void Save(User user, Newtonsoft.Json.Linq.JObject state)
    {
        string json = state.ToString(Newtonsoft.Json.Formatting.None);
        user.ServerFlexData["MarketLeaderboard"]["StateJson"].asString = json;
        var diff = new FlexData();
        diff["MarketLeaderboard"]["StateJson"].asString = json;
        user.CommitServerFlexData(diff);
    }

    private string OrderKey(Purchase purchase)
    {
        if (string.IsNullOrWhiteSpace(purchase.OrderId))
            throw new System.InvalidOperationException("MarketOrderIdMissing");
        using (var hash = System.Security.Cryptography.SHA256.Create())
        {
            var bytes = hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(purchase.OrderId));
            return System.BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }
    }

    // SERVER-ONLY: intentionally no [RPC]. The validated payment hook supplies the actual award.
    public void RecordPurchase(User user, Purchase purchase, int awardedCash)
    {
        if (!Enabled(user)) return;
        string product = purchase.ProductId;
        if (product != "gem1" && product != "gem2" && product != "gem3" &&
            product != "gem4" && product != "gem5" && product != "gem6") return;
        if (awardedCash <= 0 || purchase.AccountId != user.Id)
            throw new System.InvalidOperationException("InvalidMarketPurchase");

        lock (Gate(user))
        {
            var state = Load(user);
            var orders = (Newtonsoft.Json.Linq.JObject)state["Orders"];
            var weeks = (Newtonsoft.Json.Linq.JObject)state["Weeks"];
            string key = OrderKey(purchase);
            var existing = orders[key] as Newtonsoft.Json.Linq.JObject;
            string board;
            if (existing != null)
            {
                if ((string)existing["Product"] != product || (int)existing["Cash"] != awardedCash)
                    throw new System.InvalidOperationException("MarketOrderConflict");
                board = (string)existing["Board"];
            }
            else
            {
                // The confirmation/award time determines the week, not the order's creation date.
                board = BoardId(System.DateTime.UtcNow, 0);
                var week = weeks[board] as Newtonsoft.Json.Linq.JObject;
                if (week == null)
                {
                    week = new Newtonsoft.Json.Linq.JObject { {"Total", 0}, {"Pending", true} };
                    weeks[board] = week;
                }
                week["Total"] = checked((int)week["Total"] + awardedCash);
                week["Pending"] = true;
                orders[key] = new Newtonsoft.Json.Linq.JObject {
                    {"Board", board}, {"Product", product}, {"Cash", awardedCash}
                };
                // Persist the order and aggregate together before publishing. Retries do not re-add it.
                Save(user, state);
            }
            Publish(user, state, board);
            RetryPending(user, state, board);
        }
    }

    private void Publish(User user, Newtonsoft.Json.Linq.JObject state, string board)
    {
        var week = (Newtonsoft.Json.Linq.JObject)state["Weeks"][board];
        if (week == null) throw new System.InvalidOperationException("MarketWeekMissing");
        try
        {
            // Absolute totals make a repeated publish safe, including after an ambiguous network error.
            // This public backend API is verified against the bundled TetraGameServerEngine.dll.
            TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance
                .SetValue(board, user.Id, (int)week["Total"], GenerateLeaderboardMetaData(user))
                .GetAwaiter().GetResult();
            week["Pending"] = false;
            Save(user, state);
        }
        catch (System.Exception error)
        {
            week["Pending"] = true;
            Save(user, state);
            Debug.Log("MarketLeaderboard publish pending: " + board + " / " + error.Message);
        }
    }

    private void RetryPending(User user, Newtonsoft.Json.Linq.JObject state, string skip)
    {
        foreach (var item in (Newtonsoft.Json.Linq.JObject)state["Weeks"])
        {
            var week = item.Value as Newtonsoft.Json.Linq.JObject;
            if (item.Key != skip && week != null && (bool?)week["Pending"] == true)
                Publish(user, state, item.Key);
        }
    }

    [RPC]
    public void Global(RPCResponse response, User user, FlexData request)
    {
        string type = request["Type"].asStringDef("market_weekly");
        if (type != "market_weekly" && type != "previous_market_weekly")
            throw new System.InvalidOperationException("InvalidMarketLeaderboardType");
        var now = System.DateTime.UtcNow;
        string board = BoardId(now, type == "previous_market_weekly" ? -1 : 0);
        int page = System.Math.Max(1, System.Math.Min(request["Page"].asIntDef(1), int.MaxValue / 50));
        if (page == 1)
        {
            // Resume a failed publish on the next board read, even if new scoring is disabled.
            lock (Gate(user)) RetryPending(user, Load(user), null);
        }
        ReadPage(response, user, type, now, board, page);
    }

    private async void ReadPage(RPCResponse response, User user, string type, System.DateTime now, string board, int page)
    {
        long total = 0;
        if (page == 1 && type == "market_weekly")
        {
            try
            {
                total = await TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance.GetEntriesCount(board);
            }
            catch (System.Exception error) { Debug.Log("Leaderboard count: " + error.Message); }
        }
        CustomLeaderboardManager.Get(board, leaderboard =>
        {
            if (leaderboard == null)
            {
                response.Echo(Response(board, type, now, new Newtonsoft.Json.Linq.JArray()));
                return;
            }
            leaderboard.GetPagination(page, 50, rows =>
            {
                var resultRows = new Newtonsoft.Json.Linq.JArray();
                int rank = (page - 1) * 50 + 1;
                int firstRank = 0;
                bool listed = false;
                if (rows != null) foreach (var row in rows)
                {
                    if (rank > page * 50) break;
                    if (rank == 1) firstRank = row.rank;
                    if (row.entityId == user.Id) listed = true;
                    Newtonsoft.Json.Linq.JObject meta;
                    try { meta = Newtonsoft.Json.Linq.JObject.Parse(row.metaData ?? "{}"); }
                    catch { meta = new Newtonsoft.Json.Linq.JObject(); }
                    var profile = meta["ProfileFlexData"] ?? new Newtonsoft.Json.Linq.JObject();
                    var player = new Newtonsoft.Json.Linq.JObject {
                        {"AccountId", row.entityId}, {"UniqueId", meta["UniqueId"] ?? ""},
                        {"Nickname", meta["Nickname"] ?? "Unknown"},
                        {"AvatarFlexData", profile}, {"ProfileFlexData", profile.DeepClone()},
                        {"Badges", meta["Badges"] ?? new Newtonsoft.Json.Linq.JObject()}
                    };
                    resultRows.Add(new Newtonsoft.Json.Linq.JObject {
                        {"Rank", rank++}, {"Delta", row.deltaRank},
                        {"Score", System.Convert.ToInt32(row.score)}, {"PlayerInfo", player}
                    });
                }
                var result = Response(board, type, now, resultRows);
                if (page == 1) result["TotalRows"] = System.Math.Max(total, resultRows.Count);
                if (page > 1 || type != "market_weekly" || listed || resultRows.Count == 0)
                {
                    response.Echo(result);
                    return;
                }
                leaderboard.GetItem(user.Id, own =>
                {
                    if (own != null && own.entityId == user.Id && own.rank >= firstRank)
                    {
                        result["MyRank"] = own.rank - firstRank + 1;
                        result["MyScore"] = System.Convert.ToInt32(own.score);
                        result["MyDelta"] = own.deltaRank;
                    }
                    response.Echo(result);
                });
            });
        });
    }

    private Newtonsoft.Json.Linq.JObject Response(string board, string type, System.DateTime now, Newtonsoft.Json.Linq.JArray rows)
    {
        var startLocal = System.DateTime.ParseExact(board.Substring("market_weekly_".Length),
            "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        return new Newtonsoft.Json.Linq.JObject {
            {"rows", rows}, {"Title", "بزرگان بازار"}, {"Type", type}, {"LeaderboardId", board},
            {"ScoreUnit", "Cash"}, {"UtcOffsetMinutes", 270},
            {"ServerTimeUtc", now.ToString("o")},
            {"StartsAtUtc", startLocal.AddMinutes(-270).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")},
            {"EndsAtUtc", startLocal.AddDays(7).AddMinutes(-270).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")}
        };
    }

    private string GenerateLeaderboardMetaData(User user)
    {
        Newtonsoft.Json.Linq.JObject metaData = new Newtonsoft.Json.Linq.JObject();
        
        string realName = user.ClientFlexData["Meta"]["Nickname"].asString;
        metaData["Nickname"] = string.IsNullOrEmpty(realName) ? user.Nickname : realName;
        metaData["UniqueId"] = user.UniqueId;

        string realAvatar = user.ClientFlexData["Avatar"]["SelectedAvatar"].asString;
        if (string.IsNullOrEmpty(realAvatar))
        {
            realAvatar = "Avatar01";
        }

        int userXP = user.ProfileFlexData["Progress"]["XP"].asIntDef(0);
        if (userXP == 0 && user.ProfileFlexData["Stats"] != null)
        {
            userXP = user.ProfileFlexData["Stats"]["XP"].asIntDef(0);
        }

        Newtonsoft.Json.Linq.JObject profileNode = new Newtonsoft.Json.Linq.JObject();

        Newtonsoft.Json.Linq.JObject appearanceNode = new Newtonsoft.Json.Linq.JObject();
        appearanceNode["Selected"] = realAvatar;
        profileNode["Appearance"] = appearanceNode;

        Newtonsoft.Json.Linq.JObject statsNode = new Newtonsoft.Json.Linq.JObject();
        statsNode["XP"] = userXP;
        statsNode["TotalGames"] = user.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);
        statsNode["TotalWins"] = user.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
        profileNode["Stats"] = statsNode;

        Newtonsoft.Json.Linq.JObject avatarNode = new Newtonsoft.Json.Linq.JObject();
        avatarNode["SelectedAvatar"] = realAvatar;
        profileNode["Avatar"] = avatarNode;

        Newtonsoft.Json.Linq.JObject progressNode = new Newtonsoft.Json.Linq.JObject();
        progressNode["XP"] = userXP;
        progressNode["Trophy"] = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);
        profileNode["Progress"] = progressNode;

        int isPremium = user.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0);
        Newtonsoft.Json.Linq.JObject goldenPathNode = new Newtonsoft.Json.Linq.JObject();
        goldenPathNode["IsPremium"] = isPremium;
        profileNode["GoldenPath"] = goldenPathNode;

        metaData["ProfileFlexData"] = profileNode;

        if (user.ProfileFlexData["Badges"] != null)
        {
            metaData["Badges"] = user.ProfileFlexData["Badges"].ToJObject();
        }
        else
        {
            metaData["Badges"] = new Newtonsoft.Json.Linq.JObject();
        }

        return metaData.ToString(Newtonsoft.Json.Formatting.None);
    }
}