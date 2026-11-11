using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Tetra;
using UnityEngine;

/// <summary>
/// Server-side switch and texts for the free competition section.
/// Reads the property-only entity Manager > FreeCompetition.
/// </summary>
public class FreeCompetitionConfig
{
    private const string ENTITY_NAME = "FreeCompetition";
    private const string ENTITY_GROUP = "Manager";

    public bool isActive = true;
    public int requiredLevel = 2;
    public string lockedTitle = "";
    public string lockedMessage = "";
    public string disabledTitle = "";
    public string disabledMessage = "";
    // User UniqueIds that see the section even when isActive is false.
    public HashSet<string> allowedUsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public bool IsAllowedUser(string uniqueId)
    {
        string id = NormalizeId(uniqueId);
        return id.Length > 0 && allowedUsers.Contains(id);
    }

    private static string NormalizeId(string id) => (id ?? string.Empty).Trim().TrimStart('#').Trim();

    public static FreeCompetitionConfig Cached { get; private set; }

    private static bool isLoading;
    private static readonly List<Action<FreeCompetitionConfig>> pending = new List<Action<FreeCompetitionConfig>>();

    /// <summary>Fetches the latest config. Calls back with null if the entity is missing or invalid.</summary>
    public static void Fetch(Action<FreeCompetitionConfig> onLoaded)
    {
        if (onLoaded != null) pending.Add(onLoaded);
        if (isLoading) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        if (entity == null)
        {
            GameLog.LogWarning("[FreeCompetitionConfig] Manager > FreeCompetition entity not found; using local defaults.");
            Complete(null);
            return;
        }

        isLoading = true;
        try
        {
            entity.Update(() =>
            {
                FreeCompetitionConfig config = null;
                try { config = Read(entity); }
                catch (Exception exception) { Debug.LogError("[FreeCompetitionConfig] Error reading properties: " + exception.Message); }
                Complete(config);
            });
        }
        catch (Exception exception)
        {
            Debug.LogError("[FreeCompetitionConfig] Update failed: " + exception.Message);
            Complete(null);
        }
    }

    private static void Complete(FreeCompetitionConfig config)
    {
        isLoading = false;
        if (config != null) Cached = config;
        var callbacks = pending.ToArray();
        pending.Clear();
        foreach (var callback in callbacks) callback(config ?? Cached);
    }

    private static FreeCompetitionConfig Read(Entity entity)
    {
        var config = new FreeCompetitionConfig();
        if (entity.HasProperty("isActive")) config.isActive = entity["isActive"].AsBool;
        if (entity.HasProperty("requiredLevel")) config.requiredLevel = entity["requiredLevel"].AsInt;
        config.lockedTitle = ReadText(entity, "lockedTitle");
        config.lockedMessage = ReadText(entity, "lockedMessage");
        config.disabledTitle = ReadText(entity, "disabledTitle");
        config.disabledMessage = ReadText(entity, "disabledMessage");

        if (entity.HasProperty("allowedUsers"))
        {
            string raw = entity["allowedUsers"].AsString ?? string.Empty;
            foreach (string part in raw.Split(new[] { ',', '\n', '\r', ' ', '،' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string id = NormalizeId(part);
                if (id.Length > 0) config.allowedUsers.Add(id);
            }
        }
        return config;
    }

    // Accepts LString JSON ({"Fa":"..."}) or a plain string.
    private static string ReadText(Entity entity, string propertyName)
    {
        if (!entity.HasProperty(propertyName)) return string.Empty;
        string raw = entity[propertyName].AsString;
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        string trimmed = raw.Trim();
        if (!trimmed.StartsWith("{")) return raw;

        try
        {
            var values = JsonConvert.DeserializeObject<Dictionary<string, string>>(trimmed);
            if (values != null && values.TryGetValue("Fa", out string fa)) return fa ?? string.Empty;
        }
        catch (Exception exception)
        {
            Debug.LogError($"[FreeCompetitionConfig] Invalid LString in {propertyName}: {exception.Message}");
        }
        return string.Empty;
    }
}
