using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;

/// <summary>
/// Client side of the chat shadow ban (1.77+).
/// The server live script (SwearWordDetector) writes ClientFlexData.limitation.shadowUntil
/// (unix seconds, server UTC) when the engine detects a swear word. While it is active,
/// chat messages are never sent to the server; they are only shown to the sender and
/// kept locally so they survive re-joining a room. Nothing is shown to the user.
/// </summary>
public static class ChatShadowBan
{
    private const string FlexGroup = "limitation";
    private const string FlexKey = "shadowUntil";
    private const string StoreKey = "Chat_ShadowMessages_v1";
    private const int MaxPerRoom = 40;
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    public sealed class Entry
    {
        public string Id, Type, Body;
        public DateTime SentUtc;
    }

    private static JObject store;

    public static bool IsActive
    {
        get
        {
            long until = ReadUntil();
            return until > 0 && ServerNowUnix() < until;
        }
    }

    private static long ReadUntil()
    {
        try
        {
            string raw = TetraServer.ClientFlexData[FlexGroup][FlexKey].asStringDef("");
            long value;
            return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }
        catch (Exception) { return 0; } // ClientFlexData is not ready before login.
    }

    private static long ServerNowUnix()
    {
        DateTime utc = TetraServer.ServerTime_utc;
        if (utc.Year < 2000) utc = DateTime.UtcNow;
        return new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();
    }

    /// <summary>
    /// The server answers a swear message with a plain failure and pushes the flag a moment
    /// later (after its DB write). Waits briefly for that flag.
    /// </summary>
    public static IEnumerator WaitForActivation(float timeout, Action<bool> done)
    {
        float end = Time.unscaledTime + timeout;
        while (!IsActive && Time.unscaledTime < end)
            yield return new WaitForSecondsRealtime(0.1f);
        done?.Invoke(IsActive);
    }

    public static Entry Remember(string roomKey, string type, string body)
    {
        var entry = new Entry { Id = "shadow_" + Guid.NewGuid().ToString("N"), Type = type ?? "", Body = body ?? "", SentUtc = DateTime.UtcNow };
        if (string.IsNullOrEmpty(roomKey)) return entry;
        roomKey = Scoped(roomKey);
        try
        {
            JObject data = Load();
            var list = data[roomKey] as JArray ?? new JArray();
            list.Add(new JObject { ["id"] = entry.Id, ["type"] = entry.Type, ["body"] = entry.Body,
                ["t"] = new DateTimeOffset(entry.SentUtc).ToUnixTimeMilliseconds() });
            while (list.Count > MaxPerRoom) list.RemoveAt(0);
            data[roomKey] = list;
            Save(data);
        }
        catch (Exception e) { GameLog.LogWarning("[Chat] local store failed: " + e.Message); }
        return entry;
    }

    public static List<Entry> Get(string roomKey)
    {
        var result = new List<Entry>();
        if (string.IsNullOrEmpty(roomKey)) return result;
        roomKey = Scoped(roomKey);
        try
        {
            var list = Load()[roomKey] as JArray;
            if (list == null) return result;
            foreach (JObject item in list)
            {
                long t = (long?)item["t"] ?? 0;
                result.Add(new Entry { Id = (string)item["id"], Type = (string)item["type"] ?? "", Body = (string)item["body"] ?? "",
                    SentUtc = DateTimeOffset.FromUnixTimeMilliseconds(t).UtcDateTime });
            }
        }
        catch (Exception e) { GameLog.LogWarning("[Chat] shadow-ban store parse failed: " + e.Message); }
        return result;
    }

    // Keep entries per account so switching accounts on one device never mixes them.
    private static string Scoped(string roomKey) { return (TetraServer.AccountId ?? "") + "|" + roomKey; }

    private static JObject Load()
    {
        if (store != null) return store;
        try { store = JObject.Parse(PlayerPrefs.GetString(StoreKey, "{}")); }
        catch (Exception) { store = new JObject(); }
        Prune(store);
        return store;
    }

    private static void Save(JObject data)
    {
        Prune(data);
        PlayerPrefs.SetString(StoreKey, data.ToString(Newtonsoft.Json.Formatting.None));
        PlayerPrefs.Save();
    }

    private static void Prune(JObject data)
    {
        long cutoff = new DateTimeOffset(DateTime.UtcNow - KeepFor).ToUnixTimeMilliseconds();
        foreach (var property in new List<JProperty>(data.Properties()))
        {
            var list = property.Value as JArray;
            if (list == null) { property.Remove(); continue; }
            for (int i = list.Count - 1; i >= 0; i--)
                if (((long?)list[i]["t"] ?? 0) < cutoff) list.RemoveAt(i);
            if (list.Count == 0) property.Remove();
        }
    }
}
