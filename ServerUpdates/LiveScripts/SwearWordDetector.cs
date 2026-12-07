using System;
using System.Linq;
using System.Collections.Generic;
using TetraEngine.Runtime;
using TetraEngine.Data;
using Newtonsoft.Json.Linq;

// Swear word => 4 hour chat SHADOW BAN (client 1.77+).
// The engine already drops the swear message itself. This script writes
// ClientFlexData.limitation.shadowUntil (unix seconds, server UTC); the server pushes it to
// the online client right away, and the client then shows its messages only to the sender.
// Older clients ignore the flag (their swear messages are still dropped by the engine).
public class SwearWordDetector : LiveScript
{
    const int ShadowHours = 4;

    public override void OnStartup()
    {
        Debug.Log("SwearWordDetector is started");
        EventManager.OnUserSwearWord += OnDetectedSwearWord;
    }

    public override void OnDestroy()
    {
        Debug.Log("SwearWordDetector is OnDestroy");
        EventManager.OnUserSwearWord -= OnDetectedSwearWord;
    }

    public void OnDetectedSwearWord(User user, string tag, string text)
    {
        try
        {
            // Time.UtcTime is Tehran local time on this server (not UTC), which made bans 7.5h.
            // The client compares against real UTC, so use the real UTC clock here.
            long untilUnix = DateTimeOffset.UtcNow.AddHours(ShadowHours).ToUnixTimeSeconds();
            Debug.Log("SwearWordDetector: Time.UtcTime=" + Time.UtcTime.ToString("yyyy-MM-dd HH:mm:ss")
                + " realUtc=" + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + " shadowUntil=" + untilUnix);

            FlexData client = new FlexData();
            client["limitation"]["shadowUntil"].asString = untilUnix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            user.CommitClientFlexData(client);

            int count = user.ServerFlexData["SwearWord"]["Count"].asIntDef(0) + 1;
            FlexData server = new FlexData();
            server["SwearWord"]["Count"].asInt = count;
            server["SwearWord"]["ShadowUntil"].asString = untilUnix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            user.CommitServerFlexData(server);

            FlexData log = new FlexData();
            log["tag"].asString = tag;
            log["text"].asString = text;
            log["shadowHours"].asInt = ShadowHours;
            log["count"].asInt = count;
            user.ActivityLog("SwearWord", log);
        }
        catch (Exception e)
        {
            Debug.Log("SwearWordDetector failed: " + e);
        }
    }
}