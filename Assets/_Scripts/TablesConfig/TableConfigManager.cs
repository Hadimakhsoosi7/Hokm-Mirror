using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Tetra;
using UnityEngine;

public static class TableConfigManager
{
    private const string ENTITY_NAME = "TablesConfig";
    private const string ENTITY_GROUP = "Manager";

    // لیست میزهای دریافت شده از سرور
    public static List<GameModeConfig> LoadedModes { get; private set; } = new List<GameModeConfig>();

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
                    Debug.Log($"[TableConfig] Successfully loaded {LoadedModes.Count} tables.");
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