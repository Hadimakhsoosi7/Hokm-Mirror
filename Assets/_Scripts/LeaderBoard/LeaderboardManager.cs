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
        public string UniqueId; // <--- جدید: اضافه شدن متغیر
        public string Nickname;
        public string AvatarFlexData;
    }

    public class LeaderboardManager : MonoBehaviour
    {
        public static LeaderboardManager Instance { get; private set; }
        public List<LeaderboardRow> Rows { get; private set; } = new List<LeaderboardRow>();

        public event Action OnLeaderboardUpdated;

        private void Awake()
        {
            Instance = this;
            Debug.Log("[Leaderboard] Manager initialized");
        }

        public void FetchLeaderboard(string boardType = "monthly")
        {
            Debug.Log($"[Leaderboard] FetchLeaderboard called for type: {boardType}");

            Entity entity = TetraServer.EntityManager.GetEntity("Leaderboard", "Manager");

            if (entity == null)
            {
                Debug.LogError("[Leaderboard] Entity not found! Check entity name='Leaderboard', group='Manager'");
                return;
            }

            FlexData requestData = new FlexData();
            requestData["Type"].asString = boardType;

            entity.RPC("Global", (RPCCallBack cb) =>
            {
                Debug.Log($"[Leaderboard] RPC response — Success: {cb.Success}, Error: {cb.Error}");
                Debug.Log($"[Leaderboard] Raw Value: {cb.Value}");

                if (!cb.Success)
                {
                    Debug.LogError("[Leaderboard] RPC failed: " + cb.Error);
                    return;
                }

                if (string.IsNullOrEmpty(cb.Value))
                {
                    Debug.LogWarning("[Leaderboard] RPC returned empty value");
                    Rows.Clear();
                    OnLeaderboardUpdated?.Invoke();
                    return;
                }

                try
                {
                    JObject json = JObject.Parse(cb.Value);
                    JArray rowsArray = json["rows"] as JArray;

                    if (rowsArray == null)
                    {
                        Debug.LogWarning($"[Leaderboard] 'rows' key not found or not array. Keys: {string.Join(", ", json.Properties())}");
                        Rows.Clear();
                        OnLeaderboardUpdated?.Invoke();
                        return;
                    }

                    Debug.Log($"[Leaderboard] Received {rowsArray.Count} rows");

                    Rows.Clear();

                    foreach (JObject row in rowsArray)
                    {
                        JObject info = row["PlayerInfo"] as JObject;

                        if (info == null)
                        {
                            Debug.LogWarning($"[Leaderboard] Row missing 'PlayerInfo': {row}");
                            continue;
                        }

                        Rows.Add(new LeaderboardRow
                        {
                            Rank = row["Rank"]?.Value<int>() ?? 0,
                            Delta = row["Delta"]?.Value<int>() ?? 0,
                            Score = row["Score"]?.Value<int>() ?? 0,
                            AccountId = info["AccountId"]?.ToString() ?? "",
                            UniqueId = info["UniqueId"]?.ToString() ?? "", // <--- جدید: خواندن آیدی از دیتای دریافتی
                            Nickname = info["Nickname"]?.ToString() ?? "Unknown",
                            AvatarFlexData = info["AvatarFlexData"]?.ToString() ?? "{}"
                        });
                    }

                    Debug.Log($"[Leaderboard] Parsed {Rows.Count} rows successfully");
                    OnLeaderboardUpdated?.Invoke();
                }
                catch (Exception e)
                {
                    Debug.LogError($"[Leaderboard] Parse error: {e.Message}\n{e.StackTrace}");
                }
            }, requestData);
        }
    }
}