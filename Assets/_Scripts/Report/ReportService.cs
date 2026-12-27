using System;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;

/// <summary>
/// Sends reports with the request names the Tetra server actually handles:
/// "Report.Account" {UniqueId, Reason}, "Report.Clan" {ClanId, Reason}, "Report.Clan.Message" {Id, Reason}.
/// The SDK helpers (Report.AccountReport / Report.ClanReport / ChatRoom.Message.Report) use names the
/// server does not know, and they report success for any reply.
/// </summary>
public static class ReportService
{
    public const int MaxReasonLength = 200;

    /// <summary>Reports a player by account id (looks up the public UniqueId first).</summary>
    public static void ReportAccount(string accountId, string reason, Action<bool> done)
    {
        if (string.IsNullOrEmpty(accountId) || !TetraServer.IsOnline) { done?.Invoke(false); return; }
        try
        {
            TetraServer.AccountProfile.Get(accountId,
                profile => ReportUniqueId(profile?.UniqueId, reason, done),
                error => { Debug.LogWarning("[Report] Profile lookup failed: " + error); done?.Invoke(false); });
        }
        catch (Exception e) { Debug.LogException(e); done?.Invoke(false); }
    }

    /// <summary>Reports a player by the public UniqueId shown on the profile.</summary>
    public static void ReportUniqueId(string uniqueId, string reason, Action<bool> done)
    {
        if (string.IsNullOrEmpty(uniqueId)) { done?.Invoke(false); return; }
        Send("Report.Account", new JObject { ["UniqueId"] = uniqueId, ["Reason"] = Clip(reason) }, done);
    }

    /// <summary>
    /// The server has no report for public/private chat messages, so the sender is reported
    /// with the message text attached to the reason.
    /// </summary>
    public static void ReportChatMessage(string senderAccountId, string messageBody, string reason, Action<bool> done)
    {
        string body = string.IsNullOrWhiteSpace(messageBody) ? "" : " | پیام: " + messageBody.Trim();
        ReportAccount(senderAccountId, Clip("[چت] " + reason + body), done);
    }

    public static void ReportClan(string clanId, string reason, Action<bool> done)
    {
        if (string.IsNullOrEmpty(clanId)) { done?.Invoke(false); return; }
        Send("Report.Clan", new JObject { ["ClanId"] = clanId, ["Reason"] = Clip(reason) }, done);
    }

    private static void Send(string method, JObject input, Action<bool> done)
    {
        if (!TetraServer.IsOnline) { done?.Invoke(false); return; }
        try
        {
            TetraServer.Request(method, input, response =>
            {
                var result = response?.result;
                bool ok = result != null && !(result["Success"]?.Type == JTokenType.Boolean && !(bool)result["Success"]);
                if (!ok) Debug.LogWarning("[Report] " + method + " failed: " + result);
                AnalyticsManager.Track("report_action", new { schema_v = 2, action = "submit",
                    target = method == "Report.Clan" ? "clan" : "player", result = ok ? "success" : "failed" });
                done?.Invoke(ok);
            });
        }
        catch (Exception e) { Debug.LogException(e); done?.Invoke(false); }
    }

    private static string Clip(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length <= MaxReasonLength) return text;
        int cut = char.IsHighSurrogate(text[MaxReasonLength - 1]) ? MaxReasonLength - 1 : MaxReasonLength;
        return text.Substring(0, cut);
    }
}
