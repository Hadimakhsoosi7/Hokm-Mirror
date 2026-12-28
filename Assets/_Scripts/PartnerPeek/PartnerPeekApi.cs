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
        public bool pending;
        public int cost;
        // Cash given back by this call for a peek that was never used.
        public int refunded;
        public int lastTrickId = -1;
        public string message, confirmText, refundMessage;
        public float revealSeconds;

        public bool HasState => status == "Success" || status == "PriceChanged";
    }

    public static void GetState(HokmGameSession session, Action<State> done) =>
        Call("GetState", session, null, done);

    public static void Pay(HokmGameSession session, int trickId, int expectedCost, int unreportedTrickId, Action<State> done) =>
        Call("Pay", session, request =>
        {
            request["Key"].asString = trickId.ToString();
            request["ExpectedCost"].asInt = expectedCost;
            if (unreportedTrickId >= 0) request["UsedKey"].asString = unreportedTrickId.ToString();
        }, done);

    public static void Use(HokmGameSession session, int trickId, Action<State> done) =>
        Call("Use", session, request => request["Key"].asString = trickId.ToString(), done);

    /// <summary>Gives back a paid peek that was not used.</summary>
    public static void Refund(HokmGameSession session, Action<State> done) =>
        Call("Refund", session, null, done);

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
            session.GetPeekProgress(out int lead, out int target);
            request["Lead"].asInt = lead;
            request["Target"].asInt = target;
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
            state.pending = (bool?)reply["Pending"] ?? false;
            state.cost = (int?)reply["Cost"] ?? 0;
            state.refunded = (int?)reply["Refunded"] ?? 0;
            if (int.TryParse((string)reply["LastKey"], out int trickId)) state.lastTrickId = trickId;
            state.message = (string)reply["Message"];
            state.confirmText = (string)reply["ConfirmText"];
            state.refundMessage = (string)reply["RefundMessage"];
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
