public class EntityCode
{ 
    [RPC]
    public void CheckAndClaimBadges(RPCResponse response, User user, FlexData request)
    {
        try
        {
            System.Collections.Generic.List<string> prevDailies = GetPreviousDailyLeaderboardIds(7);
            System.Collections.Generic.List<string> prevWeeklies = GetPreviousWeeklyLeaderboardIds(3);
            System.Collections.Generic.List<string> prevMonthlies = GetPreviousMonthlyLeaderboardIds(2);

            CheckMultipleLeaderboards(user, prevDailies, "Daily", () =>
            {
                CheckMultipleLeaderboards(user, prevWeeklies, "Weekly", () =>
                {
                    CheckMultipleLeaderboards(user, prevMonthlies, "Monthly", () => GrantMonthlyPrizes(user, !request["PrizePanel"].asBoolDef(false), (monthlyPrizes) =>
                    {
                        try
                        {
                            var resultResponse = new Newtonsoft.Json.Linq.JObject();
                            resultResponse["Status"] = "Success";
                            resultResponse["MonthlyPrizes"] = monthlyPrizes;

                            if (user.ProfileFlexData["Badges"] != null)
                            {
                                resultResponse["Badges"] = user.ProfileFlexData["Badges"].ToJObject();
                            }
                            else
                            {
                                resultResponse["Badges"] = new Newtonsoft.Json.Linq.JObject();
                            }

                            response.Echo(resultResponse);
                        }
                        catch (System.Exception ex)
                        {
                            response.Echo("{\"Status\":\"Error\", \"Message\":\"JSON Error: " + ex.Message + "\"}");
                        }
                    }));
                });
            });
        }
        catch (System.Exception ex)
        {
            response.Echo("{\"Status\":\"Error\", \"Message\":\"Main Error: " + ex.Message + "\"}");
        }
    }


    private void CheckMultipleLeaderboards(User user, System.Collections.Generic.List<string> leaderboardIds, string typePrefix, System.Action onComplete)
    {
        if (leaderboardIds == null || leaderboardIds.Count == 0)
        {
            if (onComplete != null) onComplete();
            return;
        }

        string currentId = leaderboardIds[0];
        leaderboardIds.RemoveAt(0);

        CheckAndAwardBadge(user, currentId, typePrefix, () =>
        {
            CheckMultipleLeaderboards(user, leaderboardIds, typePrefix, onComplete);
        });
    }

    private void CheckAndAwardBadge(User user, string leaderboardId, string typePrefix, System.Action onComplete)
    {
        try
        {
            string claimKey = "BadgeClaimed_" + leaderboardId;

            if (user.ClientFlexData["Meta"] == null)
            {
                user.ClientFlexData["Meta"] = new FlexData();
            }

            if (user.ClientFlexData["Meta"][claimKey].asBoolDef(false))
            {
                if (onComplete != null) onComplete();
                return;
            }

            CustomLeaderboardManager.Get(leaderboardId, (CustomLeaderboard leaderboard) =>
            {
                try
                {
                    if (leaderboard == null)
                    {
                        user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Leaderboard is NULL: " + leaderboardId;
                        user.ClientFlexData["Meta"][claimKey].asBool = true;
                        if (onComplete != null) onComplete();
                        return;
                    }

                    leaderboard.TopList(3, (rows) =>
                    {
                        try
                        {
                            if (rows != null)
                            {
                                int rank = 1;
                                bool foundUser = false;
                                string logText = "Check " + leaderboardId + " | ";

                                foreach (var row in rows)
                                {
                                    if (row.entityId != null)
                                    {
                                        logText = logText + "R" + rank.ToString() + "=" + row.entityId.ToString() + " | ";
                                        
                                        if (row.entityId.ToString() == user.Id.ToString())
                                        {
                                            string badgeName = typePrefix + "_" + rank.ToString();

                                            if (user.ProfileFlexData["Badges"] == null)
                                            {
                                                user.ProfileFlexData["Badges"] = new FlexData();
                                            }

                                            int currentCount = user.ProfileFlexData["Badges"][badgeName].asIntDef(0);
                                            user.ProfileFlexData["Badges"][badgeName].asInt = currentCount + 1;
                                            
                                            logText = logText + "SUCCESS! Given: " + badgeName;
                                            foundUser = true;
                                            break;
                                        }
                                    }
                                    rank++;
                                }

                                if (foundUser == false)
                                {
                                    logText = logText + "FAILED! Not in Top3. MyID: " + user.Id.ToString();
                                }
                                
                                user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = logText;
                            }

                            user.ClientFlexData["Meta"][claimKey].asBool = true;
                            if (onComplete != null) onComplete();
                        }
                        catch (System.Exception ex)
                        {
                            user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Err1: " + ex.Message;
                            if (onComplete != null) onComplete();
                        }
                    });
                }
                catch (System.Exception ex)
                {
                    user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Err2: " + ex.Message;
                    if (onComplete != null) onComplete();
                }
            });
        }
        catch (System.Exception ex)
        {
            if (user != null && user.ClientFlexData != null && user.ClientFlexData["Meta"] != null)
            {
                user.ClientFlexData["Meta"]["LastBadgeDebug"].asString = "Err3: " + ex.Message;
            }
            if (onComplete != null) onComplete();
        }
    }

    
    private System.Globalization.PersianCalendar pc = new System.Globalization.PersianCalendar();
    
    private System.DateTime GetIranTime()
    {
        return System.DateTime.UtcNow.AddMinutes(270); 
    }
    
    
    

    private string GetDailyLeaderboardId()
    {
        return "daily_" + GetIranTime().ToString("yyyy-MM-dd");
    }

    private string GetPreviousDailyLeaderboardId()
    {
        return "daily_" + GetIranTime().AddDays(-1).ToString("yyyy-MM-dd");
    }

    private System.Collections.Generic.List<string> GetPreviousDailyLeaderboardIds(int daysToCheck)
    {
        var list = new System.Collections.Generic.List<string>();
        System.DateTime iranTime = GetIranTime();
        for (int i = 1; i <= daysToCheck; i++)
        {
            list.Add("daily_" + iranTime.AddDays(-i).ToString("yyyy-MM-dd"));
        }
        return list;
    }


