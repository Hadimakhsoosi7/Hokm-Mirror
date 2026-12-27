using System;
using System.Collections.Generic;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Tetra.Data;

namespace Tetra
{
    // ساختار داده‌ای برای نگهداری اطلاعات هر ردیف از لیدربرد
    [Serializable]
    public class LeaderboardRow
    {
        public int Rank;
        public int Delta;
        public long Score;
        public string AccountId;
        public string UniqueId;
        public string Nickname;
        public int? AccountXp;

        // صرفاً داده‌های نمایشی آواتار برای خواندن از سرور
        public string AvatarFlexData;
    }

    [Serializable]
    public class ClanLeaderboardRow
    {
        public int Rank;
        public int Delta;
        public int Score;
        public string ClanId;
        public string UniqueId;
        public string Name;
        public int EmblemIndex;
    }

    internal sealed class LeaderboardPage<T> : List<T>
    {
        public const int Size = 50;
        public int Number = 1;
        public string BoardId;
        public int Total;
        public Action<int, Action<LeaderboardPage<T>>> Load;

        public void ReadHeader(JObject json)
        {
            BoardId = (string)json["LeaderboardId"];
            Total = Math.Max(Count, (int?)json["TotalRows"] ?? 0);
        }
    }

    public class LeaderboardManager : MonoBehaviour
    {
        public static LeaderboardManager Instance { get; private set; }

        // لیست لیدربرد فعلی و رویداد مربوط به آپدیت آن
        public List<LeaderboardRow> Rows { get; private set; } = new List<LeaderboardRow>();
        public LeaderboardRow MyRow { get; private set; }
        private int currentVersion;
        private int previousVersion;
        public event Action OnLeaderboardUpdated;

        public IReadOnlyList<LeaderboardRow> RichRows { get; private set; } = Array.Empty<LeaderboardRow>();
        public LeaderboardRow MyRichRow { get; private set; }
        public event Action OnRichLeaderboardUpdated;
        private int richRequestVersion;

        public IReadOnlyList<LeaderboardRow> PalaceLikesRows { get; private set; } = Array.Empty<LeaderboardRow>();
        public LeaderboardRow MyPalaceLikesRow { get; private set; }
        public event Action OnPalaceLikesLeaderboardUpdated;
        private int palaceLikesRequestVersion;

        // لیست 3 نفر برتر دوره قبل و رویداد مربوط به آپدیت آن
        public List<LeaderboardRow> PreviousTop3Rows { get; private set; } = new List<LeaderboardRow>();
        public event Action OnPreviousTop3Updated;

        // Weekly clan board (entity Manager>ClanWeeklyLeaderboard)
        public List<ClanLeaderboardRow> ClanRows { get; private set; } = new List<ClanLeaderboardRow>();
        public ClanLeaderboardRow MyClanRow { get; private set; }
        public event Action OnClanLeaderboardUpdated;
        public List<ClanLeaderboardRow> PreviousClanTop3Rows { get; private set; } = new List<ClanLeaderboardRow>();
        public event Action OnPreviousClanTop3Updated;

