public class EntityCode
{
    // Tetra scripts use C# 5. All mutable referral state is server-only.
    private const string StateKey = "Referral";
    private static readonly object ProcessGate = string.Intern("Hokm.Referral.ProcessGate");

    private Entity Config(User user)
    {
        var config = user.GetEntity("Main", "ReferralConfig");
        if (config == null) throw new System.InvalidOperationException("MissingReferralConfig");
        return config;
    }

    private int Level(User user)
    {
        var gacha = user.GetEntity("Main", "GachaConfig");
        if (gacha == null) throw new System.InvalidOperationException("MissingGachaConfig");
        string[] thresholds = gacha["AccountXpThresholds"].AsString.Split(',');
        int xp = user.ProfileFlexData["Progress"]["AccountXP"].asIntDef(0);
        int level = 0;
        foreach (string entry in thresholds)
            if (xp >= int.Parse(entry, System.Globalization.CultureInfo.InvariantCulture)) level++;
        return level;
    }

    private Newtonsoft.Json.Linq.JArray Rewards(Entity config)
    {
        var rewards = Newtonsoft.Json.Linq.JArray.Parse(config["RewardsJson"].AsString);
        if (rewards.Count != 10) throw new System.InvalidOperationException("InvalidRewardsConfig");
        return rewards;
    }

    private int ActiveSteps(Entity config)
    {
        int n = config["ActiveSteps"].AsInt;
        if (n < 0 || n > 10) throw new System.InvalidOperationException("InvalidActiveSteps");
        return n;
    }

    private int MinLevel(Entity config)
    {
        int n = config["MinLevel"].AsInt;
        if (n < 1) throw new System.InvalidOperationException("InvalidMinLevel");
        return n;
    }

    private Newtonsoft.Json.Linq.JArray Accepted(User user)
    {
        string raw = user.ServerFlexData[StateKey]["AcceptedJson"].asStringDef("");
        return raw == "" ? new Newtonsoft.Json.Linq.JArray() : Newtonsoft.Json.Linq.JArray.Parse(raw);
    }

    private void SaveAccepted(User user, Newtonsoft.Json.Linq.JArray accepted)
    {
        user.ServerFlexData[StateKey]["AcceptedJson"].asString =
            accepted.ToString(Newtonsoft.Json.Formatting.None);
    }

    private bool Contains(Newtonsoft.Json.Linq.JArray array, string id)
    {
        foreach (var item in array) if ((string)item == id) return true;
        return false;
    }

    private Newtonsoft.Json.Linq.JObject Success()
    {
        return new Newtonsoft.Json.Linq.JObject { { "Status", "Success" } };
    }

    private void Error(RPCResponse response, string code)
    {
        response.Echo(new Newtonsoft.Json.Linq.JObject { { "Status", "Error" }, { "Code", code } });
    }

    private void Failure(RPCResponse response, System.Exception error)
    {
        Debug.Log("Referral failed: " + error);
        Error(response, "ReferralUnavailable");
    }

    [RPC]
    public void GetStatus(RPCResponse response, User user)
    {
        try
        {
            lock (ProcessGate)
            {
                Recover(user);
                var config = Config(user);
                var result = Success();
                result["MyCode"] = user.UniqueId;
                result["MinLevel"] = MinLevel(config);
                result["MyLevel"] = Level(user);
                result["ActiveSteps"] = ActiveSteps(config);
                result["InviteeCoins"] = config["InviteeCoins"].AsInt;
                result["Rewards"] = Rewards(config);
                result["AcceptedCount"] = Accepted(user).Count;
                result["ClaimedSteps"] = user.ServerFlexData[StateKey]["ClaimedSteps"].asStringDef(",");
                result["InviterCode"] = user.ServerFlexData[StateKey]["InviterCode"].asStringDef("");
                result["InviteeRewardClaimed"] = user.ServerFlexData[StateKey]["InviteeClaimed"].asBoolDef(false);
                response.Echo(result);
            }
        }
        catch (System.Exception ex) { Failure(response, ex); }
    }

