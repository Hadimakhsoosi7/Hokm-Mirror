using System;
using Newtonsoft.Json.Linq;
using Tetra;
using Tetra.Data;

/// <summary>Calls to the PartnerPeek / Manager entity. Prices, texts and access all come from the server.</summary>
public static class PartnerPeekApi
{
    public sealed class State
    {
        public string status;
        public string error;
        public bool enabled;
        // The player's own stock. It is shared by every table and kept between matches.
        public int eyes;
        // One purchase at this table: packSize eyes for cost cash.
        public int packSize;
        public int cost;
        public int lastTrickId = -1;
        public string message, confirmText;
        public float revealSeconds;

        public bool HasState => status == "Success" || status == "PriceChanged";
    }

    public static void GetState(HokmGameSession session, Action<State> done) =>
        Call("GetState", session, null, done);

    public static void Pay(HokmGameSession session, int trickId, int expectedCost, int expectedSize, Action<State> done) =>
        Call("Pay", session, request =>
        {
            request["Key"].asString = trickId.ToString();
            request["ExpectedCost"].asInt = expectedCost;
            request["ExpectedSize"].asInt = expectedSize;
        }, done);

    public static void Use(HokmGameSession session, int trickId, Action<State> done) =>
        Call("Use", session, request => request["Key"].asString = trickId.ToString(), done);

    // done always runs; it gets null when the server could not be reached or has no such entity.
    private static void Call(string method, HokmGameSession session, Action<FlexData> fill, Action<State> done)
    {
        if ((method == "Pay" || method == "Use") && session != null && !session.IsCatchingUp && session.SupportsPartnerPeek)
        {
            string mode = session.PeekModeName;
            string step = method == "Pay" ? "pay" : "use";
            AnalyticsManager.Track("match_consumable", new { schema_v = 2, kind = "peek", mode, step, result = "started" });
            Action<State> callback = done;
            bool reported = false;
            done = state =>
            {
                if (!reported)
                {
                    reported = true;
                    AnalyticsManager.Track("match_consumable", new { schema_v = 2, kind = "peek", mode, step,
                        result = state == null ? "unknown" : state.status == "Success" ? "success" : "failed" });
                }
                callback(state);
            };
        }
        try
        {
            Entity entity = TetraServer.EntityManager.GetEntity("PartnerPeek", ServerEntities.Manager);
            if (entity == null) { done(null); return; }

            var request = new FlexData();
            request["SessionId"].asString = session.PeekSessionId;
            request["ModeName"].asString = session.PeekModeName;
            fill?.Invoke(request);
            entity.RPC(method, (Action<RPCCallBack>)(reply => done(reply.Success ? Parse(reply.Value) : null)), request);
        }
        catch (Exception exception)
        {
            GameLog.LogWarning("[PartnerPeek] " + method + " failed: " + exception.Message);
            done(null);
        }
    }

    private static State Parse(string json)
    {
        try
        {
            JObject reply = JObject.Parse(json);
            var state = new State { status = (string)reply["Status"] ?? "" };
            if (!state.HasState)
            {
                state.error = (string)reply["Message"];
                return state;
            }

            state.enabled = (bool?)reply["Enabled"] ?? false;
            state.eyes = (int?)reply["Eyes"] ?? 0;
            state.packSize = (int?)reply["PackSize"] ?? 1;
            state.cost = (int?)reply["Cost"] ?? 0;
            if (int.TryParse((string)reply["LastKey"], out int trickId)) state.lastTrickId = trickId;
            state.message = (string)reply["Message"];
            state.confirmText = (string)reply["ConfirmText"];
            state.revealSeconds = ((int?)reply["RevealMs"] ?? 1800) / 1000f;
            return state;
        }
        catch (Exception exception)
        {
            GameLog.LogWarning("[PartnerPeek] Bad reply: " + exception.Message);
            return null;
        }
    }
}