        private void Awake()
        {
            // پیاده‌سازی صحیح الگوی Singleton برای جلوگیری از ایجاد چند نمونه در صحنه
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// دریافت لیدربرد فعلی از سرور
        /// </summary>
        /// <param name="boardType">نوع لیدربرد (مثلا monthly یا weekly)</param>
        public void FetchLeaderboard(string boardType = "monthly")
        {
            int version = Interlocked.Increment(ref currentVersion);
            var rows = new LeaderboardPage<LeaderboardRow>();
            SendLeaderboardRequest(boardType, rows, mine =>
            {
                if (version != Volatile.Read(ref currentVersion)) return;
                Rows = rows;
                MyRow = mine;
                OnLeaderboardUpdated?.Invoke();
            }, -1);
        }

        public void FetchRichLeaderboard()
        {
            int version = Interlocked.Increment(ref richRequestVersion);
            var rows = new LeaderboardPage<LeaderboardRow>();
            SendLeaderboardRequest("rich", rows, mine =>
            {
                if (version != Volatile.Read(ref richRequestVersion)) return;
                RichRows = rows;
                MyRichRow = mine;
                OnRichLeaderboardUpdated?.Invoke();
            }, -1);
        }

        public void FetchPalaceLikesLeaderboard()
        {
            int version = Interlocked.Increment(ref palaceLikesRequestVersion);
            var rows = new LeaderboardPage<LeaderboardRow>();
            SendLeaderboardRequest("palace_likes", rows, mine =>
            {
                if (version != Volatile.Read(ref palaceLikesRequestVersion)) return;
                PalaceLikesRows = rows;
                MyPalaceLikesRow = mine;
                OnPalaceLikesLeaderboardUpdated?.Invoke();
            }, -1);
        }

        /// <summary>
        /// دریافت 3 نفر برتر از لیدربرد دوره گذشته
        /// </summary>
        /// <param name="period">دوره زمانی (مثلا monthly)</param>
        public void FetchPreviousTop3(string period = "monthly")
        {
            string requestType = "previous_" + period;
            // ارسال درخواست با محدودیت خواندن نهایتاً 3 ردیف
            int version = Interlocked.Increment(ref previousVersion);
            var rows = new LeaderboardPage<LeaderboardRow>();
            SendLeaderboardRequest(requestType, rows, _ =>
            {
                if (version != Volatile.Read(ref previousVersion)) return;
                PreviousTop3Rows = rows;
                OnPreviousTop3Updated?.Invoke();
            }, 3);
        }

        public void FetchClanLeaderboard()
        {
            int version = Interlocked.Increment(ref currentVersion);
            var rows = new LeaderboardPage<ClanLeaderboardRow>();
            SendClanRequest("clan_weekly", rows, mine =>
            {
                if (version != Volatile.Read(ref currentVersion)) return;
                ClanRows = rows;
                MyClanRow = mine;
                OnClanLeaderboardUpdated?.Invoke();
            }, -1);
        }

        public void FetchPreviousClanTop3()
        {
            int version = Interlocked.Increment(ref previousVersion);
            var rows = new LeaderboardPage<ClanLeaderboardRow>();
            SendClanRequest("previous_clan_weekly", rows, _ =>
            {
                if (version != Volatile.Read(ref previousVersion)) return;
                PreviousClanTop3Rows = rows;
                OnPreviousClanTop3Updated?.Invoke();
            }, 3);
        }

        private void SendClanRequest(string requestType, LeaderboardPage<ClanLeaderboardRow> targetList, Action<ClanLeaderboardRow> onComplete, int maxRows)
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.ClanWeeklyLeaderboard, ServerEntities.Manager);
            if (entity == null)
            {
                GameLog.LogWarning("[LeaderboardManager] Entity 'ClanWeeklyLeaderboard/Manager' not found!");
                onComplete(null);
                return;
            }

            FlexData requestData = new FlexData();
            requestData["Type"].asString = requestType;

            requestData["Page"].asInt = targetList.Number;
            if (maxRows == -1 && targetList.Number == 1)
            {
                targetList.Load = (number, receive) =>
                {
                    var next = new LeaderboardPage<ClanLeaderboardRow> { Number = number };
                    SendClanRequest(requestType, next, _ => receive(next), -1);
                };
            }