    [RPC]
    public void Redeem(RPCResponse response, User invitee, string inviterCode)
    {
        try
        {
            inviterCode = (inviterCode ?? "").Trim().TrimStart('#');
            if (inviterCode.Length == 0 || inviterCode.Length > 32) { Error(response, "InvalidCode"); return; }
            UserManager.Get_by_uniqueId(inviterCode, inviter =>
            {
                try
                {
                    if (inviter == null) { Error(response, "InvalidCode"); return; }
                    lock (ProcessGate)
                    {
                        var config = Config(invitee);
                        int active = ActiveSteps(config);
                        if (active == 0) { Error(response, "ReferralDisabled"); return; }
                        if (invitee.Id == inviter.Id) { Error(response, "SelfReferral"); return; }
                        if (Level(invitee) < MinLevel(config) || Level(inviter) < MinLevel(config))
                        { Error(response, "LevelRequired"); return; }
                        if (invitee.InstallDateTime == System.DateTime.MinValue ||
                            inviter.InstallDateTime == System.DateTime.MinValue ||
                            invitee.InstallDateTime <= inviter.InstallDateTime)
                        { Error(response, "InstallOrderInvalid"); return; }

                        string previous = invitee.ServerFlexData[StateKey]["InviterAccountId"].asStringDef("");
                        if (previous != "" && previous != inviter.Id)
                        { Error(response, "AlreadyInvited"); return; }

                        var accepted = Accepted(inviter);
                        if (!Contains(accepted, invitee.Id) && accepted.Count >= active)
                        { Error(response, "InviterFull"); return; }

                        // The invitee owns the canonical one-time binding. A retry repairs
                        // an interrupted write to the inviter's list.
                        if (previous == "")
                        {
                            invitee.ServerFlexData[StateKey]["InviterAccountId"].asString = inviter.Id;
                            invitee.ServerFlexData[StateKey]["InviterCode"].asString = inviter.UniqueId;
                            invitee.ServerFlexData[StateKey]["AcceptedUtcTicks"].asString =
                                System.DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        }
                        if (!Contains(accepted, invitee.Id))
                        {
                            accepted.Add(invitee.Id);
                            SaveAccepted(inviter, accepted);
                        }
                        var result = Success();
                        result["InviterCode"] = inviter.UniqueId;
                        result["AcceptedCount"] = accepted.Count;
                        response.Echo(result);
                    }
                }
                catch (System.Exception ex) { Failure(response, ex); }
            });
        }
        catch (System.Exception ex) { Failure(response, ex); }
    }

    [RPC]
    public void ClaimInviteeReward(RPCResponse response, User user)
    {
        try
        {
            lock (ProcessGate)
            {
                Recover(user);
                var config = Config(user);
                if (user.ServerFlexData[StateKey]["InviterAccountId"].asStringDef("") == "")
                { Error(response, "NoInviter"); return; }
                if (user.ServerFlexData[StateKey]["InviteeClaimed"].asBoolDef(false))
                { Error(response, "AlreadyClaimed"); return; }
                int amount = config["InviteeCoins"].AsInt;
                if (amount < 0) throw new System.InvalidOperationException("InvalidInviteeCoins");
                BeginWalletReward(user, "Coin", amount, 0);
                var result = Success(); result["Kind"] = "Coin"; result["Amount"] = amount;
                response.Echo(result);
            }
        }
        catch (System.Exception ex) { Failure(response, ex); }
    }

    [RPC]
    public void ClaimStep(RPCResponse response, User user, int step)
    {
        try
        {
            lock (ProcessGate)
            {
                Recover(user);
                var config = Config(user);
                if (step < 1 || step > ActiveSteps(config) || step > Accepted(user).Count)
                { Error(response, "StepLocked"); return; }
                if (IsClaimed(user, step)) { Error(response, "AlreadyClaimed"); return; }
                var reward = (Newtonsoft.Json.Linq.JObject)Rewards(config)[step - 1];
                string kind = (string)reward["Kind"];
                int amount = kind == "Coin" || kind == "Cash" ? (int)reward["Amount"] : 0;
                if (kind == "Coin" || kind == "Cash") BeginWalletReward(user, kind, amount, step);
                else if (kind == "Avatar") BeginAvatarReward(user, (string)reward["Id"], step);
                else if (kind == "MagicalOwnedCards")
                {
                    var inventory = user.GetEntity("GachaInventory", "Manager");
                    if (inventory == null) { Error(response, "GachaUnavailable"); return; }
                    var receipt = inventory.Invoke("GrantReferralMagicalOwnedCards", new object[] { user, step })
                        as Newtonsoft.Json.Linq.JObject;
                    if (receipt == null || (string)receipt["Status"] != "Success")
                    { Error(response, receipt == null ? "GachaUnavailable" : (string)receipt["Code"]); return; }
                    MarkClaimed(user, step);
                    var chestResult = Success(); chestResult["Reward"] = reward.DeepClone();
                    chestResult["ChestContents"] = receipt["ChestContents"];
                    response.Echo(chestResult); return;
                }
                else throw new System.InvalidOperationException("InvalidRewardKind");
                var result = Success(); result["Reward"] = reward.DeepClone(); response.Echo(result);
            }
        }
        catch (System.Exception ex) { Failure(response, ex); }
    }

