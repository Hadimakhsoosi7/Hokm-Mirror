using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Tetra;
using UnityEngine;

// One ready-made announcement, stored as an entity in the AnnouncementsV2 group.
public sealed class AnnouncementV2Item
{
    public string Name;
    public bool IsActive;
    public int Priority;
    public string StartTime; // Empty = no start limit.
    public string EndTime;   // Empty = no end limit.
    public AnnouncementData Data;

    // Uses server UTC only. An unreadable date hides the item instead of showing it at the wrong time.
    public bool IsLive(DateTime nowUtc, out string reason)
    {
        reason = "";
        if (!IsActive) { reason = "isPanelActive is false"; return false; }
        if (Data == null || string.IsNullOrWhiteSpace(Data.imageUrl)) { reason = "Image is empty"; return false; }

        if (!string.IsNullOrWhiteSpace(StartTime))
        {
            if (!SpecialOfferCampaign.TryUtc(StartTime, out DateTime start)) { reason = "Invalid StartTime: [" + StartTime + "]"; return false; }
            if (nowUtc < start) { reason = "Not started; StartTime=" + start.ToString("o"); return false; }
        }

        if (!string.IsNullOrWhiteSpace(EndTime))
        {
            if (!SpecialOfferCampaign.TryUtc(EndTime, out DateTime end)) { reason = "Invalid EndTime: [" + EndTime + "]"; return false; }
            if (nowUtc >= end) { reason = "EndTime reached: " + end.ToString("o"); return false; }
        }

        return true;
    }
}

// Reads Manager/AnnouncementsV2 and picks the single announcement to show.
// Older clients keep reading Manager/Announcement, which this catalog never touches.
public static class AnnouncementV2Catalog
{
    private const string CatalogName = "AnnouncementsV2";
    private const string CatalogGroup = "Manager";
    private const string ItemGroup = "AnnouncementsV2";
    private const int MaxItems = 32;

    // Highest Priority wins; on a tie, the item listed first in the catalog wins.
    public static AnnouncementV2Item Select(IEnumerable<AnnouncementV2Item> items, DateTime nowUtc, Action<string> report = null)
    {
        AnnouncementV2Item selected = null;
        if (items == null) return null;
        foreach (var item in items)
        {
            if (item == null) continue;
            if (!item.IsLive(nowUtc, out string reason))
            {
                report?.Invoke(item.Name + ": " + reason + "; serverUTC=" + nowUtc.ToString("o"));
                continue;
            }
            if (selected == null || item.Priority > selected.Priority) selected = item;
        }
        return selected;
    }

    // onNotInstalled runs when the catalog does not exist on the server yet.
    public static void Fetch(Action<AnnouncementData> onLoaded, Action onNotInstalled)
    {
        var catalog = GetOrCreate(CatalogName, CatalogGroup);
        catalog.Update(() =>
        {
            if (!catalog.HasProperty("isPanelActive")) { onNotInstalled?.Invoke(); return; }
            try
            {
                if (!catalog["isPanelActive"].AsBool) { onLoaded?.Invoke(Nothing()); return; }
                FetchItems(ParseNames(catalog["AnnouncementEntities"].AsString), onLoaded);
            }
            catch (Exception e)
            {
                Debug.LogError("[AnnouncementsV2] Invalid catalog: " + e.Message);
                onLoaded?.Invoke(Nothing());
            }
        });
    }

    private static void FetchItems(List<string> names, Action<AnnouncementData> onLoaded)
    {
        if (names.Count == 0) { onLoaded?.Invoke(Nothing()); return; }

        // Filled by index so catalog order survives out-of-order responses.
        var items = new AnnouncementV2Item[names.Count];
        int pending = names.Count;
        for (int i = 0; i < names.Count; i++)
        {
            int index = i;
            var entity = GetOrCreate(names[index], ItemGroup);
            entity.Update(() =>
            {
                items[index] = ReadItem(entity);
                if (--pending != 0) return;
                var selected = Select(items, SpecialOfferManager.ServerUtcNow, reason => GameLog.Log("[AnnouncementsV2] " + reason));
                GameLog.Log("[AnnouncementsV2] Selected: " + (selected != null ? selected.Name : "none"));
                onLoaded?.Invoke(selected != null ? selected.Data : Nothing());
            });
        }
    }

    private static List<string> ParseNames(string raw)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string part in (raw ?? "").Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = part.Trim();
            if (name.Length == 0 || !seen.Add(name)) continue;
            if (names.Count == MaxItems)
            {
                GameLog.LogWarning("[AnnouncementsV2] Only the first " + MaxItems + " announcements are used.");
                break;
            }
            names.Add(name);
        }
        return names;
    }

    private static AnnouncementV2Item ReadItem(Entity entity)
    {
        try
        {
            if (!entity.HasProperty("isPanelActive"))
            {
                GameLog.LogWarning("[AnnouncementsV2] Missing entity or isPanelActive: " + entity.name);
                return null;
            }
            bool isActive = entity["isPanelActive"].AsBool;
            bool isButtonActive = entity.HasProperty("isButtonActive") && entity["isButtonActive"].AsBool;
            return new AnnouncementV2Item
            {
                Name = entity.name,
                IsActive = isActive,
                Priority = entity.HasProperty("Priority") ? entity["Priority"].AsInt : 0,
                StartTime = ReadString(entity, "StartTime"),
                EndTime = ReadString(entity, "EndTime"),
                Data = new AnnouncementData
                {
                    isActive = isActive,
                    title = ReadText(entity, "windowTitle"),
                    subtitle = ReadText(entity, "Title"),
                    message = ReadText(entity, "Desc"),
                    imageUrl = ReadString(entity, "Image").Trim(),
                    isButtonActive = isButtonActive,
                    buttonText = ReadText(entity, "btnText"),
                    buttonUrl = ReadString(entity, "btnUrl").Trim(),
                    buttonColor = ReadString(entity, "btnColor").Trim()
                }
            };
        }
        catch (Exception e)
        {
            Debug.LogError("[AnnouncementsV2] Invalid announcement " + entity.name + ": " + e.Message);
            return null;
        }
    }

    private static string ReadString(Entity entity, string name)
    {
        return entity.HasProperty(name) ? entity[name].AsString ?? string.Empty : string.Empty;
    }

    // Accepts an LString ({"Fa":"..."}) or plain text.
    private static string ReadText(Entity entity, string name)
    {
        string raw = ReadString(entity, name);
        if (!raw.TrimStart().StartsWith("{", StringComparison.Ordinal)) return raw;
        try
        {
            var values = JsonConvert.DeserializeObject<Dictionary<string, string>>(raw);
            return values != null && values.TryGetValue("Fa", out string text) ? text ?? string.Empty : string.Empty;
        }
        catch (JsonException)
        {
            return raw;
        }
    }

    private static Entity GetOrCreate(string name, string group)
    {
        return TetraServer.EntityManager.GetEntity(name, group)
            ?? new Entity { name = name, group = group, properties = Array.Empty<Property>() };
    }

    // A non-null "inactive" result stops AnnouncementUI from retrying every 30 seconds.
    private static AnnouncementData Nothing()
    {
        return new AnnouncementData { isActive = false };
    }
}