            entity.RPC("Global", (RPCCallBack cb) =>
            {
                ClanLeaderboardRow mine = null;
                if (!cb.Success || string.IsNullOrEmpty(cb.Value))
                {
                    GameLog.LogWarning($"[LeaderboardManager] Clan RPC failed or empty for type: {requestType}");
                    onComplete(null);
                    return;
                }

                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (json["rows"] is JArray rowsArray)
                    {
                        int count = maxRows == -1 ? rowsArray.Count : Mathf.Min(rowsArray.Count, maxRows);
                        for (int i = 0; i < count; i++)
                        {
                            var parsed = ParseClanRow(rowsArray[i] as JObject);
                            if (parsed != null) targetList.Add(parsed);
                        }
                    }
                    targetList.ReadHeader(json);
                    if (targetList.Number == 1 && maxRows == -1 && json["rows"] is JArray && (string)json["Status"] != "Error")
                        mine = ParseClanRow(json["MyClan"] as JObject) ?? UnrankedClan();
                }
                catch (Exception e)
                {
                    Debug.LogError($"[LeaderboardManager] Clan JSON Parse Error: {e.Message}");
                }
                finally
                {
                    onComplete(mine);
                }
            }, requestData);
        }

        private static ClanLeaderboardRow UnrankedClan()
        {
            if (!TetraServer.Clan.Exist || TetraServer.Clan.Members == null) return null;
            foreach (var member in TetraServer.Clan.Members)
            {
                if (member.AccountId == TetraServer.AccountId && (int)member.Access <= 2)
                    return new ClanLeaderboardRow { ClanId = TetraServer.Clan.ClanId, Name = TetraServer.Clan.Name };
            }
            return null;
        }

        private static ClanLeaderboardRow ParseClanRow(JObject row)
        {
            JObject info = row?["ClanInfo"] as JObject;
            if (info == null) return null;
            return new ClanLeaderboardRow
            {
                Rank = row["Rank"]?.Value<int>() ?? 0,
                Delta = row["Delta"]?.Value<int>() ?? 0,
                Score = row["Score"]?.Value<int>() ?? 0,
                ClanId = info["ClanId"]?.ToString() ?? "",
                UniqueId = info["UniqueId"]?.ToString() ?? "",
                Name = info["Name"]?.ToString() ?? "",
                EmblemIndex = info["EmblemIndex"]?.Value<int>() ?? 0
            };
        }

        /// <summary>
        /// متد متمرکز برای ارسال درخواست RPC و پردازش داده‌های لیدربرد (جلوگیری از تکرار کد)
        /// </summary>
        /// <param name="requestType">نوع درخواست ارسالی به سرور</param>
        /// <param name="targetList">لیستی که باید اطلاعات در آن پر شود</param>
        /// <param name="onCompleteEvent">رویدادی که بعد از پایان کار باید فراخوانی شود</param>
        /// <param name="maxRows">حداکثر تعداد ردیف برای خواندن (اگر -1 باشد، همه را می‌خواند)</param>
        private void SendLeaderboardRequest(string requestType, LeaderboardPage<LeaderboardRow> targetList, Action<LeaderboardRow> onCompleteEvent, int maxRows)
        {
            // دریافت انتیتی لیدربرد از سمت کلاینت SDK
            Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Leaderboard, ServerEntities.Manager);
            if (entity == null)
            {
                GameLog.LogWarning("[LeaderboardManager] Entity 'Leaderboard/Manager' not found!");
                onCompleteEvent(null);
                return;
            }

            // آماده‌سازی دیتای درخواست
            FlexData requestData = new FlexData();
            requestData["Type"].asString = requestType;

            string accountId = TetraServer.AccountId;
            // فراخوانی متد سمت سرور
            requestData["Page"].asInt = targetList.Number;
            if (maxRows == -1 && targetList.Number == 1)
            {
                targetList.Load = (number, receive) =>
                {
                    var next = new LeaderboardPage<LeaderboardRow> { Number = number };
                    SendLeaderboardRequest(requestType, next, _ => receive(next), -1);
                };
            }

            entity.RPC("Global", (RPCCallBack cb) =>
            {
                LeaderboardRow mine = null;

                if (!cb.Success || string.IsNullOrEmpty(cb.Value))
                {
                    GameLog.LogWarning($"[LeaderboardManager] RPC Failed or empty value for type: {requestType}");
                    onCompleteEvent(null);
                    return;
                }

                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    if ((string)json["Status"] == "Error") return;
                    if ((requestType == "palace_likes" || requestType == "rich") && (string)json["Type"] != requestType)
                    {
                        GameLog.LogWarning($"[LeaderboardManager] {requestType} is not available on this server.");
                        return;
                    }
                    JArray rowsArray = json["rows"] as JArray;

                    if (rowsArray != null)
                    {
                        // تعیین تعداد ردیف‌هایی که باید خوانده شوند
                        int count = maxRows == -1 ? rowsArray.Count : Mathf.Min(rowsArray.Count, maxRows);

                        for (int i = 0; i < count; i++)
                        {
                            JObject row = rowsArray[i] as JObject;
                            JObject info = row?["PlayerInfo"] as JObject;

                            if (info == null) continue;

                            int? accountXp = int.TryParse(info["AccountXP"]?.ToString(), out int xp) && xp >= 0 ? (int?)xp : null;
                            JToken avatarData = info["AvatarFlexData"];
                            if (avatarData == null || avatarData.Type == JTokenType.Null)
                                avatarData = info["ProfileFlexData"];
                            targetList.Add(new LeaderboardRow
                            {
                                Rank = row["Rank"]?.Value<int>() ?? 0,
                                Delta = row["Delta"]?.Value<int>() ?? 0,
                                Score = row["Score"]?.Value<long>() ?? 0,
                                AccountId = info["AccountId"]?.ToString() ?? "",
                                UniqueId = info["UniqueId"]?.ToString() ?? "",
                                Nickname = info["Nickname"]?.ToString() ?? "Unknown",
                                AccountXp = accountXp,
                                AvatarFlexData = avatarData?.ToString() ?? "{}"
                            });
                        }
                        targetList.ReadHeader(json);
                        if (targetList.Number == 1 && maxRows == -1 && !string.IsNullOrEmpty(accountId) && accountId == TetraServer.AccountId)
                            mine = ResolveMyRow(targetList, json, accountId);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[LeaderboardManager] JSON Parse Error: {e.Message}");
                }
                finally
                {
                    // در هر صورت (موفقیت یا خطا در پردازش) رویداد آپدیت UI فراخوانی شود
                    onCompleteEvent(mine);
                }

            }, requestData);
        }

        private static LeaderboardRow ResolveMyRow(List<LeaderboardRow> rows, JObject json, string accountId)
        {
            // Return the same instance so the view can pin the ranked row in its original slot.
            var listed = rows.Find(row => row.AccountId == accountId);
            if (listed != null) return listed;

            var mine = new LeaderboardRow { AccountId = accountId, Nickname = ProfileManager.Nickname };
            if (long.TryParse((string)json["MyScore"], out long score)) mine.Score = score;
            if (int.TryParse((string)json["MyRank"], out int rank) && rank > 0)
            {
                mine.Rank = rank;
                if (int.TryParse((string)json["MyDelta"], out int delta)) mine.Delta = delta;
            }
            return mine;
        }
    }
}