    private bool IsClaimed(User user, int step)
    {
        return user.ServerFlexData[StateKey]["ClaimedSteps"].asStringDef(",")
            .Contains("," + step.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",");
    }

    private void MarkClaimed(User user, int step)
    {
        if (step == 0) user.ServerFlexData[StateKey]["InviteeClaimed"].asBool = true;
        else if (!IsClaimed(user, step))
            user.ServerFlexData[StateKey]["ClaimedSteps"].asString =
                user.ServerFlexData[StateKey]["ClaimedSteps"].asStringDef(",") + step + ",";
    }

    private void BeginWalletReward(User user, string kind, int amount, int step)
    {
        if (amount < 0) throw new System.InvalidOperationException("InvalidRewardAmount");
        int before = user.ClientFlexData["Resource"][kind].asIntDef(0);
        int after = checked(before + amount);
        WriteJournal(user, new Newtonsoft.Json.Linq.JObject {
            { "Kind", kind }, { "Before", before }, { "After", after }, { "Step", step }
        });
        Recover(user);
    }

    private void BeginAvatarReward(User user, string id, int step)
    {
        int avatarNumber;
        if (string.IsNullOrEmpty(id) || !id.StartsWith("Avatar", System.StringComparison.Ordinal) ||
            !int.TryParse(id.Substring(6), out avatarNumber) || avatarNumber < 1 || avatarNumber > 27)
            throw new System.InvalidOperationException("InvalidReferralAvatar");
        string before = user.ClientFlexData["Inventory"]["Owned"].asStringDef("");
        var values = new System.Collections.Generic.List<string>(before.Split(','));
        string after = values.Contains(id) ? before : (before == "" ? id : before + "," + id);
        WriteJournal(user, new Newtonsoft.Json.Linq.JObject {
            { "Kind", "Avatar" }, { "Before", before }, { "After", after }, { "Step", step }
        });
        Recover(user);
    }

    private void WriteJournal(User user, Newtonsoft.Json.Linq.JObject journal)
    {
        if (user.ServerFlexData[StateKey]["JournalJson"].asStringDef("") != "")
            throw new System.InvalidOperationException("PendingReferralJournal");
        user.ServerFlexData[StateKey]["JournalJson"].asString =
            journal.ToString(Newtonsoft.Json.Formatting.None);
    }

    private void Recover(User user)
    {
        string raw = user.ServerFlexData[StateKey]["JournalJson"].asStringDef("");
        if (raw == "") return;
        var j = Newtonsoft.Json.Linq.JObject.Parse(raw);
        string kind = (string)j["Kind"];
        int step = (int)j["Step"];
        if (kind == "Avatar")
        {
            string before = (string)j["Before"], after = (string)j["After"];
            string current = user.ClientFlexData["Inventory"]["Owned"].asStringDef("");
            if (current != before && current != after) throw new System.InvalidOperationException("ReferralRecoveryConflict");
            user.ClientFlexData["Inventory"]["Owned"].asString = after;
        }
        else if (kind == "Coin" || kind == "Cash")
        {
            int before = (int)j["Before"], after = (int)j["After"];
            int current = user.ClientFlexData["Resource"][kind].asIntDef(0);
            if (current != before && current != after) throw new System.InvalidOperationException("ReferralRecoveryConflict");
            if (current == before && after != before)
            {
                var economy = user.GetEntity("Economy", "Manager");
                if (economy == null) throw new System.InvalidOperationException("MissingEconomy");
                economy.Invoke(kind == "Coin" ? "AddCoinInternal" : "AddCashInternal",
                    new object[] { user, after - before, "Referral step " + step });
                if (user.ClientFlexData["Resource"][kind].asIntDef(0) != after)
                    throw new System.InvalidOperationException("ReferralEconomyMismatch");
            }
        }
        else throw new System.InvalidOperationException("InvalidReferralJournal");
        MarkClaimed(user, step);
        user.ServerFlexData[StateKey]["JournalJson"].asString = "";
    }
}