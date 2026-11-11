using System;
using System.Collections.Generic;
using Newtonsoft.Json;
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
                    LoadedModes = JsonConvert.DeserializeObject<List<GameModeConfig>>(jsonArray);
                    GameLog.Log($"[TableConfig] Successfully loaded {LoadedModes.Count} tables.");
                    onComplete?.Invoke(true);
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
}
