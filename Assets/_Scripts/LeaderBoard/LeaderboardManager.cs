using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Tetra.Data;

namespace Tetra
{
    [Serializable]
    public class LeaderboardRow
    {
        public int Rank;
        public int Delta;
        public int Score;
        public string AccountId;
        public string UniqueId;
        public string Nickname;
        public string AvatarFlexData;
    }

    public class LeaderboardManager : MonoBehaviour
    {
        public static LeaderboardManager Instance { get; private set; }

        // لیست لیدربرد فعلی
        public List<LeaderboardRow> Rows { get; private set; } = new List<LeaderboardRow>();
        public event Action OnLeaderboardUpdated;

        // ---> جدید: لیست 3 نفر برتر دوره قبل
        public List<LeaderboardRow> PreviousTop3Rows { get; private set; } = new List<LeaderboardRow>();
        public event Action OnPreviousTop3Updated;

        private void Awake()
        {
            Instance = this;
        }

        // گرفتن لیدربرد فعلی
        public void FetchLeaderboard(string boardType = "monthly")
        {
            Entity entity = TetraServer.EntityManager.GetEntity("Leaderboard", "Manager");
            if (entity == null) return;

            FlexData requestData = new FlexData();
            requestData["Type"].asString = boardType;

            entity.RPC("Global", (RPCCallBack cb) =>
            {
                if (!cb.Success || string.IsNullOrEmpty(cb.Value))
                {
                    Rows.Clear();
                    OnLeaderboardUpdated?.Invoke();
                    return;
                }

                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    JArray rowsArray = json["rows"] as JArray;

                    Rows.Clear();
                    if (rowsArray != null)
                    {
                        foreach (JObject row in rowsArray)
                        {
                            JObject info = row["PlayerInfo"] as JObject;
                            if (info == null) continue;

                            Rows.Add(new LeaderboardRow
                            {
                                Rank = row["Rank"]?.Value<int>() ?? 0,
                                Delta = row["Delta"]?.Value<int>() ?? 0,
                                Score = row["Score"]?.Value<int>() ?? 0,
                                AccountId = info["AccountId"]?.ToString() ?? "",
                                UniqueId = info["UniqueId"]?.ToString() ?? "",
                                Nickname = info["Nickname"]?.ToString() ?? "Unknown",
                                AvatarFlexData = info["AvatarFlexData"]?.ToString() ?? "{}"
                            });
                        }
                    }
                    OnLeaderboardUpdated?.Invoke();
                }
                catch (Exception e) { Debug.LogError(e.Message); }
            }, requestData);
        }

        // ---> جدید: گرفتن 3 نفر برتر دوره گذشته
        public void FetchPreviousTop3(string period = "monthly")
        {
            string requestType = "previous_" + period;
            Entity entity = TetraServer.EntityManager.GetEntity("Leaderboard", "Manager");
            if (entity == null) return;

            FlexData requestData = new FlexData();
            requestData["Type"].asString = requestType;

            entity.RPC("Global", (RPCCallBack cb) =>
            {
                if (!cb.Success || string.IsNullOrEmpty(cb.Value))
                {
                    PreviousTop3Rows.Clear();
                    OnPreviousTop3Updated?.Invoke();
                    return;
                }

                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    JArray rowsArray = json["rows"] as JArray;

                    PreviousTop3Rows.Clear();
                    if (rowsArray != null)
                    {
                        // فقط 3 نفر اول رو میخونیم
                        int count = Mathf.Min(rowsArray.Count, 3);
                        for (int i = 0; i < count; i++)
                        {
                            JObject row = rowsArray[i] as JObject;
                            JObject info = row["PlayerInfo"] as JObject;
                            if (info == null) continue;

                            PreviousTop3Rows.Add(new LeaderboardRow
                            {
                                Rank = row["Rank"]?.Value<int>() ?? 0,
                                Delta = row["Delta"]?.Value<int>() ?? 0,
                                Score = row["Score"]?.Value<int>() ?? 0,
                                AccountId = info["AccountId"]?.ToString() ?? "",
                                UniqueId = info["UniqueId"]?.ToString() ?? "",
                                Nickname = info["Nickname"]?.ToString() ?? "Unknown",
                                AvatarFlexData = info["AvatarFlexData"]?.ToString() ?? "{}"
                            });
                        }
                    }
                    OnPreviousTop3Updated?.Invoke();
                }
                catch (Exception e) { Debug.LogError(e.Message); }
            }, requestData);
        }
    }
}