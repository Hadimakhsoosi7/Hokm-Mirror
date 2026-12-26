public class EntityCode
{
    // Tetra scripts use C# 5. All mutable referral state is server-only.
    private const string StateKey = "Referral";
    private static readonly object ProcessGate = string.Intern("Hokm.Referral.ProcessGate");

    // Only accounts installed from 2026-12-26 00:00 Tehran time can enter an inviter code.
    private static readonly System.DateTime InviteeInstalledFromUtc =
        new System.DateTime(2026, 12, 25, 20, 30, 0, System.DateTimeKind.Utc);

    private bool InstalledInTime(User user)
    {
        return user.InstallDateTime >= InviteeInstalledFromUtc;
    }

    private Entity Config(User user)
    {
        var config = user.GetEntity("Referral", "Manager");
        if (config == null) throw new System.InvalidOperationException("MissingReferralConfig");
        return config;
    }

    private Newtonsoft.Json.Linq.JArray Rewards(Entity config)
    {
        var rewards = Newtonsoft.Json.Linq.JArray.Parse(config["RewardsJson"].AsString);
        if (rewards.Count != 10) throw new System.InvalidOperationException("InvalidRewardsConfig");
        return rewards;
    }

    private int MinLevel(Entity config)
    {
        int minimum = config["MinLevel"].AsInt;
        if (minimum < 0) throw new System.InvalidOperationException("InvalidMinLevel");
        return minimum;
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

    private int ActiveSteps(Entity config)
    {
        int n = config["ActiveSteps"].AsInt;
        if (n < 0 || n > 10) throw new System.InvalidOperationException("InvalidActiveSteps");
        return n;
    }

    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string CodeIndex = "ReferralCodesV1";

    private bool ValidCode(string code)
    {
        if (code.Length != 5) return false;
        bool letter = false, number = false;
        foreach (char c in code)
        {
            if (Alphabet.IndexOf(c) < 0) return false;
            if (c >= 'A') letter = true;
            else number = true;
        }
        return letter && number;
    }

    // Called under ProcessGate. Do not allocate index entries for invalid guesses.
    private string LookupId(string code)
    {
        if (!ValidCode(code)) return "";
        var index = Server.FlexData[CodeIndex];
        return index.Exist(code) ? index[code].asStringDef("") : "";
    }

    private string InviteCode(User user)
    {
        var state = user.ServerFlexData[StateKey];
        var index = Server.FlexData[CodeIndex];
        string code = state["ShortCode"].asStringDef("");
        if (ValidCode(code))
        {
            string owner = LookupId(code);
            if (owner == user.Id) return code;
            if (owner == "")
            {
                index[code].asString = user.Id;
                return code;
            }
        }
        for (int attempt = 0; attempt < 128; attempt++)
        {
            byte[] bytes = System.Guid.NewGuid().ToByteArray();
            char[] chars = new char[5];
            for (int i = 0; i < chars.Length; i++) chars[i] = Alphabet[bytes[i] % Alphabet.Length];
            code = new string(chars);
            if (!ValidCode(code) || index.Exist(code)) continue;
            index[code].asString = user.Id;
            state["ShortCode"].asString = code;
            return code;
        }
        throw new System.InvalidOperationException("ReferralCodeAllocationFailed");
    }

    private bool HasCompletedMatch(User user)
    {
        var ledger = user.ServerFlexData["MatchReward"];
        if (ledger["HasCompletedMatch"].asBoolDef(false)) return true;

        // Backfill existing accounts from settled games. TotalGames includes quits.
        var receipts = Newtonsoft.Json.Linq.JObject.Parse(ledger["Receipts"].asStringDef("{}"));
        foreach (var item in receipts.Properties())
        {
            var receipt = item.Value as Newtonsoft.Json.Linq.JObject;
            if (receipt == null || (string)receipt["Status"] != "Success" ||
                (bool?)receipt["Quit"] != false) continue;
            ledger["HasCompletedMatch"].asBool = true;
            return true;
        }
        return false;
    }

    private string VerifiedPhone(User user)
    {
        if (!user.IsVerifyPhoneNumber || string.IsNullOrWhiteSpace(user.PhoneNumber)) return "";
        var digits = new System.Text.StringBuilder();
        foreach (char c in user.PhoneNumber)
            if (char.IsDigit(c)) digits.Append((char)('0' + (int)char.GetNumericValue(c)));
        string phone = digits.ToString();
        if (phone.StartsWith("00")) phone = phone.Substring(2);
        if (phone.Length == 12 && phone.StartsWith("989")) phone = phone.Substring(2);
        if (phone.Length == 11 && phone.StartsWith("09")) phone = phone.Substring(1);
        return phone.Length >= 7 ? phone : "";
    }

    private string DeviceKey(User user)
    {
        var device = user.Device;
        if (device == null) return "";
        string id = (device.DeviceId ?? "").Trim().ToLowerInvariant().Replace("-", "");
        if (id.Length < 8 || id.Trim('0') == "" || id == "9774d56d682e549c" ||
            id == "unsupportedidentifier" || id == "unsupported" || id == "undefined") return "";
        return id;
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
                result["MyCode"] = InviteCode(user);
                result["MinLevel"] = MinLevel(config);
                result["ActiveSteps"] = ActiveSteps(config);
                result["InviteeCoins"] = config["InviteeCoins"].AsInt;
                result["Rewards"] = Rewards(config);
                result["AcceptedCount"] = Accepted(user).Count;
                result["ClaimedSteps"] = user.ServerFlexData[StateKey]["ClaimedSteps"].asStringDef(",");
                result["InviterCode"] = user.ServerFlexData[StateKey]["InviterCode"].asStringDef("");
                result["CanRedeem"] = InstalledInTime(user);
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
            inviterCode = (inviterCode ?? "").Trim().TrimStart('#').ToUpperInvariant();
            string lookup;
            lock (ProcessGate) lookup = LookupId(inviterCode);
            if (string.IsNullOrWhiteSpace(lookup)) { Error(response, "InvalidCode"); return; }
            UserManager.Get(lookup, inviter =>
            {
                try
                {
                    if (inviter == null) { Error(response, "InvalidCode"); return; }
                    lock (ProcessGate)
                    {
                        if (inviter.Id != lookup || LookupId(inviterCode) != lookup ||
                            inviter.ServerFlexData[StateKey]["ShortCode"].asStringDef("") != inviterCode)
                        { Error(response, "InvalidCode"); return; }
                        var config = Config(invitee);
                        int active = ActiveSteps(config);
                        if (active == 0) { Error(response, "ReferralDisabled"); return; }
                        if (invitee.Id == inviter.Id) { Error(response, "SelfReferral"); return; }
                        string previous = invitee.ServerFlexData[StateKey]["InviterAccountId"].asStringDef("");
                        if (previous != "" && (previous != inviter.Id || Contains(Accepted(inviter), invitee.Id)))
                        { Error(response, "AlreadyInvited"); return; }
                        // Bindings made before this rule stay valid.
                        if (previous == "" && !InstalledInTime(invitee))
                        { Error(response, "NewPlayersOnly"); return; }
                        string phone = VerifiedPhone(invitee);
                        if (phone != "" && phone == VerifiedPhone(inviter)) { Error(response, "SamePhone"); return; }
                        string device = DeviceKey(invitee);
                        if (device != "" && device == DeviceKey(inviter))
                        { Error(response, "SameDevice"); return; }
                        if (!HasCompletedMatch(invitee))
                        { Error(response, "MatchRequired"); return; }
                        int minimum = MinLevel(config);
                        if (minimum > 0 && (Level(invitee) < minimum || Level(inviter) < minimum))
                        { Error(response, "LevelRequired"); return; }

                        var accepted = Accepted(inviter);
                        if (!Contains(accepted, invitee.Id) && accepted.Count >= active)
                        { Error(response, "InviterFull"); return; }

                        // The invitee owns the canonical one-time binding. A retry repairs
                        // an interrupted write to the inviter's list.
                        if (previous == "")
                        {
                            invitee.ServerFlexData[StateKey]["InviterAccountId"].asString = inviter.Id;
                            invitee.ServerFlexData[StateKey]["InviterCode"].asString = inviterCode;
                            invitee.ServerFlexData[StateKey]["AcceptedUtcTicks"].asString =
                                System.DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        }
                        if (!Contains(accepted, invitee.Id))
                        {
                            accepted.Add(invitee.Id);
                            SaveAccepted(inviter, accepted);
                        }
                        var result = Success();
                        result["InviterCode"] = inviterCode;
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
