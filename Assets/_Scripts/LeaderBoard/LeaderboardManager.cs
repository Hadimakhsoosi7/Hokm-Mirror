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

    public class LeaderboardManager : MonoBehaviour
    {
        public static LeaderboardManager Instance { get; private set; }

        // لیست لیدربرد فعلی و رویداد مربوط به آپدیت آن
        public List<LeaderboardRow> Rows { get; private set; } = new List<LeaderboardRow>();
        public event Action OnLeaderboardUpdated;

        public IReadOnlyList<LeaderboardRow> RichRows { get; private set; } = Array.Empty<LeaderboardRow>();
        public event Action OnRichLeaderboardUpdated;
        private int richRequestVersion;

        public IReadOnlyList<LeaderboardRow> PalaceLikesRows { get; private set; } = Array.Empty<LeaderboardRow>();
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
            // ارسال درخواست بدون محدودیت تعداد (-1 یعنی همه ردیف‌های دریافتی خوانده شوند)
            SendLeaderboardRequest(boardType, Rows, OnLeaderboardUpdated, -1);
        }

        public void FetchRichLeaderboard()
        {
            int version = Interlocked.Increment(ref richRequestVersion);
            var rows = new List<LeaderboardRow>();
            SendLeaderboardRequest("rich", rows, () =>
            {
                if (version != Volatile.Read(ref richRequestVersion)) return;
                RichRows = rows;
                OnRichLeaderboardUpdated?.Invoke();
            }, -1);
        }

        public void FetchPalaceLikesLeaderboard()
        {
            int version = Interlocked.Increment(ref palaceLikesRequestVersion);
            var rows = new List<LeaderboardRow>();
            SendLeaderboardRequest("palace_likes", rows, () =>
            {
                if (version != Volatile.Read(ref palaceLikesRequestVersion)) return;
                PalaceLikesRows = rows;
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
            SendLeaderboardRequest(requestType, PreviousTop3Rows, OnPreviousTop3Updated, 3);
        }

        public void FetchClanLeaderboard()
        {
            SendClanRequest("clan_weekly", ClanRows, true, OnClanLeaderboardUpdated, -1);
        }

        public void FetchPreviousClanTop3()
        {
            SendClanRequest("previous_clan_weekly", PreviousClanTop3Rows, false, OnPreviousClanTop3Updated, 3);
        }

        private void SendClanRequest(string requestType, List<ClanLeaderboardRow> targetList, bool readMyClan, Action onComplete, int maxRows)
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.ClanWeeklyLeaderboard, ServerEntities.Manager);
            if (entity == null)
            {
                GameLog.LogWarning("[LeaderboardManager] Entity 'ClanWeeklyLeaderboard/Manager' not found!");
                targetList.Clear();
                if (readMyClan) MyClanRow = null;
                onComplete?.Invoke();
                return;
            }

            FlexData requestData = new FlexData();
            requestData["Type"].asString = requestType;

            entity.RPC("Global", (RPCCallBack cb) =>
            {
                targetList.Clear();
                if (readMyClan) MyClanRow = null;

                if (!cb.Success || string.IsNullOrEmpty(cb.Value))
                {
                    GameLog.LogWarning($"[LeaderboardManager] Clan RPC failed or empty for type: {requestType}");
                    onComplete?.Invoke();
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
                    if (readMyClan) MyClanRow = ParseClanRow(json["MyClan"] as JObject);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[LeaderboardManager] Clan JSON Parse Error: {e.Message}");
                }
                finally
                {
                    onComplete?.Invoke();
                }
            }, requestData);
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
        private void SendLeaderboardRequest(string requestType, List<LeaderboardRow> targetList, Action onCompleteEvent, int maxRows)
        {
            // دریافت انتیتی لیدربرد از سمت کلاینت SDK
            Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Leaderboard, ServerEntities.Manager);
            if (entity == null)
            {
                GameLog.LogWarning("[LeaderboardManager] Entity 'Leaderboard/Manager' not found!");
                targetList.Clear();
                onCompleteEvent?.Invoke();
                return;
            }

            // آماده‌سازی دیتای درخواست
            FlexData requestData = new FlexData();
            requestData["Type"].asString = requestType;

            // فراخوانی متد سمت سرور
            entity.RPC("Global", (RPCCallBack cb) =>
            {
                // پاکسازی لیست هدف قبل از پر کردن مجدد
                targetList.Clear();

                if (!cb.Success || string.IsNullOrEmpty(cb.Value))
                {
                    GameLog.LogWarning($"[LeaderboardManager] RPC Failed or empty value for type: {requestType}");
                    onCompleteEvent?.Invoke();
                    return;
                }

                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (requestType == "palace_likes" && (string)json["Type"] != "palace_likes")
                    {
                        GameLog.LogWarning("[LeaderboardManager] Palace likes leaderboard is not available on this server.");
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
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[LeaderboardManager] JSON Parse Error: {e.Message}");
                }
                finally
                {
                    // در هر صورت (موفقیت یا خطا در پردازش) رویداد آپدیت UI فراخوانی شود
                    onCompleteEvent?.Invoke();
                }

            }, requestData);
        }
    }
}
