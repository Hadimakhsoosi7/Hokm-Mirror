using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;

public static class TableConfigManager
{
    private const string ENTITY_NAME = "TablesConfig";
    private const string ENTITY_GROUP = "Manager";
    private const string ACTIVE_MODE_REWARD_KEY = "ActiveTableRewardConfig";

    [Serializable]
    private class ActiveModeRewardConfig
    {
        public string modeName;
        public int rewardAmount;
        public int xpReward;
        public int winTrophy;
        public int winTrophyMin = -1;
        public int winTrophyMax = -1;
        public bool hasSettlementRewards;
        public int loseTrophyPenalty;
        public CurrencyType rewardType;
    }

    // لیست میزهای دریافت شده از سرور
    public static List<GameModeConfig> LoadedModes { get; private set; } = new List<GameModeConfig>();

    public static void SaveActiveMode(GameModeConfig mode)
    {
        if (mode == null || string.IsNullOrEmpty(mode.modeName)) return;

        var snapshot = new ActiveModeRewardConfig
        {
            modeName = mode.modeName,
            rewardAmount = mode.rewardAmount,
            xpReward = mode.xpReward,
            winTrophy = mode.winTrophy,
            winTrophyMin = mode.winTrophyMin,
            winTrophyMax = mode.winTrophyMax,
            hasSettlementRewards = mode.hasSettlementRewards,
            loseTrophyPenalty = mode.loseTrophyPenalty,
            rewardType = mode.rewardType
        };
        PlayerPrefs.SetString(ACTIVE_MODE_REWARD_KEY, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();
    }

    public static GameModeConfig GetActiveMode()
    {
        string modeName = PlayerPrefs.GetString(Hokm.HokmMatchConfig.ActiveModePrefKey, string.Empty);
        if (string.IsNullOrEmpty(modeName) || modeName == "Friendly") return null;

        GameModeConfig current = MatchmakingManager.CurrentMode;
        if (current != null && current.modeName == modeName) return current;

        string json = PlayerPrefs.GetString(ACTIVE_MODE_REWARD_KEY, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var snapshot = JsonUtility.FromJson<ActiveModeRewardConfig>(json);
                if (snapshot != null && snapshot.modeName == modeName)
                {
                    return new GameModeConfig
                    {
                        modeName = snapshot.modeName,
                        rewardAmount = snapshot.rewardAmount,
                        xpReward = snapshot.xpReward,
                        winTrophy = snapshot.winTrophy,
                        winTrophyMin = snapshot.winTrophyMin,
                        winTrophyMax = snapshot.winTrophyMax,
                        hasSettlementRewards = snapshot.hasSettlementRewards,
                        loseTrophyPenalty = snapshot.loseTrophyPenalty,
                        rewardType = snapshot.rewardType
                    };
                }
            }
            catch (Exception ex)
            {
                GameLog.LogWarning("[TableConfig] Invalid saved match reward config: " + ex.Message);
            }
        }

        return LoadedModes?.Find(mode => mode != null && mode.modeName == modeName);
    }

    public static void FetchTablesConfig(Action<bool> onComplete)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[TableConfig] Entity not found.");
            onComplete?.Invoke(false);
            return;
        }

        entity.Update(() =>
        {
            try
            {
                string jsonArray = entity["TablesData"].AsString;

                if (!string.IsNullOrWhiteSpace(jsonArray))
                {
                    var modes = JsonConvert.DeserializeObject<List<GameModeConfig>>(jsonArray);
                    if (ProgressManager.UsesAccountProgression)
                    {
                        var settlement = TetraServer.EntityManager.GetEntity("MatchSettlement", ENTITY_GROUP);
                        if (settlement != null)
                        {
                            settlement.Update(() =>
                            {
                                try
                                {
                                    string rewardsJson = settlement["Rewards"].AsString;
                                    if (!string.IsNullOrWhiteSpace(rewardsJson))
                                        ApplySettlementRewards(modes, JObject.Parse(rewardsJson));
                                }
                                catch (Exception ex)
                                {
                                    Debug.LogError("[TableConfig] Error parsing settlement rewards: " + ex.Message);
                                }
                                PublishModes(modes, onComplete);
                            });
                            return;
                        }
                    }
                    PublishModes(modes, onComplete);
                }
                else
                {
                    onComplete?.Invoke(false);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[TableConfig] Error parsing table data: " + ex.Message);
                onComplete?.Invoke(false);
            }
        });
    }

    private static void ApplySettlementRewards(List<GameModeConfig> modes, JObject rewards)
    {
        foreach (var mode in modes)
        {
            if (mode == null || !(rewards[mode.modeName] is JObject reward)) continue;
            mode.winTrophyMin = Mathf.Max(0, (int)reward["winTrophyMin"]);
            mode.winTrophyMax = Mathf.Max(mode.winTrophyMin, (int)reward["winTrophyMax"]);
            mode.rewardAmount = Mathf.Max(0, (int)reward["rewardAmount"]);
            mode.xpReward = Mathf.Max(0, (int)reward["xpReward"]);
            mode.hasSettlementRewards = true;
        }
    }

    private static void PublishModes(List<GameModeConfig> modes, Action<bool> onComplete)
    {
        LoadedModes = modes;
        PlayerEngagementAnalytics.Snapshot();
        onComplete?.Invoke(true);
    }
}