    private string GetWeeklyLeaderboardId()
    {
        System.DateTime now         = GetIranTime();
        int diff                    = (7 + (now.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        System.DateTime startOfWeek = now.AddDays(-1 * diff).Date;

        return "weekly_" + startOfWeek.ToString("yyyy-MM-dd");
    }

    private string GetPreviousWeeklyLeaderboardId()
    {
        System.DateTime now = GetIranTime();
        int diff = (7 + (now.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        System.DateTime startOfThisWeek = now.AddDays(-1 * diff).Date;

        System.DateTime startOfLastWeek = startOfThisWeek.AddDays(-7);
        return "weekly_" + startOfLastWeek.ToString("yyyy-MM-dd");
    }

    private System.Collections.Generic.List<string> GetPreviousWeeklyLeaderboardIds(int weeksToCheck)
    {
        var list = new System.Collections.Generic.List<string>();
        System.DateTime now = GetIranTime();
        int diff = (7 + (now.DayOfWeek - System.DayOfWeek.Saturday)) % 7;
        System.DateTime startOfThisWeek = now.AddDays(-1 * diff).Date;

        for (int i = 1; i <= weeksToCheck; i++)
        {
            System.DateTime pastWeek = startOfThisWeek.AddDays(-7 * i);
            list.Add("weekly_" + pastWeek.ToString("yyyy-MM-dd"));
        }
        return list;
    }


    private string GetMonthlyLeaderboardId()
    {
        return GetMonthlyLeaderboardIdForDate(System.DateTime.UtcNow.AddMinutes(210));
    }

    private string GetMonthlyLeaderboardIdForDate(System.DateTime date)
    {
        int year = pc.GetYear(date);
        int month = pc.GetMonth(date);
        string prefix = year > 1405 || (year == 1405 && month >= 7)
            ? "monthly_v6_"
            : "monthly_";
        return prefix + year.ToString("0000") + "-" + month.ToString("00");
    }

    private string GetPreviousMonthlyLeaderboardId()
    {
        System.DateTime now       = System.DateTime.UtcNow.AddMinutes(210);
        System.DateTime lastMonth = pc.AddMonths(now, -1);
        return GetMonthlyLeaderboardIdForDate(lastMonth);
    }

    private System.Collections.Generic.List<string> GetPreviousMonthlyLeaderboardIds(int monthsToCheck)
    {
        var list = new System.Collections.Generic.List<string>();
        System.DateTime now = System.DateTime.UtcNow.AddMinutes(210);
        for (int i = 1; i <= monthsToCheck; i++)
        {
            System.DateTime pastMonth = pc.AddMonths(now, -i);
            list.Add(GetMonthlyLeaderboardIdForDate(pastMonth));
        }
        return list;
    }
    
    
    

    private const string RichBoardId = "rich_all_time";
    private const string PalaceLikesBoardId = "palace_likes_all_time";

    private static readonly System.Collections.Generic.Dictionary<string, System.Threading.Tasks.Task> PalaceLikesWrites =
        new System.Collections.Generic.Dictionary<string, System.Threading.Tasks.Task>();

    // Server-only metadata snapshot; the private voter ledger is never part of a public row.
    public string CreatePalaceLikesMetadata(User user)
    {
        var metadata = Newtonsoft.Json.Linq.JObject.Parse(GenerateLeaderboardMetaData(user, 0));
        metadata.Remove("PalaceCoinsSpent");
        return metadata.ToString(Newtonsoft.Json.Formatting.None);
    }

    public System.Threading.Tasks.Task SetPalaceLikesScore(string accountId, long total, string snapshot)
    {
        var metadata = Newtonsoft.Json.Linq.JObject.Parse(snapshot);
        metadata["PalaceLikes"] = total;
        string json = metadata.ToString(Newtonsoft.Json.Formatting.None);
        lock (PalaceLikesWrites)
        {
            System.Threading.Tasks.Task previous;
            PalaceLikesWrites.TryGetValue(accountId, out previous);
            var write = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    if (previous != null) await previous.ConfigureAwait(false);
                    await TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance
                        .SetValue(PalaceLikesBoardId, accountId, total, json).ConfigureAwait(false);
                }
                catch (System.Exception error) { LogLeaderboardFailure("palace likes write pending", error); }
            });
            PalaceLikesWrites[accountId] = write;
            write.ContinueWith(done =>
            {
                lock (PalaceLikesWrites)
                {
                    System.Threading.Tasks.Task latest;
                    if (PalaceLikesWrites.TryGetValue(accountId, out latest) && latest == done) PalaceLikesWrites.Remove(accountId);
                }
            }, System.Threading.Tasks.TaskScheduler.Default);
            return write;
        }
    }

    private Newtonsoft.Json.Linq.JObject PalaceLikesResult()
    {
        return new Newtonsoft.Json.Linq.JObject {
            { "Type", "palace_likes" }, { "LeaderboardId", PalaceLikesBoardId },
            { "Title", "محبوب‌ترین قصرها" }, { "ScoreUnit", "Like" },
            { "MyRank", null }, { "MyScore", 0L }
        };
    }

    private static readonly System.Collections.Generic.Dictionary<string, System.Threading.Tasks.Task> RichWrites =
        new System.Collections.Generic.Dictionary<string, System.Threading.Tasks.Task>();

    // Server-only. The inventory lock must never wait for leaderboard storage.
    public void SetRichScore(User user, long total)
    {
        QueueRichScore(user, total, false);
    }

    private System.Threading.Tasks.Task QueueRichScore(User user, long total, bool checkExisting)
    {
        string id = user.Id;
        string metadata = GenerateLeaderboardMetaData(user, total);
        // Capture only immutable values. Preserve per-account order across rapid upgrades.
        lock (RichWrites)
        {
            System.Threading.Tasks.Task previous;
            RichWrites.TryGetValue(id, out previous);
            if (checkExisting && previous != null && !previous.IsCompleted) return previous;
            var write = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    if (previous != null) await previous.ConfigureAwait(false);
                    var manager = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
                    if (checkExisting)
                    {
                        string current = await manager.GetMetaData(RichBoardId, id).ConfigureAwait(false);
                        if (current == metadata) return;
                    }
                    await manager.SetValue(RichBoardId, id, total, metadata).ConfigureAwait(false);
                }
                catch (System.Exception error)
                {
                    LogLeaderboardFailure("rich write pending", error);
                }
            });
            RichWrites[id] = write;
            write.ContinueWith(done =>
            {
                lock (RichWrites)
                {
                    System.Threading.Tasks.Task latest;
                    if (RichWrites.TryGetValue(id, out latest) && latest == done) RichWrites.Remove(id);
                }
            }, System.Threading.Tasks.TaskScheduler.Default);
            return write;
        }
    }

    private System.Threading.Tasks.Task SyncAllTimeScore(User user, string targetId)
    {
        if (targetId == PalaceLikesBoardId)
        {
            var service = user.GetEntity("PalaceLikes", "Manager");
            return service == null ? null :
                service.Invoke("SyncLeaderboard", new object[] { user }) as System.Threading.Tasks.Task;
        }

        lock (CashHistoryGate(user))
        {
            string raw = user.ServerFlexData["GachaSafe"]["InventoryJson"].asStringDef("");
            long total = string.IsNullOrEmpty(raw) ? 0L :
                (long?)Newtonsoft.Json.Linq.JObject.Parse(raw)["PalaceCoinsSpent"] ?? 0L;
            return QueueRichScore(user, total, true);
        }
    }

    private Newtonsoft.Json.Linq.JObject RichResult()
    {
        return new Newtonsoft.Json.Linq.JObject {
            {"Type", "rich"}, {"LeaderboardId", RichBoardId},
            {"Title", "\u067e\u0648\u0644\u062f\u0627\u0631\u0647\u0627"}, {"ScoreUnit", "Coin"},
            {"MyRank", null}, {"MyScore", null}
        };
    }

    [RPC]
    public void Global(RPCResponse response, User user, FlexData request)
    {
        // Market board has its own score and weekly namespace; existing boards are unchanged.
        string marketType = request["Type"].asString;
        if (marketType == "market_weekly" || marketType == "previous_market_weekly")
        {
            var market = user.GetEntity("BazaarLeadersService", "MarketLeaderboard");
            if (market == null) throw new System.InvalidOperationException("MarketLeaderboardMissing");
            market.Invoke("Global", new object[] { response, user, request });
            return;
        }

        string requestedType = request["Type"].asString;

        if (string.IsNullOrEmpty(requestedType))
        {
            requestedType = "monthly";
        }

        int page = System.Math.Max(1, System.Math.Min(request["Page"].asIntDef(1), int.MaxValue / 50));
        if (requestedType == "rich" || requestedType == "palace_likes")
        {
            ReadPlayerLeaderboard(response, user, requestedType == "rich" ? RichBoardId : PalaceLikesBoardId, page == 1, page);
            return;
        }

        string targetId = GetMonthlyLeaderboardId();

        if (requestedType == "daily")
        {
            targetId = GetDailyLeaderboardId();
        }
        else if (requestedType == "previous_daily")
        {
            targetId = GetPreviousDailyLeaderboardId();
        }
        else if (requestedType == "weekly")
        {
            targetId = GetWeeklyLeaderboardId();
        }
        else if (requestedType == "previous_weekly")
        {
            targetId = GetPreviousWeeklyLeaderboardId();
        }
        else if (requestedType == "monthly")
        {
            targetId = GetMonthlyLeaderboardId();
        }
        else if (requestedType == "previous_monthly")
        {
            targetId = GetPreviousMonthlyLeaderboardId();
        }

        ReadPlayerLeaderboard(response, user, targetId, !requestedType.StartsWith("previous_") && page == 1, page);
    }

    private static void LogLeaderboardFailure(string stage, System.Exception error)
    {
        try { Debug.Log("Leaderboard " + stage + ": " + error); }
        catch (System.Exception) { } // Logging must not escape the RPC boundary.
    }

    private static void ObserveLateFailure(System.Threading.Tasks.Task operation)
    {
        operation.ContinueWith(done => LogLeaderboardFailure("late operation", done.Exception),
            System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
    }

    private static async System.Threading.Tasks.Task<T> ReadWithTimeout<T>(System.Threading.Tasks.Task<T> operation)
    {
        if (!operation.IsCompleted)
        {
            using (var timer = new System.Threading.CancellationTokenSource())
            {
                var timeout = System.Threading.Tasks.Task.Delay(2000, timer.Token);
                if (await System.Threading.Tasks.Task.WhenAny(operation, timeout).ConfigureAwait(false) != operation)
                {
                    ObserveLateFailure(operation);
                    throw new System.TimeoutException("Leaderboard read timed out");
                }
                timer.Cancel();
            }
        }
        return await operation.ConfigureAwait(false);
    }

    // SDK callbacks only complete a task. All parsing and reply logic runs inside the guarded reader.
    private static System.Threading.Tasks.Task<T> ReadCallback<T>(System.Action<System.Action<T>> begin)
    {
        var source = new System.Threading.Tasks.TaskCompletionSource<T>(
            System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        begin(value => source.TrySetResult(value));
        return ReadWithTimeout(source.Task);
    }

    private static System.Collections.Generic.HashSet<string> ReadExcludedUniqueIds(User user)
    {
        var ids = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        var config = user.GetEntity("Leaderboard", "Manager");
        if (config == null || !config.HasProperty("ExcludedUniqueIds")) return ids;
        var csv = config["ExcludedUniqueIds"].AsStringDef("") ?? "";
        foreach (string entry in csv.Split(',', '\u060C', '\r', '\n'))
        {
            string id = entry.Trim().TrimStart('#').Trim();
            if (id.Length > 0) ids.Add(id);
        }
        return ids;
    }

    // Share only ID mappings across requests. A configuration change invalidates the cache immediately.
    private static readonly object ExclusionGate = new object();
    private static string exclusionKey;
    private static System.DateTime exclusionExpiry;
    private static System.Threading.Tasks.Task<System.Collections.Generic.HashSet<string>> exclusionLookup;

    private static System.Threading.Tasks.Task<System.Collections.Generic.HashSet<string>> ExcludedAccounts(
        System.Collections.Generic.HashSet<string> ids)
    {
        var ordered = new System.Collections.Generic.List<string>(ids);
        ordered.Sort(System.StringComparer.Ordinal);
        string key = string.Join(",", ordered);
        lock (ExclusionGate)
        {
            if (exclusionLookup != null && key == exclusionKey && !exclusionLookup.IsFaulted &&
                !exclusionLookup.IsCanceled && (!exclusionLookup.IsCompleted || System.DateTime.UtcNow < exclusionExpiry))
                return exclusionLookup;

            exclusionKey = key;
            exclusionExpiry = System.DateTime.UtcNow.AddSeconds(30);
            exclusionLookup = LookupAccounts(ordered);
            return exclusionLookup;
        }
    }

    private static async System.Threading.Tasks.Task<System.Collections.Generic.HashSet<string>> LookupAccounts(
        System.Collections.Generic.List<string> ids)
    {
        var accounts = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        foreach (string id in ids)
        {
            var account = await ReadCallback<User>(done => UserManager.Get_by_uniqueId(id, done)).ConfigureAwait(false);
            if (account != null && !string.IsNullOrEmpty(account.Id)) accounts.Add(account.Id);
        }
        return accounts;
    }

    private static System.Threading.Tasks.Task<System.Collections.Generic.List<CustomLeaderboardRow>> ReadPage(
        CustomLeaderboard board, int page)
    {
        return ReadCallback<System.Collections.Generic.List<CustomLeaderboardRow>>(
            done => board.GetPagination(page, 50, done));
    }

    private static Newtonsoft.Json.Linq.JObject RowMetadata(CustomLeaderboardRow row)
    {
        if (!string.IsNullOrEmpty(row.metaData))
        {
            try { return Newtonsoft.Json.Linq.JObject.Parse(row.metaData); }
            catch (Newtonsoft.Json.JsonException) { }
        }
        return new Newtonsoft.Json.Linq.JObject();
    }

    private sealed class LeaderboardFilter
    {
        public readonly System.Collections.Generic.HashSet<string> Accounts =
            new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        public readonly System.Collections.Generic.List<int> Ranks = new System.Collections.Generic.List<int>();
    }

    private static async System.Threading.Tasks.Task ResolveExclusions(
        LeaderboardFilter filter, CustomLeaderboard board, System.Collections.Generic.List<CustomLeaderboardRow> firstPage,
        System.Collections.Generic.HashSet<string> ids, User viewer)
    {
        // Both all-time boards store the public UniqueId in their row snapshots.
        foreach (var row in firstPage)
        {
            if (row == null || string.IsNullOrEmpty(row.entityId)) continue;
            var data = RowMetadata(row);
            var id = data["UniqueId"] ?? data["uniqueId"];
            if (id != null && ids.Remove(id.ToString()) && filter.Accounts.Add(row.entityId))
                filter.Ranks.Add(row.rank);
        }

        // Look up only IDs outside the first page or missing from older snapshots.
        if (ids.Count > 0)
        {
            var remaining = new System.Collections.Generic.HashSet<string>(
                await ExcludedAccounts(ids).ConfigureAwait(false), System.StringComparer.Ordinal);
            if (ids.Contains(viewer.UniqueId ?? "")) remaining.Add(viewer.Id);
            foreach (string account in remaining)
            {
                if (!filter.Accounts.Add(account)) continue;
                var entry = await ReadCallback<CustomLeaderboardRow>(done => board.GetItem(account, done)).ConfigureAwait(false);
                if (entry != null && entry.entityId == account && entry.rank >= firstPage[0].rank)
                    filter.Ranks.Add(entry.rank);
            }
        }
        filter.Ranks.Sort();
    }

    private static long AllTimeScore(CustomLeaderboardRow row, Newtonsoft.Json.Linq.JObject metadata, string key)
    {
        long exact;
        var value = metadata[key];
        if (value != null && long.TryParse(value.ToString(), out exact)) return exact;
        return System.Convert.ToInt64(row.score);
    }

    private static Newtonsoft.Json.Linq.JObject LeaderboardPlayerInfo(
        CustomLeaderboardRow lRow, Newtonsoft.Json.Linq.JObject metaData)
    {
        var profileData = metaData["ProfileFlexData"] ?? metaData["AvatarFlexData"];

        long userXp = 0;
        try
        {
            if (profileData != null && profileData.Type != Newtonsoft.Json.Linq.JTokenType.String)
            {
                if (profileData["Progress"] != null && profileData["Progress"]["XP"] != null)
                {
                    userXp = System.Convert.ToInt64(profileData["Progress"]["XP"]);
                }
                else if (profileData["Stats"] != null && profileData["Stats"]["XP"] != null)
                {
                    userXp = System.Convert.ToInt64(profileData["Stats"]["XP"]);
                }
            }
            else if (metaData["xp"] != null)
            {
                userXp = System.Convert.ToInt64(metaData["xp"]);
            }
        }
        catch { }

        var playerInfo = new Newtonsoft.Json.Linq.JObject();

        playerInfo["AccountId"] = lRow.entityId;
        playerInfo["UniqueId"] = metaData["UniqueId"] ?? metaData["uniqueId"] ?? "";
        playerInfo["Nickname"] = metaData["Nickname"] ?? metaData["nickname"] ?? "Unknown";

        if (profileData != null && profileData.Type != Newtonsoft.Json.Linq.JTokenType.String)
        {
            playerInfo["AvatarFlexData"] = profileData;
            playerInfo["ProfileFlexData"] = profileData;
        }
        else
        {
            var fallbackProfile = new Newtonsoft.Json.Linq.JObject();

            var fallbackAvatarNode = new Newtonsoft.Json.Linq.JObject();
            string stringAvatar = (metaData["avatar"] != null) ? metaData["avatar"].ToString() : "Avatar01";
            fallbackAvatarNode["SelectedAvatar"] = stringAvatar;
            fallbackProfile["Avatar"] = fallbackAvatarNode;

            var fallbackProgressNode = new Newtonsoft.Json.Linq.JObject();
            fallbackProgressNode["XP"] = userXp;
            fallbackProfile["Progress"] = fallbackProgressNode;

            playerInfo["AvatarFlexData"] = fallbackProfile;
            playerInfo["ProfileFlexData"] = fallbackProfile;
        }

        if (metaData["Badges"] != null)
        {
            playerInfo["Badges"] = metaData["Badges"];
        }
        else
        {
            playerInfo["Badges"] = new Newtonsoft.Json.Linq.JObject();
        }
        return playerInfo;
    }

    private Newtonsoft.Json.Linq.JObject LeaderboardResult(string targetId)
    {
        var result = targetId == PalaceLikesBoardId ? PalaceLikesResult() :
            targetId == RichBoardId ? RichResult() : new Newtonsoft.Json.Linq.JObject();
        result["rows"] = new Newtonsoft.Json.Linq.JArray();
        return result;
    }

    private async void ReadPlayerLeaderboard(RPCResponse response, User user, string targetId, bool includeSelf, int page)
    {
        // The RPC is void. Keep the entire operation, including its error reply, inside this boundary.
        try
        {
            Newtonsoft.Json.Linq.JObject result;
            try
            {
                result = await BuildLeaderboard(user, targetId, includeSelf, page).ConfigureAwait(false);
            }
            catch (System.Exception error)
            {
                LogLeaderboardFailure("read " + targetId, error);
                result = LeaderboardResult(targetId);
                result["Status"] = "Error";
            }

            // A disconnect may throw even after a successful write. Never retry a reply.
            response.Echo(result);
        }
        catch (System.Exception error)
        {
            LogLeaderboardFailure("reply " + targetId, error);
        }
    }

    private async System.Threading.Tasks.Task<Newtonsoft.Json.Linq.JObject> BuildLeaderboard(
        User user, string targetId, bool includeSelf, int page)
    {
        bool palaceLikes = targetId == PalaceLikesBoardId;
        bool allTime = targetId == RichBoardId || palaceLikes;
        string scoreKey = palaceLikes ? "PalaceLikes" : "PalaceCoinsSpent";
        var result = LeaderboardResult(targetId);
        var rowJArray = (Newtonsoft.Json.Linq.JArray)result["rows"];
        var ids = allTime ? ReadExcludedUniqueIds(user) : null;
        bool selfExcluded = false;

        if (allTime && includeSelf)
        {
            var sync = SyncAllTimeScore(user, targetId);
            if (sync != null)
            {
                if (await System.Threading.Tasks.Task.WhenAny(sync, System.Threading.Tasks.Task.Delay(1500)).ConfigureAwait(false) == sync)
                    await sync.ConfigureAwait(false);
                else
                    ObserveLateFailure(sync);
            }
        }

        long total = 0;
        if (includeSelf)
        {
            try
            {
                total = await ReadWithTimeout(TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance
                    .GetEntriesCount(targetId)).ConfigureAwait(false);
            }
            catch (System.Exception error) { LogLeaderboardFailure("count", error); }
        }
        var board = await ReadCallback<CustomLeaderboard>(done => CustomLeaderboardManager.Get(targetId, done)).ConfigureAwait(false);
        if (board == null) return result;

        int firstRank = 0;
        var filter = new LeaderboardFilter();
        System.Collections.Generic.List<CustomLeaderboardRow> firstPage = null;
        long offset = (page - 1L) * 50;
        if (allTime && ids.Count > 0)
        {
            firstPage = await ReadPage(board, 1).ConfigureAwait(false);
            if (firstPage == null || firstPage.Count == 0) return result;
            firstRank = firstPage[0].rank;
            await ResolveExclusions(filter, board, firstPage, ids, user).ConfigureAwait(false);
            selfExcluded = filter.Accounts.Contains(user.Id);
            if (selfExcluded) result["SelfExcluded"] = true;

            // Shift the requested window by the number of hidden rows up to its first visible entry.
            foreach (int hiddenRank in filter.Ranks)
                if ((long)hiddenRank - firstRank <= offset) offset++;
        }

        int rank = (page - 1) * 50 + 1;
        bool listed = false;
        int rawPage = (int)(offset / 50) + 1;
        int skip = (int)(offset % 50);
        int pagesLeft = 1 + (skip + filter.Accounts.Count + 49) / 50;
        while (rowJArray.Count < 50 && pagesLeft-- > 0 && rawPage <= int.MaxValue / 50)
        {
            var rows = rawPage == 1 && firstPage != null ? firstPage : await ReadPage(board, rawPage).ConfigureAwait(false);
            if (rows == null) break;
            for (int i = skip; i < rows.Count && rowJArray.Count < 50; i++)
            {
                var lRow = rows[i];
                if (lRow == null || filter.Accounts.Contains(lRow.entityId)) continue;
                var metaData = RowMetadata(lRow);
                var rowObject = new Newtonsoft.Json.Linq.JObject();
                rowObject["Rank"] = rank;
                rowObject["Delta"] = lRow.deltaRank;
                if (rank == 1 && filter.Ranks.Count == 0) firstRank = lRow.rank;
                if (allTime)
                {
                    rowObject["Score"] = AllTimeScore(lRow, metaData, scoreKey);
                }
                else rowObject["Score"] = System.Convert.ToInt32(lRow.score);
                if (includeSelf && !selfExcluded && lRow.entityId == user.Id)
                {
                    listed = true;
                    result["MyRank"] = rank;
                    result["MyScore"] = rowObject["Score"];
                    result["MyDelta"] = lRow.deltaRank;
                }
                rowObject["PlayerInfo"] = LeaderboardPlayerInfo(lRow, metaData);
                rowJArray.Add(rowObject);
                rank++;
            }
            if (rows.Count < 50) break;
            rawPage++;
            skip = 0;
        }

        result["LeaderboardId"] = targetId;
        if (includeSelf) result["TotalRows"] = System.Math.Max(total - filter.Ranks.Count, rowJArray.Count);
        if (includeSelf && !selfExcluded && !listed && rowJArray.Count > 0)
        {
            var own = await ReadCallback<CustomLeaderboardRow>(done => board.GetItem(user.Id, done)).ConfigureAwait(false);
            if (own != null && own.entityId == user.Id && own.rank >= firstRank)
            {
                int hiddenBefore = filter.Ranks.Count(hidden => hidden < own.rank);
                result["MyRank"] = own.rank - firstRank + 1 - hiddenBefore;
                result["MyDelta"] = own.deltaRank;
                result["MyScore"] = allTime ? AllTimeScore(own, RowMetadata(own), scoreKey) : System.Convert.ToInt64(own.score);
            }
        }
        if (user.Version >= 1.81 && rowJArray.Count > 0)
            await AddLeaderboardAccountXp(rowJArray).ConfigureAwait(false);
        return result;
    }

    private async System.Threading.Tasks.Task AddLeaderboardAccountXp(Newtonsoft.Json.Linq.JArray rows)
    {
        const int batchSize = 8;
        const int lookupBudgetMs = 1500;

        try
        {
            using (var budget = new System.Threading.CancellationTokenSource())
            {
                var deadline = System.Threading.Tasks.Task.Delay(lookupBudgetMs, budget.Token);
                try
                {
                    for (int start = 0; start < rows.Count && !deadline.IsCompleted; start += batchSize)
                    {
                        int count = System.Math.Min(batchSize, rows.Count - start);
                        var lookups = new System.Threading.Tasks.Task<int?>[count];

                        for (int i = 0; i < count; i++)
                            lookups[i] = ReadLeaderboardAccountXp((string)rows[start + i]["PlayerInfo"]["AccountId"]);

                        var batch = System.Threading.Tasks.Task.WhenAll(lookups);
                        await System.Threading.Tasks.Task.WhenAny(batch, deadline);

                        // Only the response writer updates JSON. Late callbacks cannot change it.
                        for (int i = 0; i < count; i++)
                        {
                            if (lookups[i].Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
                                continue;

                            int? accountXp = lookups[i].Result;
                            if (!accountXp.HasValue) continue;

                            var playerInfo = (Newtonsoft.Json.Linq.JObject)rows[start + i]["PlayerInfo"];
                            if (accountXp.Value >= 0)
                            {
                                playerInfo["AccountXP"] = accountXp.Value;
                            }
                            else
                            {
                                // The account exists without AccountXP. Discard its stale snapshot.
                                RemoveSnapshotAccountXp(playerInfo["ProfileFlexData"]);
                                RemoveSnapshotAccountXp(playerInfo["AvatarFlexData"]);
                            }
                        }
                    }
                }
                finally
                {
                    budget.Cancel();
                }
            }
        }
        catch (System.Exception ex)
        {
            LogLeaderboardFailure("account XP", ex);
        }
    }

    private System.Threading.Tasks.Task<int?> ReadLeaderboardAccountXp(string accountId)
    {
        var completion = new System.Threading.Tasks.TaskCompletionSource<int?>(
            System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        if (string.IsNullOrEmpty(accountId))
        {
            completion.SetResult(null);
            return completion.Task;
        }

        try
        {
            UserManager.Get(accountId, targetUser =>
            {
                int? accountXp = null;
                try
                {
                    if (targetUser != null)
                        accountXp = targetUser.ProfileFlexData["Progress"]["AccountXP"].asIntDef(-1);
                }
                catch (System.Exception)
                {
                    // Keep the snapshot when the current profile cannot be read.
                }

                completion.TrySetResult(accountXp);
            });
        }
        catch (System.Exception)
        {
            completion.TrySetResult(null);
        }

        return completion.Task;
    }

    private void RemoveSnapshotAccountXp(Newtonsoft.Json.Linq.JToken data)
    {
        var profile = data as Newtonsoft.Json.Linq.JObject;
        if (profile == null) return;

        var progress = profile["Progress"] as Newtonsoft.Json.Linq.JObject;
        if (progress != null) progress.Remove("AccountXP");

        var stats = profile["Stats"] as Newtonsoft.Json.Linq.JObject;
        if (stats != null) stats.Remove("AccountXP");
    }

    private string GenerateLeaderboardMetaData(User user, long palaceCoinsSpent)
    {
        Newtonsoft.Json.Linq.JObject metaData = new Newtonsoft.Json.Linq.JObject();
        // SetValue takes a float. Keep the exact integer for display.
        metaData["PalaceCoinsSpent"] = palaceCoinsSpent;
        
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

    // ===== Monthly leaderboard cash prizes =====
    // Paste inside EntityCode of Manager>Leaderboard. See README-fa.md.
    // The script compiler is C# 5, so keep this file free of newer syntax.

    // Aban 1405 is the first paid month. Ordinal comparison works on this zero-padded id.
    private const string FirstMonthlyPrizeBoard = "monthly_v6_1405-08";

    // Matches finished at the rollover may still write to the closed board for a moment.
    private const int MonthlyPrizeSettleMinutes = 15;

    // Index 0 is rank 1. The length of this array is also the number of paid ranks.
    private static readonly int[] MonthlyPrizeCash = { 900, 500, 300, 100, 100, 100, 100, 100, 100, 100 };

    // Account ids that must not be paid. They stay unclaimed, so removing an id later pays them.
    private static readonly string[] MonthlyPrizeExcludedAccountIds = { };

    private static readonly object MonthlyPrizeGate = new object();

    // Called by the congratulations panel's claim button. Pays every unclaimed prize.
    [RPC]
    public void CollectMonthlyPrizes(RPCResponse response, User user, FlexData request)
    {
        try
        {
            GrantMonthlyPrizes(user, true, (paid) =>
            {
                var result = new Newtonsoft.Json.Linq.JObject();
                result["Status"] = "Success";
                result["MonthlyPrizes"] = paid;
                response.Echo(result);
            });
        }
        catch (System.Exception ex)
        {
            Debug.Log("MonthlyPrize collect: " + ex.Message);
            var error = new Newtonsoft.Json.Linq.JObject();
            error["Status"] = "Error";
            response.Echo(error);
        }
    }

    // payNow false only lists the prizes; nothing is paid or recorded for winners.
    private void GrantMonthlyPrizes(User user, bool payNow, System.Action<Newtonsoft.Json.Linq.JArray> onComplete)
    {
        var granted = new Newtonsoft.Json.Linq.JArray();
        System.Collections.Generic.List<string> boards;

        try
        {
            boards = GetUnclaimedMonthlyPrizeBoards(user);
        }
        catch (System.Exception ex)
        {
            Debug.Log("MonthlyPrize boards: " + ex.Message);
            onComplete(granted);
            return;
        }

        ProcessNextMonthlyPrizeBoard(user, boards, payNow, granted, onComplete);
    }

    private System.Collections.Generic.List<string> GetUnclaimedMonthlyPrizeBoards(User user)
    {
        var boards = new System.Collections.Generic.List<string>();
        System.DateTime settledTime = System.DateTime.UtcNow.AddMinutes(210-MonthlyPrizeSettleMinutes);

        // Prizes never expire: walk back through every closed month down to the first paid one.
        for (int i = 1; ; i++)
        {
            string boardId = GetMonthlyLeaderboardIdForDate(pc.AddMonths(settledTime, -i));

            if (string.CompareOrdinal(boardId, FirstMonthlyPrizeBoard) < 0)
                break;

            if (user.ServerFlexData["MonthlyPrize"][boardId].asStringDef("") == "")
                boards.Add(boardId);
        }

        return boards;
    }

    private void ProcessNextMonthlyPrizeBoard(
        User user,
        System.Collections.Generic.List<string> boards,
        bool payNow,
        Newtonsoft.Json.Linq.JArray granted,
        System.Action<Newtonsoft.Json.Linq.JArray> onComplete)
    {
        if (boards.Count == 0)
        {
            onComplete(granted);
            return;
        }

        string boardId = boards[0];
        boards.RemoveAt(0);

        int advanced = 0;
        System.Action next = () =>
        {
            if (System.Threading.Interlocked.Exchange(ref advanced, 1) == 0)
                ProcessNextMonthlyPrizeBoard(user, boards, payNow, granted, onComplete);
        };

        try
        {
            CustomLeaderboardManager.Get(boardId, (CustomLeaderboard leaderboard) =>
            {
                if (leaderboard == null)
                {
                    // Not marked as claimed: a temporary read failure must not lose the prize.
                    Debug.Log("MonthlyPrize: leaderboard unavailable: " + boardId);
                    next();
                    return;
                }

                try
                {
                    leaderboard.TopList(MonthlyPrizeCash.Length, (rows) =>
                    {
                        try
                        {
                            int rowCount = 0;
                            int myRank = 0;

                            if (rows != null)
                            {
                                foreach (var row in rows)
                                {
                                    rowCount++;
                                    if (rowCount > MonthlyPrizeCash.Length)
                                        break;

                                    if (row.entityId != null && row.entityId.ToString() == user.Id.ToString())
                                    {
                                        myRank = rowCount;
                                        break;
                                    }
                                }
                            }

                            ClaimMonthlyPrize(user, boardId, rowCount, myRank, payNow, granted);
                        }
                        catch (System.Exception ex)
                        {
                            Debug.Log("MonthlyPrize claim: " + boardId + " / " + ex.Message);
                        }

                        next();
                    });
                }
                catch (System.Exception ex)
                {
                    Debug.Log("MonthlyPrize read: " + boardId + " / " + ex.Message);
                    next();
                }
            });
        }
        catch (System.Exception ex)
        {
            Debug.Log("MonthlyPrize get: " + boardId + " / " + ex.Message);
            next();
        }
    }

    private void ClaimMonthlyPrize(
        User user, string boardId, int rowCount, int myRank, bool payNow, Newtonsoft.Json.Linq.JArray granted)
    {
        // An empty result is treated as a failed read, so nothing is recorded.
        if (rowCount == 0)
            return;

        int cash = myRank >= 1 && myRank <= MonthlyPrizeCash.Length ? MonthlyPrizeCash[myRank - 1] : 0;

        if (cash > 0 && System.Array.IndexOf(MonthlyPrizeExcludedAccountIds, user.Id.ToString()) >= 0)
        {
            Debug.Log("MonthlyPrize excluded: " + boardId + " / " + user.Id + " / rank " + myRank);
            return;
        }

        if (!payNow && cash > 0)
        {
            AddMonthlyPrizeEntry(granted, boardId, myRank, cash);
            return;
        }

        lock (MonthlyPrizeGate)
        {
            if (user.ServerFlexData["MonthlyPrize"][boardId].asStringDef("") != "")
                return;

            // Persist the receipt before paying: a commit failure must never allow a second payment.
            string receipt = myRank + ":" + cash;
            user.ServerFlexData["MonthlyPrize"][boardId].asString = receipt;

            var diff = new FlexData();
            diff["MonthlyPrize"][boardId].asString = receipt;
            user.CommitServerFlexData(diff);

            if (cash > 0)
                AddMonthlyPrizeCash(user, cash, "Monthly Leaderboard Rank_" + myRank);
        }

        if (cash > 0)
        {
            Debug.Log("MonthlyPrize paid: " + boardId + " / " + user.Id + " / rank " + myRank + " / cash " + cash);
            AddMonthlyPrizeEntry(granted, boardId, myRank, cash);
        }
    }

    private void AddMonthlyPrizeEntry(Newtonsoft.Json.Linq.JArray list, string boardId, int rank, int cash)
    {
        var prize = new Newtonsoft.Json.Linq.JObject();
        prize["Board"] = boardId;
        prize["Rank"] = rank;
        prize["Cash"] = cash;
        list.Add(prize);
    }

    private void AddMonthlyPrizeCash(User user, int amount, string reason)
    {
        user.Analytics("source_resource", amount, "cash_" + reason);

        lock (CashHistoryGate(user))
        {
            int before = user.ClientFlexData["Resource"]["Cash"].asInt;
            int after = (int)System.Math.Min(int.MaxValue, (long)before + amount);
            RecordCashChange(user, before, after, reason);
        }
    }
    // ===== End of monthly leaderboard cash prizes =====


    private object CashHistoryGate(User user)
    {
        // A bounded set of locks shared by all script assemblies in this process.
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    private string CashCategory(string reason)
    {
        if (reason == "Welcome Gift") return "welcomeGift";
        if (reason == "Promo Code") return "promo";
        if (reason == "Buy Avatar") return "avatar";
        if (reason == "Card Skin") return "cardSkin";
        if (reason == "Throwable") return "throwable";
        if (reason == "Gacha" || reason == "Gacha recovery") return "gacha";
        if (string.IsNullOrEmpty(reason)) return "other";
        var ordinal = System.StringComparison.Ordinal;
        if (reason.StartsWith("Daily Reward Day_", ordinal)) return "dailyReward";
        if (reason.StartsWith("Golden Path level ", ordinal)) return "goldenPath";
        if (reason.StartsWith("Monthly Leaderboard Rank_", ordinal)) return "leaderboard";
        if (reason.StartsWith("WebShop_", ordinal)) return "webPurchase";
        if (reason.StartsWith("Market purchase_", ordinal)) return "marketPurchase";
        if (reason.StartsWith("Exchange ", ordinal)) return "exchange";
        if (reason.StartsWith("ReDeal_", ordinal)) return "redeal";
        if (reason.StartsWith("Buy_", ordinal)) return "booster";
        if (reason.StartsWith("Gacha_", ordinal)) return "gacha";
        if (reason.StartsWith("Chat Pack_", ordinal)) return "chatPack";
        if (reason.StartsWith("Sticker Pack_", ordinal)) return "stickerPack";
        return "other";
    }

    // Call while holding CashHistoryGate, from the balance read through this write.
    private void RecordCashChange(User user, int before, int after, string reason,
        string orderId = null, string product = null, int requested = 0, string refundCategory = null)
    {
        long delta = (long)after - before;
        bool hasOrder = requested > 0 && !string.IsNullOrWhiteSpace(orderId);
        if (delta == 0 && !hasOrder) return;

        const Newtonsoft.Json.Formatting compact = Newtonsoft.Json.Formatting.None;
        var cashHistory = user.ClientFlexData["CashHistory"];
        long utc = CashUnixTime(System.DateTime.UtcNow);
        var summary = new Newtonsoft.Json.Linq.JObject();
        string rawSummary = cashHistory["Summary"].asStringDef("");
        if (!string.IsNullOrEmpty(rawSummary))
        {
            try { summary = Newtonsoft.Json.Linq.JObject.Parse(rawSummary); }
            catch (Newtonsoft.Json.JsonException) { }
        }
        long since = CashReadTime(summary["t"] ?? summary["sinceUtc"]);
        var earned = CashReadTotals(summary, "e", "earned");
        var spent = CashReadTotals(summary, "s", "spent");
        var refunded = CashReadTotals(summary, "r", "refunded");
        var grants = CashReadGrants(summary);
        if (delta != 0)
        {
            var totals = delta < 0 ? spent : (refundCategory == null ? earned : refunded);
            string key = CashCategoryKey(refundCategory ?? CashCategory(reason));
            totals[key] = CashAmountToken(CashAmount(totals[key]), System.Math.Abs(delta));
        }

        if (hasOrder)
        {
            int channel = CashCategory(reason) == "webPurchase" ? 1 : 0;
            long previousCredited = 0;
            long previousRequested = 0;
            foreach (var token in grants)
            {
                var item = token as Newtonsoft.Json.Linq.JArray;
                if (item == null || item.Count < 5 || (string)item[0] != orderId ||
                    (string)item[1] != product || (int)item[4] != channel) continue;
                previousCredited = CashAmount(item[3]);
                previousRequested = item.Count > 5 ? CashAmount(item[5]) : previousCredited;
                item.Remove();
                break;
            }
            grants.Add(CashGrant(orderId, product, utc, channel,
                CashAmountToken(previousCredited, System.Math.Max(0L, delta)),
                CashAmountToken(previousRequested, requested)));
        }

        while (grants.Count > 5) grants.RemoveAt(0);
        var output = new Newtonsoft.Json.Linq.JObject { { "t", since == 0 ? utc : since } };
        if (earned.Count > 0) output["e"] = earned;
        if (spent.Count > 0) output["s"] = spent;
        if (refunded.Count > 0) output["r"] = refunded;
        if (grants.Count > 0) output["p"] = grants;
        string summaryJson = output.ToString(compact);
        if (delta != 0)
        {
            var recent = new Newtonsoft.Json.Linq.JArray();
            string rawRecent = cashHistory["Recent"].asStringDef("");
            if (!string.IsNullOrEmpty(rawRecent))
            {
                try { recent = Newtonsoft.Json.Linq.JArray.Parse(rawRecent); }
                catch (Newtonsoft.Json.JsonException) { }
            }
            var lastChange = new Newtonsoft.Json.Linq.JObject
            {
                { "before", before }, { "after", after }, { "reason", reason }
            };
            var recentOutput = new Newtonsoft.Json.Linq.JArray();
            for (int i = System.Math.Max(0, recent.Count - 9); i < recent.Count; i++)
            {
                var item = recent[i] as Newtonsoft.Json.Linq.JObject;
                if (item == null)
                {
                    if (recent[i] is Newtonsoft.Json.Linq.JArray) recentOutput.Add(recent[i]);
                    continue;
                }
                if (item["before"] == null || item["after"] == null) continue;
                long previousBefore = (long)item["before"];
                recentOutput.Add(new Newtonsoft.Json.Linq.JArray(CashReadTime(item["utc"]), previousBefore,
                    (long)item["after"] - previousBefore, (string)item["reason"]));
            }
            recentOutput.Add(new Newtonsoft.Json.Linq.JArray(utc, before, delta, reason));
            string recentJson = recentOutput.ToString(compact);

            user.ClientFlexData["Resource"]["Cash"].asInt = after;
            cashHistory["Recent"].asString = recentJson;
            user.ClientFlexData["Resource"]["CashChange"].asString = lastChange.ToString(compact);
        }
        cashHistory["Summary"].asString = summaryJson;
    }

    private long CashUnixTime(System.DateTime utc)
    {
        var epoch = new System.DateTime(1970, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
        return (utc.Ticks - epoch.Ticks) / System.TimeSpan.TicksPerSecond;
    }

    private long CashReadTime(Newtonsoft.Json.Linq.JToken value)
    {
        if (value == null) return 0;
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.Integer) return CashAmount(value);
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.Date)
            return CashUnixTime(((System.DateTimeOffset)value).UtcDateTime);
        System.DateTimeOffset parsed;
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.String &&
            System.DateTimeOffset.TryParse((string)value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out parsed))
            return CashUnixTime(parsed.UtcDateTime);
        return 0;
    }

    private string CashCategoryKey(string category)
    {
        switch (category)
        {
            case "welcomeGift": return "w";
            case "promo": return "p";
            case "avatar": return "a";
            case "cardSkin": return "s";
            case "throwable": return "t";
            case "gacha": return "g";
            case "dailyReward": return "d";
            case "goldenPath": return "h";
            case "leaderboard": return "l";
            case "webPurchase": return "b";
            case "marketPurchase": return "m";
            case "exchange": return "e";
            case "redeal": return "r";
            case "booster": return "u";
            case "chatPack": return "c";
            case "stickerPack": return "k";
            default: return "o";
        }
    }

    private Newtonsoft.Json.Linq.JObject CashReadTotals(Newtonsoft.Json.Linq.JObject summary, string key, string oldKey)
    {
        var current = summary[key] as Newtonsoft.Json.Linq.JObject;
        if (current != null) return current;
        var totals = new Newtonsoft.Json.Linq.JObject();
        var old = summary[oldKey] as Newtonsoft.Json.Linq.JObject;
        if (old == null) return totals;
        foreach (var item in old.Properties())
        {
            long amount = CashAmount(item.Value);
            if (amount == 0) continue;
            string category = CashCategoryKey(item.Name);
            totals[category] = CashAmountToken(CashAmount(totals[category]), amount);
        }
        return totals;
    }

    private Newtonsoft.Json.Linq.JArray CashReadGrants(Newtonsoft.Json.Linq.JObject summary)
    {
        var current = summary["p"] as Newtonsoft.Json.Linq.JArray;
        if (current != null) return current;
        var grants = new Newtonsoft.Json.Linq.JArray();
        var old = summary["purchaseGrants"] as Newtonsoft.Json.Linq.JArray;
        if (old == null) return grants;
        for (int i = System.Math.Max(0, old.Count - 5); i < old.Count; i++)
        {
            var item = old[i] as Newtonsoft.Json.Linq.JObject;
            if (item == null || item["requested"] == null || item["credited"] == null) continue;
            grants.Add(CashGrant((string)item["orderId"], (string)item["product"], CashReadTime(item["utc"]),
                (string)item["channel"] == "webPurchase" ? 1 : 0, item["credited"], item["requested"]));
        }
        return grants;
    }

    private Newtonsoft.Json.Linq.JArray CashGrant(string orderId, string product, long utc, int channel,
        Newtonsoft.Json.Linq.JToken credited, Newtonsoft.Json.Linq.JToken requested)
    {
        var grant = new Newtonsoft.Json.Linq.JArray(orderId, product, utc, credited, channel);
        if (CashAmount(credited) != CashAmount(requested)) grant.Add(requested);
        return grant;
    }

    private long CashAmount(Newtonsoft.Json.Linq.JToken value)
    {
        long amount;
        return value != null && long.TryParse(value.ToString(), out amount) && amount > 0 ? amount : 0;
    }

    private Newtonsoft.Json.Linq.JValue CashAmountToken(long previous, long amount)
    {
        long next = previous + System.Math.Min(long.MaxValue - previous, amount);
        return next <= 9007199254740991L
            ? new Newtonsoft.Json.Linq.JValue(next)
            : new Newtonsoft.Json.Linq.JValue(next.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

}
