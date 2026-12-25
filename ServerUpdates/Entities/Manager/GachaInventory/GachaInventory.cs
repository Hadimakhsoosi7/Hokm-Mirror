public class EntityCode
{
    // Serialize inventory updates and journal recovery for each account.
    private object Gate(User u) { return CashHistoryGate(u); }
    private static readonly string[] ChestNames={"Wooden","Silver","Golden","Magical","ShopGiant","ShopLegendary","ShopRoyal"};
    private static readonly string[] RarityNames={"Common","Rare","Epic","Legendary"};
    private long Now() { return DateTime.UtcNow.Ticks; }
    private Exception Fail(string code) { return new InvalidOperationException(code); }
    private int I(JObject o,string key) { var t=o[key];if(t==null||t.Type!=JTokenType.Integer||(long)t<0||(long)t>int.MaxValue)throw Fail("InvalidState");return (int)t; }
    private int Exact(float x) { if(float.IsNaN(x)||float.IsInfinity(x)||x<0||x>=2147483648f||Math.Abs(x-Math.Round(x))>0.001)throw Fail("InvalidConfig");return checked((int)x); }
    private Entity Config(User u) {var e=u.GetEntity("Main","GachaConfig");if(e==null)throw Fail("MissingConfig");return e;}
    private const double MinimumClientVersion = 1.81;
    private const int LegacyRoomItemId = 2;
    private const string PalaceInventoryResetMarker = "PalaceInventoryResetApplied";
    private static readonly string[] RewardKeys = {"totalCards","minCoin","maxCoin","GuaranteedRareCards","GuaranteedEpicCards","GuaranteedLegendaryCards","newCharacters","minDiffCards","maxDiffCards"};
    private int[] AccountThresholds(User user)
    {
        return Config(user)["AccountXpThresholds"].AsString.Split(',').Select(int.Parse).ToArray();
    }
    private int AccountLevel(User user, int xp)
    {
        var thresholds = AccountThresholds(user);
        return Array.FindLastIndex(thresholds, minimum => xp >= minimum) + 1;
    }
    private int[] ArenaGates(User user)
    {
        var gates=user.GetEntity("Main","GachaRoom")["TrophyRequirements"].AsString.Split(',').Select(int.Parse).ToArray();
        if(gates.Length==0 || gates[0]<=0 || !gates.SequenceEqual(gates.Distinct().OrderBy(x=>x)))throw Fail("InvalidRoomConfig");
        return gates;
    }
    private int Arena(User user)
    {
        var progress=user.ProfileFlexData["Progress"];
        int old=progress["MaxArenaUnlocked"].asIntDef(0);
        int stage=ReadArenaStage(user,old);
        if(stage!=old)progress["MaxArenaUnlocked"].asInt=stage;
        return stage;
    }
    private int ReadArenaStage(User user, int savedStage)
    {
        int trophy = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);
        return Math.Max(savedStage, ArenaGates(user).Count(gate => gate <= trophy));
    }
    private double ItemProgress(User user,JObject items,int stage)
    {
        int count=0;
        double completed=0;
        foreach(var config in Items(user)){
            int id=config["ItemId"].AsInt;
            int start=config["Type"].AsEntity["Start_level"].AsInt;
            int steps=config["MaxLevel"].AsInt-start;
            if(steps<=0)continue;
            count++;
            if(config["UnlockRoomLevel"].AsInt<=stage){
                int itemLevel=I((JObject)items[id.ToString()],"Level");
                completed+=Math.Max(0,Math.Min(steps,itemLevel-start))/(double)steps;
            }
        }
        return count==0?0:Math.Min(100,100*completed/count);
    }
    private JObject RoomProgress(User user,JObject state,int accountLevel)
    {
        var gates=ArenaGates(user);
        int stage=Arena(user);
        var result=new JObject{
            {"Stage",stage},{"Trophy",user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0)},
            {"ItemPercent",ItemProgress(user,Obj(state,"Items"),stage)},
            {"CurrentArenaTrophy",stage==0?0:gates[Math.Min(stage,gates.Length)-1]},
            {"EndgameGate",gates.Last()},{"ArenaTrophies",new JArray(gates)}
        };
        if(stage<gates.Length) result["NextArenaTrophy"]=gates[stage];
        return result;
    }
    private void UpdateRoomStage(User user, JObject state, int accountLevel)
    {
        state["RoomStage"] = I(RoomProgress(user, state, accountLevel), "Stage");
    }
    private void RequireRoomItem(User user,JObject state,int id)
    {
        var item=Item(user,id);
        int level=AccountLevel(user,I(Wallet(user),"XP"));
        if(I(RoomProgress(user,state,level),"Stage")<item["UnlockRoomLevel"].AsInt && !(bool)state["Items"][id.ToString()]["Owned"])throw Fail("ItemLocked");
    }

    private IEnumerable<Entity> Items(User user)
    {
        return user.GetEntitiesByGroup("GachaItem")
            .Where(item=>item.HasProperty("ItemId")&&item["ItemId"].AsInt>0&&item["ItemId"].AsInt!=LegacyRoomItemId)
            .OrderBy(item=>item["ItemId"].AsInt);
    }
    private Entity Item(User user,int id)
    {
        var item=Items(user).FirstOrDefault(entry=>entry["ItemId"].AsInt==id);
        if(item==null)throw Fail("InvalidItem");
        return item;
    }
    private Entity Chest(User u,string name) {if(Array.IndexOf(ChestNames,name)<0)throw Fail("InvalidChest");var e=u.GetEntity(name,"GachaChest");if(e==null)throw Fail("MissingChestConfig");return e;}
    private JObject Obj(JObject o,string name) {var v=o[name] as JObject;if(v==null)throw Fail("InvalidState");return v;}
    private void Save(User u, JObject state)
    {
        double itemPercent = ItemProgress(u, Obj(state, "Items"), I(state, "RoomStage"));
        u.ServerFlexData["GachaSafe"]["InventoryJson"].asString = state.ToString(Newtonsoft.Json.Formatting.None);
        SavePalaceCompletion(u, itemPercent);
    }

    private void SavePalaceCompletion(User user, double itemPercent)
    {
        int percent = (int)Math.Floor(itemPercent + 1e-9);
        var stats = user.ProfileFlexData["Stats"];
        if (stats["PalaceCompletionPercent"].asIntDef(-1) != percent)
            stats["PalaceCompletionPercent"].asInt = percent;
    }
    private JObject Wallet(User u,string xpField="AccountXP") {return new JObject { {"Coin",u.ClientFlexData["Resource"]["Coin"].asIntDef(0)},{"Cash",u.ClientFlexData["Resource"]["Cash"].asIntDef(0)},{"XP",u.ProfileFlexData["Progress"][xpField].asIntDef(0)},{"Trophy",u.ProfileFlexData["Progress"]["Trophy"].asIntDef(0)} };}
    private void Delta(JObject w,string key,int amount) {long n=(long)I(w,key)+amount;if(n<0)throw Fail("Insufficient"+key);if(n>int.MaxValue)throw Fail(key+"Overflow");w[key]=(int)n;}

    private const int MinimumPalaceCoinReserve = 500;
    private const int PalaceColorPrice = 20000;
    private static readonly string[] PalaceColorIds = { "red", "green", "purple", "cyan" };
    private static readonly Dictionary<int, KeyValuePair<int, string>> PalaceColorRules =
        new Dictionary<int, KeyValuePair<int, string>>
        {
            { 1, new KeyValuePair<int, string>(10, "green") }, // Table
            { LegacyRoomItemId, new KeyValuePair<int, string>(6, "cyan") }, // Room
            { 3, new KeyValuePair<int, string>(10, "green") }, // Carpet
            { 6, new KeyValuePair<int, string>(9, "red") }, // Throne
            { 13, new KeyValuePair<int, string>(10, "purple") } // Shared chairs
        };

    private bool CanUsePalaceColors(int id, int unlockLevel, int roomStage, JObject items)
    {
        if (id == LegacyRoomItemId) return roomStage == unlockLevel;
        var item = items[id.ToString()] as JObject;
        return item != null && (bool?)item["Owned"] == true && I(item, "Level") >= unlockLevel;
    }

    private bool OwnsPalaceColor(JObject colors, string defaultColor, string color)
    {
        var owned = colors == null ? null : colors["Owned"] as JObject;
        return color == defaultColor || (owned != null && (bool?)owned[color] == true);
    }

    private string SelectedPalaceColor(JObject colors, string defaultColor)
    {
        string selected = colors == null ? null : (string)colors["Selected"];
        return Array.IndexOf(PalaceColorIds, selected) >= 0 && OwnsPalaceColor(colors, defaultColor, selected)
            ? selected : defaultColor;
    }

    private JObject PublicPalaceColors(JObject state, JObject items, int roomStage)
    {
        var result = new JObject();
        var palette = state["PalaceColors"] as JObject;
        foreach (var entry in PalaceColorRules)
        {
            int id = entry.Key;
            if (!CanUsePalaceColors(id, entry.Value.Key, roomStage, items)) continue;
            string defaultColor = entry.Value.Value;
            var colors = palette == null ? null : palette[id.ToString()] as JObject;
            var options = new JArray();
            foreach (string color in PalaceColorIds)
            {
                bool owned = OwnsPalaceColor(colors, defaultColor, color);
                options.Add(new JObject { { "Id", color }, { "Owned", owned }, { "CoinCost", owned ? 0 : PalaceColorPrice } });
            }
            result[id.ToString()] = new JObject { { "Selected", SelectedPalaceColor(colors, defaultColor) }, { "Options", options } };
        }
        return result;
    }

    private JObject SetPalaceColor(JObject state, JObject wallet, int id, string color, int maxCoinCost)
    {
        KeyValuePair<int, string> rule;
        if (!PalaceColorRules.TryGetValue(id, out rule) || Array.IndexOf(PalaceColorIds, color) < 0)
            throw Fail("InvalidPalaceColor");
        if (!CanUsePalaceColors(id, rule.Key, I(state, "RoomStage"), Obj(state, "Items")))
            throw Fail("PalaceColorLocked");

        var palette = state["PalaceColors"] as JObject;
        string key = id.ToString();
        var colors = palette == null ? null : palette[key] as JObject;
        int cost = OwnsPalaceColor(colors, rule.Value, color) ? 0 : PalaceColorPrice;
        if (cost > maxCoinCost) throw Fail("PriceChanged");
        if (cost > 0) Delta(wallet, "Coin", -cost);

        if (palette == null) state["PalaceColors"] = palette = new JObject();
        if (colors == null) palette[key] = colors = new JObject { { "Owned", new JObject() } };
        if (cost > 0) colors["Owned"][color] = true;
        colors["Selected"] = color;
        return new JObject { { "ItemId", id }, { "Color", color }, { "CoinCost", cost } };
    }

    private bool CanPayPalaceUpgrade(JObject wallet, int coinCost)
    {
        return (long)I(wallet, "Coin") - coinCost >= MinimumPalaceCoinReserve;
    }

    private void SpendPalaceUpgradeCoins(User user, JObject state, JObject wallet, int coinCost)
    {
        if (!CanPayPalaceUpgrade(wallet, coinCost))
            throw Fail("PalaceCoinReserve");

        Delta(wallet, "Coin", -coinCost);
        // The item still has its old level. Add this purchase exactly once in the same journal.
        long previous = (long?)state["PalaceCoinsSpent"] ?? PreviousPalaceSpend(user, state);
        state["PalaceCoinsSpent"] = checked(previous + coinCost);
    }

    // Seed once. A retained receipt overrides the current price for that item and level.
    private long PreviousPalaceSpend(User user, JObject state)
    {
        var quotes = Obj(state, "Receipts").Properties()
            .Select(p => p.Value).OfType<JObject>()
            .Where(r => r["Signature"] != null && r["Signature"].ToString().StartsWith("UpgradeItem|", StringComparison.Ordinal))
            .Select(r => r["Result"] as JObject)
            .Concat(new[] { state["LastUpgrade"] as JObject })
            .Where(q => q != null && ValidQuoteNumber(q["ItemId"]) && ValidQuoteNumber(q["FromLevel"]) && ValidQuoteNumber(q["CoinCost"]))
            .ToList();
        long total = 0;
        foreach (var definition in Items(user))
        {
            int id = definition["ItemId"].AsInt;
            var item = Obj(Obj(state, "Items"), id.ToString());
            if (!(bool)item["Owned"]) continue;
            var rarity = definition["Type"].AsEntity;
            int current = I(item, "Level");
            for (int level = rarity["Start_level"].AsInt; level < current; level++)
            {
                var quote = quotes.LastOrDefault(q => (int)q["ItemId"] == id && (int)q["FromLevel"] == level);
                if (quote != null) total += (int)quote["CoinCost"];
                else
                {
                    try { total += Exact(rarity["Coin"].AsCurve.Evalulate(level)); }
                    catch (Exception error)
                    {
                        // A missing historical price must not block a valid purchase.
                        Debug.Log("Rich leaderboard missing price: " + id + "/" + level + " " + error.Message);
                    }
                }
            }
        }
        return total;
    }

    private bool ValidQuoteNumber(JToken token)
    {
        int value;
        return token != null && token.Type == JTokenType.Integer && int.TryParse(token.ToString(), out value) && value >= 0;
    }

    private void PublishPalaceSpend(User user, JObject state)
    {
        try
        {
            var board = user.GetEntity("Leaderboard", "Manager");
            if (board != null) board.Invoke("SetRichScore", new object[] { user, (long)state["PalaceCoinsSpent"] });
        }
        catch (Exception error)
        {
            // Inventory is committed. A later sync can safely resend the absolute total.
            Debug.Log("Rich leaderboard pending: " + error.Message);
        }
    }

    private void Recover(User u)
    {

 string raw=u.ServerFlexData["GachaSafe"]["JournalJson"].asStringDef("");if(raw=="")return;
 var j=JObject.Parse(raw);var before=Obj(j,"Before");var after=Obj(j,"After");string xpField=(bool?)j["AccountProgression"]==true?"AccountXP":"XP";var current=Wallet(u,xpField);
 // Only recover fields changed by this gacha action. Never write trophies.
 foreach(string k in new[]{"Coin","Cash","XP"})if(I(before,k)!=I(after,k)&&I(current,k)!=I(before,k)&&I(current,k)!=I(after,k))throw Fail("RecoveryConflict");
 foreach(string k in new[]{"Coin","Cash","XP"})if(I(before,k)!=I(after,k)) {
   if(k=="XP")u.ProfileFlexData["Progress"][xpField].asInt=I(after,k);
   else if(k=="Cash") RecordCashChange(u,I(current,k),I(after,k),(string)j["CashReason"]??"Gacha recovery");
   else u.ClientFlexData["Resource"][k].asInt=I(after,k);
 }
 var committed=Obj(j,"State");
 Save(u,committed);
 u.ProfileFlexData["Progress"]["PalacePrestige"].asInt=(int)Math.Floor(ItemProgress(u,Obj(committed,"Items"),I(committed,"RoomStage"))+1e-9);
 if(committed["PrestigeClaims"]!=null)u.ProfileFlexData["Progress"]["PalaceUnlocks"].asString=committed["PrestigeClaims"].ToString(Newtonsoft.Json.Formatting.None);
 RecoverGoldenPathV2Claim(u,j);
 u.ServerFlexData["GachaSafe"]["JournalJson"].asString="";
 if(committed["PalaceCoinsSpent"]!=null && I(after,"Coin")<I(before,"Coin") &&
    !((string)j["CashReason"]??"").StartsWith("Gacha_SetPalaceColor_",StringComparison.Ordinal))PublishPalaceSpend(u,committed);
 // Report only after the journal is cleared, including on recovery.
 ReportGachaSpend(u, before, after, (string)j["CashReason"] ?? "Gacha");

}

    private void ReportGachaSpend(User user, JObject before, JObject after, string reason)
    {
        try
        {
            int coins = I(before, "Coin") - I(after, "Coin");
            if (coins > 0 && (reason == "Gacha" || reason.StartsWith("Gacha_UpgradeItem_", StringComparison.Ordinal)))
                user.Analytics("drain_resource", coins, "coin_Palace Upgrade");
            else if (coins > 0 && reason.StartsWith("Gacha_SetPalaceColor_", StringComparison.Ordinal))
                user.Analytics("drain_resource", coins, "coin_Palace Color");

            int cash = I(before, "Cash") - I(after, "Cash");
            if (cash <= 0) return;
            if (reason.StartsWith("Gacha_BuyChest_", StringComparison.Ordinal))
                user.Analytics("drain_resource", cash, "cash_Chest Purchase");
            else if (reason.StartsWith("Gacha_SpeedupChest_", StringComparison.Ordinal))
                user.Analytics("drain_resource", cash, "cash_Chest Speedup");
            else if (reason.StartsWith("Gacha_StartParallelChest_", StringComparison.Ordinal))
                user.Analytics("drain_resource", cash, "cash_Chest Parallel");
        }
        catch (Exception error) { Debug.Log("Gacha spend analytics failed: " + error.Message); }
    }

    private JObject Load(User u)
    {

 Recover(u);string raw=u.ServerFlexData["GachaSafe"]["InventoryJson"].asStringDef("");JObject s;
 s=raw==""?new JObject():JObject.Parse(raw);
 bool reset=raw!=""&&(bool?)s[PalaceInventoryResetMarker]!=true;
 if(reset)ResetPalaceInventory(s);
 s[PalaceInventoryResetMarker]=true;
 s["Version"]=3;if(s["Revision"]==null)s["Revision"]=0L;
 if(s["Slots"]==null){var slots=new JArray();for(int i=0;i<Config(u)["ChestSlots"].AsInt;i++)slots.Add(JValue.CreateNull());s["Slots"]=slots;}
 if(s["CycleIndex"]==null)s["CycleIndex"]=0;if(s["FirstChestEarned"]==null)s["FirstChestEarned"]=false;
 
 foreach(string k in new[]{"Receipts","ProcessedMatches","SelectedItems"})if(s[k]==null)s[k]=new JObject();
 Normalize(u,s);ValidateState(u,s);
 if(reset){
   var wallet=Wallet(u);
   Commit(u,s,wallet,wallet);
 }else Save(u,s);
 return s;

}
    private void ResetPalaceInventory(JObject state)
    {
        state["Revision"] = checked(((long?)state["Revision"] ?? 0L) + 1);
        foreach (string key in new[] {
            "Items", "Slots", "SelectedItems", "LegacyRoomItem", "LastUpgrade",
            "FirstChestEarned", "CycleIndex", "PalaceTutorial", "Receipts", "LastMatch"
        })
            state.Remove(key);
        state["PrestigeClaims"] = new JObject();

        // Keep settlement IDs to prevent awarding the same match XP twice.
        var matches = state["ProcessedMatches"] as JObject;
        if (matches != null)
            foreach (var match in matches.Properties().Select(property => property.Value).OfType<JObject>())
                match["Chest"] = JValue.CreateNull();
    }
    // Config edits (MaxLevel, Start_level, ChestSlots, new items) must not lock a player's gacha.
    // Brings stored data back into the current config range instead of failing with InvalidState.
    private void Normalize(User u,JObject s)
    {
        var items=s["Items"] as JObject;if(items==null){items=new JObject();s["Items"]=items;}
        string retiredKey=LegacyRoomItemId.ToString();
        if(items[retiredKey]!=null){
            if(s["LegacyRoomItem"]==null)s["LegacyRoomItem"]=items[retiredKey].DeepClone();
            items.Remove(retiredKey);
        }
        Obj(s,"SelectedItems").Remove(retiredKey);
        int accountLevel=AccountLevel(u,I(Wallet(u),"XP"));
        NormalizeItems(u, items);
        UpdateRoomStage(u,s,accountLevel);
        var slots=s["Slots"] as JArray;if(slots==null){slots=new JArray();s["Slots"]=slots;}
        int count=Config(u)["ChestSlots"].AsInt;
        foreach(var chest in slots.OfType<JObject>())
        {
            if((bool?)chest["FirstChest"]!=true || (int?)chest["UnlockMinutes"]==0 && (long?)chest["ReadyUtcTicks"]>0)continue;
            long earnedAt=(long?)chest["EarnedUtcTicks"]??Now();
            chest["UnlockMinutes"]=0;
            chest["StartedUtcTicks"]=earnedAt;
            chest["ReadyUtcTicks"]=earnedAt;
        }
        while(slots.Count<count)slots.Add(JValue.CreateNull());
        for(int i=slots.Count-1;i>=count&&slots[i].Type==JTokenType.Null;i--)slots.RemoveAt(i);
    }
    private void NormalizeItems(User user, JObject items)
    {
        foreach (var config in Items(user))
        {
            string key = config["ItemId"].AsInt.ToString();
            int start = config["Type"].AsEntity["Start_level"].AsInt;
            int max = config["MaxLevel"].AsInt;
            var item = items[key] as JObject;
            if (item == null || item["Owned"] == null || item["Owned"].Type != JTokenType.Boolean)
            {
                bool owned = config["InitialOwned"].AsBool;
                item = new JObject { { "Owned", owned }, { "Level", owned ? start : 0 }, { "Cards", 0 } };
                items[key] = item;
            }

            var cards = item["Cards"];
            if (cards == null || cards.Type != JTokenType.Integer || (long)cards < 0 || (long)cards > int.MaxValue)
                item["Cards"] = 0;

            if (!(bool)item["Owned"])
            {
                item["Level"] = 0;
                continue;
            }

            var storedLevel = item["Level"];
            long level = storedLevel != null && storedLevel.Type == JTokenType.Integer ? (long)storedLevel : start;
            item["Level"] = (int)Math.Max(start, Math.Min(max, level));
        }
    }
    private void ValidateState(User u,JObject s)
    {
        if((long)s["Revision"]<0||!(s["Slots"] is JArray)||((JArray)s["Slots"]).Count!=Config(u)["ChestSlots"].AsInt)throw Fail("InvalidState");
        var items=Obj(s,"Items");foreach(var e in Items(u)){int id=e["ItemId"].AsInt;var it=items[id.ToString()] as JObject;if(it==null||it["Owned"]==null||it["Owned"].Type!=JTokenType.Boolean)throw Fail("InvalidState");int level=I(it,"Level");I(it,"Cards");if((bool)it["Owned"]){if(level<e["Type"].AsEntity["Start_level"].AsInt||level>e["MaxLevel"].AsInt)throw Fail("InvalidState");}else if(level!=0)throw Fail("InvalidState");}
    }
    private void Commit(User u,JObject s,JObject before,JObject after,string cashReason="Gacha")
    {
        ValidateState(u,s);foreach(string key in new[]{"Coin","Cash","XP","Trophy"})I(after,key);
        u.ServerFlexData["GachaSafe"]["JournalJson"].asString=new JObject{{"Before",before},{"After",after},{"State",s},{"AccountProgression",true},{"CashReason",cashReason}}.ToString(Newtonsoft.Json.Formatting.None);
        Recover(u);
    }
    private void AddCards(JObject item, int copies)
    {
        if (copies < 0) throw Fail("InvalidCards");
        long count = (long)I(item, "Cards") + copies;
        if (count > int.MaxValue) throw Fail("CardOverflow");
        item["Cards"] = (int)count;
    }
    private JObject PublicState(User u,JObject s)
    {
        int accountLevel=AccountLevel(u,I(Wallet(u),"XP"));
        var room=RoomProgress(u,s,accountLevel);
        int stage=I(room,"Stage");
        var visibleItems=(JObject)s["Items"].DeepClone();
        foreach(var item in Items(u)){
            if(item["UnlockRoomLevel"].AsInt<=stage)continue;
            int id=item["ItemId"].AsInt;
            if((bool)visibleItems[id.ToString()]["Owned"])continue;
            visibleItems[id.ToString()]["Owned"]=false;
            visibleItems[id.ToString()]["Level"]=0;
        }
        var result=new JObject{{"Version",2},{"Revision",s["Revision"].DeepClone()},{"Items",visibleItems},{"SelectedItems",s["SelectedItems"].DeepClone()},{"AccountLevel",accountLevel},{"RoomStage",stage},{"MaxArenaUnlocked",stage},{"RoomProgress",room},{"Wallet",Wallet(u)},{"ServerUtcTicks",Now()}};
        result["PalaceColors"] = PublicPalaceColors(s, visibleItems, stage);
        result["PrestigeClaims"]=s["PrestigeClaims"]??new JObject();
        result["PrestigeThresholds"]=new JArray(PrestigeThresholds(u));
        result["GoldenPath"]=new JObject{{"SeasonId",u.ClientFlexData["GoldenPath"]["SeasonId"].asStringDef("")},{"HandsWon",u.ClientFlexData["GoldenPath"]["HandsWon"].asIntDef(0)}};
        var slots=new JArray();foreach(var token in (JArray)s["Slots"]){if(token.Type==JTokenType.Null){slots.Add(JValue.CreateNull());continue;}var c=(JObject)token;slots.Add(new JObject{{"ChestId",c["ChestId"]},{"ChestType",c["ChestType"]},{"EarnedUtcTicks",c["EarnedUtcTicks"]},{"UnlockMinutes",c["UnlockMinutes"]},{"StartedUtcTicks",c["StartedUtcTicks"]},{"ReadyUtcTicks",c["ReadyUtcTicks"]},{"IsParallelUnlock",(bool?)c["IsParallelUnlock"]??false},{"FirstChest",c["FirstChest"]},{"RewardRow",c["RewardRow"].DeepClone()}});}
        result["PalaceTutorialEnabled"]=true;
        AddPalaceLayout(u, result);
        var tutorial=s["PalaceTutorial"] as JObject;
        if(tutorial!=null)result["PalaceTutorial"]=tutorial.DeepClone();
        result["Slots"]=slots;result["CycleIndex"]=s["CycleIndex"];result["LastMatch"]=s["LastMatch"]==null?JValue.CreateNull():s["LastMatch"].DeepClone();return result;
    }
    private void Reply(RPCResponse r,JObject value) {value["Status"]="Success";r.Echo(value);}
    private void Error(RPCResponse r,Exception e) {r.Echo(new JObject{{"Status","Error"},{"Code",e is InvalidOperationException?e.Message:"GachaInternalError"}});}
    private JObject Quote(User user, JObject state, int id)
    {
        RequireRoomItem(user, state, id);
        var definition = Item(user, id);
        var item = Obj(Obj(state, "Items"), id.ToString());
        if (!(bool)item["Owned"]) throw Fail("ItemLocked");
        int level = I(item, "Level");
        if (level >= MaxItemLevel(user, definition)) throw Fail("MaxLevel");

        int cards, coin;
        GetUpgradeCosts(definition, level, out cards, out coin);
        return new JObject {
            { "ItemId", id }, { "FromLevel", level }, { "ToLevel", level + 1 },
            { "CardsCost", cards }, { "CoinCost", coin }, { "XpGiven", 0 },
            { "CanUpgrade", I(item, "Cards") >= cards && CanPayPalaceUpgrade(Wallet(user), coin) }
        };
    }

    private int MaxItemLevel(User user, Entity definition)
    {
        return Math.Min(definition["MaxLevel"].AsInt, Config(user)["MaxLevel"].AsInt);
    }

    private void GetUpgradeCosts(Entity definition, int level, out int cards, out int coin)
    {
        var rarity = definition["Type"].AsEntity;
        cards = Exact(rarity["Count"].AsCurve.Evalulate(level));
        coin = Exact(rarity["Coin"].AsCurve.Evalulate(level));
        if (cards < 1) throw Fail("InvalidConfig");
    }

    // Release gate. GachaOpenToAll=true opens gacha for everyone; otherwise only GachaAccountIds (comma separated).
    private bool HasAccess(User u)
    {
        if (!(u.Version >= MinimumClientVersion)) return false;
        var settings=u.GetEntity("GachaInventory","Manager");if(settings==null)return false;
        if(settings.HasProperty("GachaOpenToAll")&&settings["GachaOpenToAll"].AsBool)return true;
        if(!settings.HasProperty("GachaAccountIds"))return false;
        return settings["GachaAccountIds"].AsString.Split(new[]{',',';','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Any(x=>string.Equals(x.Trim(),u.Id,StringComparison.Ordinal));
    }
    private void RequireAccess(User u){if(!HasAccess(u)||Arena(u)==0)throw Fail("GachaLocked");}

    // Fixed order: carpet, table, chair L/R/T/B, plant, roses, throne, clock, lion, books, fire, tea, chest, gramo.
    // Each number is x + 18*y + 504*flip. In V3 the first six items store 0-3 quarter turns instead of flip.
    // Ownership and levels never come from the layout.
    private static readonly int[] LegacyLayoutWidths = {10,4,2,2,2,2,3,3,4,3,4,5,2,4,4,4};
    private static readonly int[] LegacyLayoutHeights = {14,6,2,2,2,2,3,3,4,4,3,4,3,4,3,4};
    // V2 reserves one approximate base-contact rectangle per item, independent of appearance level.
    private static readonly int[] LayoutWidths = {10,4,2,2,2,2,2,2,4,3,3,3,2,4,4,3};
    private static readonly int[] LayoutHeights = {14,6,1,1,1,1,1,1,1,1,1,1,1,3,1,1};
    private static readonly float[] LayoutOffsetsX = {0,0,0,0,0,0,-.5f,-.5f,0,0,.5f,0,0,0,0,.5f};
    private static readonly float[] LayoutOffsetsY = {0,0,-.45f,-.3f,0,-.25f,-.5f,-.15f,.5f,.5f,.75f,.5f,-.3f,0,.45f,.9f};

    // Carpet and table swap width and height on odd quarter turns. The chairs only change their picture.
    private const int SpinningItems = 2, RotatingItems = 6;

    private bool ValidPalaceLayout(string raw, bool allowPreviousBounds = false)
    {
        if (string.IsNullOrEmpty(raw) || raw.Length > 83 ||
            (!raw.StartsWith("[1,") && !raw.StartsWith("[2,") && !raw.StartsWith("[3,")) || !raw.EndsWith("]"))
            return false;
        bool legacy = raw.StartsWith("[1,"), rotated = raw.StartsWith("[3,");
        int sideInset = legacy || allowPreviousBounds ? 0 : 1;
        var widths = legacy ? LegacyLayoutWidths : LayoutWidths;
        var heights = legacy ? LegacyLayoutHeights : LayoutHeights;
        var values = raw.Substring(3, raw.Length - 4).Split(',');
        if (values.Length != LayoutWidths.Length) return false;
        var occupied = new List<float[]>();
        for (int i = 0; i < values.Length; i++)
        {
            int n;
            int limit = rotated && i < RotatingItems ? 2016 : 1008;
            if (!int.TryParse(values[i], out n) || n < 0 || n >= limit || n.ToString() != values[i]) return false;
            int x = n % 18, y = n % 504 / 18;
            int w = widths[i], h = heights[i];
            if (rotated && i < SpinningItems && n / 504 % 2 == 1) { w = heights[i]; h = widths[i]; }
            float left = x + (legacy ? 0f : LayoutOffsetsX[i]);
            float top = y + (legacy ? 0f : LayoutOffsetsY[i]);
            if (left < sideInset || top < 0 || left + w > 18 - sideInset || top + h > 28) return false;
            if (i == 0) continue;
            foreach (var other in occupied)
                if (left < other[0] + other[2] && left + w > other[0] &&
                    top < other[1] + other[3] && top + h > other[1]) return false;
            occupied.Add(new[] {left, top, (float)w, (float)h});
        }
        return true;
    }

    // Optional on old accounts. A missing flex field must not break inventory or profile reads.
    private void AddPalaceLayout(User user, JObject result)
    {
        try
        {
            string raw = user.ServerFlexData["GachaSafe"]["LayoutJson"].asStringDef("");
            // Return older edge placements so the client can repair them without losing the saved arrangement.
            if (ValidPalaceLayout(raw, true)) result["LayoutJson"] = raw;
        }
        catch (Exception) { }
    }

    [RPC] public void SavePalaceLayout(RPCResponse response, User user, string layoutJson, string previous)
    {
        lock (Gate(user)) try
        {
            RequireAccess(user);
            if (!ValidPalaceLayout(layoutJson) || previous == null || previous.Length > 83)
                throw Fail("InvalidPalaceLayout");
            var field = user.ServerFlexData["GachaSafe"]["LayoutJson"];
            string current = field.asStringDef("");
            if (string.IsNullOrEmpty(current)) current = "[]";
            if (current != layoutJson)
            {
                if (current != previous) throw Fail("PalaceLayoutChanged");
                field.asString = layoutJson;
            }
            Reply(response, new JObject { {"LayoutJson", layoutJson} });
        }
        catch (Exception e) { Error(response, e); }
    }

    // Called by Manager > Profile. Refresh the public stat from the saved inventory.
    public JObject GetProfilePalace(User user)
    {
        var result = GetProfilePalaceV2(user);
        string raw = (string)result["LayoutJson"];
        if (!string.IsNullOrEmpty(raw)) result["LayoutJson"] = LegacyProfileLayout(raw);
        return result;
    }

    public JObject GetProfilePalaceV2(User user)
    {
        lock (Gate(user))
        {
            int savedStage = user.ProfileFlexData["Progress"]["MaxArenaUnlocked"].asIntDef(0);
            int stage = ReadArenaStage(user, savedStage);
            var publicItems = new JObject();
            var result = new JObject
            {
                { "RoomStage", stage },
                { "ItemPercent", 0d },
                { "Items", publicItems }
            };
            if (stage == 0)
            {
                SavePalaceCompletion(user, 0);
                return result;
            }

            string raw = user.ServerFlexData["GachaSafe"]["InventoryJson"].asStringDef("");
            var saved = string.IsNullOrEmpty(raw) ? null : JObject.Parse(raw);
            var items = new JObject();
            JObject palette = null;
            if (saved != null && (bool?)saved[PalaceInventoryResetMarker] == true)
            {
                items = saved["Items"] as JObject ?? new JObject();
                palette = saved["PalaceColors"] as JObject;
            }
            NormalizeItems(user, items);

            var roomColorRule = PalaceColorRules[LegacyRoomItemId];
            if (CanUsePalaceColors(LegacyRoomItemId, roomColorRule.Key, stage, items))
            {
                var roomColors = palette == null ? null : palette[LegacyRoomItemId.ToString()] as JObject;
                result["RoomColor"] = SelectedPalaceColor(roomColors, roomColorRule.Value);
            }

            foreach (var config in Items(user))
            {
                string key = config["ItemId"].AsInt.ToString();
                var item = (JObject)items[key];
                publicItems[key] = new JObject
                {
                    { "Owned", (bool)item["Owned"] },
                    { "Level", (int)item["Level"] },
                    { "StartLevel", config["Type"].AsEntity["Start_level"].AsInt },
                    { "MaxLevel", config["MaxLevel"].AsInt }
                };
                int id = config["ItemId"].AsInt;
                KeyValuePair<int, string> rule;
                if (PalaceColorRules.TryGetValue(id, out rule) && CanUsePalaceColors(id, rule.Key, stage, items))
                {
                    var colors = palette == null ? null : palette[key] as JObject;
                    publicItems[key]["Color"] = SelectedPalaceColor(colors, rule.Value);
                }
            }

            double itemPercent = ItemProgress(user, items, stage);
            result["ItemPercent"] = itemPercent;
            AddPalaceLayout(user, result);
            string layout = (string)result["LayoutJson"];
            if (layout != null && layout.StartsWith("[3,"))
            {
                // Released clients read LayoutJson and understand only V1 and V2.
                result["LayoutJsonV3"] = layout;
                result["LayoutJson"] = UnrotatedProfileLayout(layout);
            }
            SavePalaceCompletion(user, itemPercent);
            return result;
        }
    }

    // Display projection only. Never write these coordinates back to the owner's saved layout.
    private static readonly int[] LegacyLayoutShiftX = {0,0,0,0,0,0,-1,-1,0,0,0,-1,0,0,0,0};
    private static readonly int[] LegacyLayoutShiftY = {0,0,-2,-2,-1,-2,-3,-3,-3,-3,-2,-4,-2,-2,-2,-3};
    private static readonly int[] LegacyLayoutHomeX = {4,7,5,11,8,8,2,13,7,1,13,0,14,1,7,13};
    private static readonly int[] LegacyLayoutHomeY = {7,11,13,13,9,17,1,1,2,5,7,14,16,22,23,22};

    private string LegacyProfileLayout(string raw)
    {
        if (!ValidPalaceLayout(raw, true)) return null;
        return raw.StartsWith("[1,") ? raw : FitLegacyLayout(raw);
    }

    // Display projection of a V3 layout: every rotating item returns to its original direction.
    private string UnrotatedProfileLayout(string raw)
    {
        var values = raw.Substring(3, raw.Length - 4).Split(',');
        var packed = new int[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            int n = int.Parse(values[i]);
            packed[i] = n;
            if (i >= RotatingItems) continue;
            int x = n % 18, y = n % 504 / 18, turns = n / 504;
            if (i < SpinningItems && turns % 2 == 1)
            {
                // Keep the center of the turned rectangle.
                x += (LayoutHeights[i] - LayoutWidths[i]) / 2;
                y = Math.Max(0, Math.Min(28 - LayoutHeights[i], y - (LayoutHeights[i] - LayoutWidths[i]) / 2));
            }
            // Side chairs (2 = left, 3 = right) can show both sides with the mirror flag.
            bool flip = (i == 2 && turns != 1) || (i == 3 && turns == 3);
            packed[i] = x + 18 * y + (flip ? 504 : 0);
        }
        string result = "[2," + string.Join(",", packed) + "]";
        return ValidPalaceLayout(result, true) ? result : FitLegacyLayout(result);
    }

    private string FitLegacyLayout(string raw)
    {
        var values = raw.Substring(3, raw.Length - 4).Split(',');
        int count = values.Length;
        var nearX = new int[count]; var nearY = new int[count];
        var xs = new int[count]; var ys = new int[count];
        var flips = new bool[count];
        for (int i = 0; i < count; i++)
        {
            int n = int.Parse(values[i]);
            nearX[i] = n % 18 + LegacyLayoutShiftX[i];
            nearY[i] = n % 504 / 18 + LegacyLayoutShiftY[i];
            flips[i] = n >= 504;
        }

        // Keep the exact visual displacement whenever the larger V1 boxes permit it.
        bool exact = true;
        for (int i = 0; i < count; i++)
        {
            if (!LegacyCellFits(i, nearX[i], nearY[i], nearX, nearY, count)) { exact = false; break; }
        }
        if (exact) { xs = nearX; ys = nearY; }
        else
        {
            for (int i = 0; i < count; i++)
            {
                int x, y;
                if (!FindLegacyCell(i, nearX[i], nearY[i], xs, ys, i, out x, out y))
                {
                    // A valid starting arrangement guarantees that no item is lost to fragmentation.
                    xs = (int[])LegacyLayoutHomeX.Clone(); ys = (int[])LegacyLayoutHomeY.Clone();
                    break;
                }
                xs[i] = x; ys[i] = y;
            }
            // Refine after every item has a place, allowing earlier blockers to move out of the way.
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    int x, y;
                    if (!FindLegacyCell(i, nearX[i], nearY[i], xs, ys, count, out x, out y)) continue;
                    int oldDistance = (xs[i] - nearX[i]) * (xs[i] - nearX[i]) + (ys[i] - nearY[i]) * (ys[i] - nearY[i]);
                    int distance = (x - nearX[i]) * (x - nearX[i]) + (y - nearY[i]) * (y - nearY[i]);
                    if (distance >= oldDistance) continue;
                    xs[i] = x; ys[i] = y; moved = true;
                }
                if (!moved) break;
            }
        }
        var packed = new int[count];
        for (int i = 0; i < count; i++) packed[i] = xs[i] + 18 * ys[i] + (flips[i] ? 504 : 0);
        return "[1," + string.Join(",", packed) + "]";
    }

    private bool LegacyCellFits(int index, int x, int y, int[] xs, int[] ys, int count)
    {
        int w = LegacyLayoutWidths[index], h = LegacyLayoutHeights[index];
        if (x < 0 || y < 0 || x + w > 18 || y + h > 28) return false;
        if (index == 0) return true; // Carpet and furniture do not collide.
        for (int other = 1; other < count; other++)
        {
            if (other == index) continue;
            if (x < xs[other] + LegacyLayoutWidths[other] && x + w > xs[other] &&
                y < ys[other] + LegacyLayoutHeights[other] && y + h > ys[other]) return false;
        }
        return true;
    }

    private bool FindLegacyCell(int index, int nearX, int nearY, int[] xs, int[] ys, int count, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        int best = int.MaxValue;
        for (int y = 0; y <= 28 - LegacyLayoutHeights[index]; y++)
        for (int x = 0; x <= 18 - LegacyLayoutWidths[index]; x++)
        {
            int distance = (x - nearX) * (x - nearX) + (y - nearY) * (y - nearY);
            if (distance >= best || !LegacyCellFits(index, x, y, xs, ys, count)) continue;
            best = distance; bestX = x; bestY = y;
        }
        return best != int.MaxValue;
    }

    [RPC] public void GetMatchXp(RPCResponse response,User user,string sessionId)
    {
        lock(Gate(user))try{
            if(!(user.Version>=MinimumClientVersion))throw Fail("GachaLocked");
            if(string.IsNullOrEmpty(sessionId)||sessionId.Length>128)throw Fail("MissingMatchIdentity");
            Recover(user);
            string raw=user.ServerFlexData["GachaSafe"]["InventoryJson"].asStringDef("");
            var processed=raw.Length==0?null:JObject.Parse(raw)["ProcessedMatches"] as JObject;
            var receipt=processed==null?null:processed[sessionId];
            if(receipt==null||receipt["XpGiven"]==null)throw Fail("MatchProgressPending");
            Reply(response,new JObject{{"XpGiven",(int)receipt["XpGiven"]}});
        }catch(Exception error){Error(response,error);}
    }
    // Server-only entry point: use the same release gate, recovery and normalization as palace upgrades.
    public JObject GetThrowableUnlockItems(User user)
    {
        lock (Gate(user))
        {
            if (!HasAccess(user) || Arena(user) == 0) return new JObject();
            return (JObject)Obj(Load(user), "Items").DeepClone();
        }
    }

    [RPC] public void GetInventory(RPCResponse response,User user){GetState(response,user);}
    [RPC] public void GetState(RPCResponse response,User user){lock(Gate(user))try{RequireAccess(user);var s=Load(user);EnsureFirstChest(user,s);Reply(response,PublicState(user,s));}catch(Exception e){Error(response,e);}}
    [RPC] public void GetUpgradeQuote(RPCResponse response,User user,int itemId){lock(Gate(user))try{RequireAccess(user);Reply(response,Quote(user,Load(user),itemId));}catch(Exception e){Error(response,e);}}
    [RPC] public void GetCatalog(RPCResponse response,User user)
    {
        lock(Gate(user))try {
            RequireAccess(user);var items=new JArray();foreach(var e in Items(user)){var rarity=e["Type"].AsEntity;items.Add(new JObject{{"ItemId",e["ItemId"].AsInt},{"Name",e._Entity.name},{"Title",e["Title"].AsString},{"Rarity",rarity._Entity.name},{"UnlockRoomLevel",e["UnlockRoomLevel"].AsInt},{"MaxLevel",e["MaxLevel"].AsInt},{"StartLevel",rarity["Start_level"].AsInt}});}
            var rarities=new JArray();foreach(string name in RarityNames){var e=user.GetEntity(name,"GachaRarity");var curve=new JArray();for(int index=0;index<Config(user)["MaxLevel"].AsInt;index++)curve.Add(new JObject{{"Index",index},{"Count",Exact(e["Count"].AsCurve.Evalulate(index))},{"Coin",Exact(e["Coin"].AsCurve.Evalulate(index))},{"XP",Exact(e["Xp"].AsCurve.Evalulate(index))}});rarities.Add(new JObject{{"Name",name},{"StartLevel",e["Start_level"].AsInt},{"CoinCost",e["CoinCost"].AsInt},{"CashValuePerCard",e["GemCost"].AsFloat},{"Curve",curve}});}
            var chests=new JArray();
            foreach(string name in ChestNames){
                var e=Chest(user,name);
                var rows=new JArray();
                for(int level=0;level<=AccountThresholds(user).Length;level++){
                    var row=new JObject{{"AccountLevel",level}};
                    foreach(string key in RewardKeys)row[key]=Exact(e[key].AsCurve.Evalulate(Math.Max(4,level)));
                    rows.Add(row);
                }
                var c=new JObject{{"Name",name},{"Title",e["Title"].AsString},{"UnlockAccountLevel",0},{"UnlockArena",1},{"ParallelStartCashCost",e.HasProperty("ParallelStartCashCost")?e["ParallelStartCashCost"].AsInt:0},{"UnlockMinutes",e["UnlockMinutes"].AsInt},{"Rows",rows},{"RareFactor",e["rareFactor"].AsFloat},{"EpicFactor",e["epicFactor"].AsFloat},{"LegendaryFactor",e["legendaryFactor"].AsFloat}};
                if(name.StartsWith("Shop"))c["CashCost"]=user.GetEntity(name,"GachaShop")["GemCost"].AsInt;
                chests.Add(c);
            }
            Reply(response,new JObject{{"Items",items},{"Rarities",rarities},{"Chests",chests},{"AccountXpThresholds",new JArray(AccountThresholds(user))},{"ChestSlots",Config(user)["ChestSlots"].AsInt},{"SpeedupMinutesPerCash",Config(user)["SpeedupMinutesPerCash"].AsInt},{"ParallelUnlockEnabled",true},{"PremiumQueueEnabled",false},{"DirectCardCashPurchaseEnabled",false}});

        }catch(Exception e){Error(response,e);}
    }
    [RPC] public void UpgradeItem(RPCResponse response,User user,int itemId,int expectedLevel)
    {
        lock(Gate(user))try {
            RequireAccess(user);var s=Load(user);RequireRoomItem(user,s,itemId);var i=(JObject)s["Items"][itemId.ToString()];var last=s["LastUpgrade"] as JObject;
            if(last!=null&&(int)last["ItemId"]==itemId&&(int)last["FromLevel"]==expectedLevel&&I(i,"Level")==expectedLevel+1){var replay=(JObject)last.DeepClone();replay["Replayed"]=true;replay["Revision"]=s["Revision"];Reply(response,replay);return;}
            if(I(i,"Level")!=expectedLevel)throw Fail("StaleLevel");var q=Quote(user,s,itemId);if(I(i,"Cards")<(int)q["CardsCost"])throw Fail("InsufficientCards");
            var before=Wallet(user);var after=(JObject)before.DeepClone();SpendPalaceUpgradeCoins(user, s, after, (int)q["CoinCost"]);
            i["Cards"]=I(i,"Cards")-(int)q["CardsCost"];i["Level"]=expectedLevel+1;UpdateRoomStage(user,s,AccountLevel(user,I(after,"XP")));s["LastUpgrade"]=q.DeepClone();s["Revision"]=(long)s["Revision"]+1;Commit(user,s,before,after);q["Revision"]=s["Revision"];Reply(response,q);
        }catch(Exception ex){Error(response,ex);}
    }

    // All new mutations use a revision and request id. Cached retries replay; old revisions never spend again.
    [RPC] public void Execute(RPCResponse response,User user,FlexData request)
    {
        lock(Gate(user))try {
            RequireAccess(user);var s=Load(user);string id=request["RequestId"].asString,action=request["Action"].asString,payload=request["Payload"].asStringDef("{}");long revision;
            if(string.IsNullOrEmpty(id)||id.Length>64||!long.TryParse(request["Revision"].asString,out revision)||revision<0||payload.Length>2048)throw Fail("InvalidRequest");
            var p=JObject.Parse(payload);string signature=action+"|"+revision+"|"+p.ToString(Newtonsoft.Json.Formatting.None);var receipts=Obj(s,"Receipts");
            if(receipts[id]!=null){var cached=(JObject)receipts[id];if((string)cached["Signature"]!=signature)throw Fail("RequestIdConflict");var replay=(JObject)cached["Result"].DeepClone();replay["Replayed"]=true;Reply(response,replay);return;}
            if(revision!=(long)s["Revision"])throw Fail("StaleRevision");var before=Wallet(user);var after=(JObject)before.DeepClone();JObject result;
            switch(action){
                case "ClaimPrestige":result=ClaimPrestige(user,s,I(p,"Threshold"));break;
                case "GrantTestChest":result=GrantTestChest(user,s,(string)p["ChestType"],(bool?)p["ReadyImmediately"]??true);break;
                case "StartParallelChest":result=StartParallel(user,s,after,(string)p["ChestId"],p["MaxCashCost"]==null?-1:I(p,"MaxCashCost"));break;
                case "StartChest":result=Start(user,s,(string)p["ChestId"]);break;
                case "OpenChest":result=Open(user,s,after,(string)p["ChestId"],false);break;
                case "SpeedupChest":result=Open(user,s,after,(string)p["ChestId"],true,p["MaxCashCost"]==null?-1:I(p,"MaxCashCost"));break;
                case "BuyChest":result=Buy(user,s,after,(string)p["Offer"],p["MaxCashCost"]==null?-1:I(p,"MaxCashCost"));break;
                case "SelectAppearance":result=Select(user,s,I(p,"ItemId"),I(p,"Level"));break;
                case "SetPalaceColor":result=SetPalaceColor(s,after,I(p,"ItemId"),(string)p["Color"],I(p,"MaxCoinCost"));break;
                case "UpgradeItem":result=UpgradeAction(user,s,after,I(p,"ItemId"),I(p,"ExpectedLevel"));break;
                default:throw Fail("InvalidAction");
            }
            s["Revision"]=(long)s["Revision"]+1;result["Revision"]=s["Revision"];receipts[id]=new JObject{{"Signature",signature},{"Result",result.DeepClone()}};
            while(receipts.Count>64){var first=receipts.Properties().First();first.Remove();}
            Commit(user,s,before,after,"Gacha_"+action+"_"+id);Reply(response,result);
        }catch(Exception e){Error(response,e);}
    }
    private int[] PrestigeThresholds(User user)
    {
        return user.GetEntity("Main","GachaRoom")["ItemProgressRequirements"].AsString.Split(',').Select(int.Parse).ToArray();
    }
    private JObject ClaimPrestige(User user,JObject state,int threshold)
    {
        int index=Array.IndexOf(PrestigeThresholds(user),threshold);
        if(index<0 || index>=6)throw Fail("InvalidPrestige");
        if(state["PrestigeClaims"]==null)state["PrestigeClaims"]=new JObject();
        var claimed=Obj(state,"PrestigeClaims");
        string key=threshold.ToString();
        if(claimed[key]!=null)throw Fail("AlreadyClaimed");
        if(ItemProgress(user,Obj(state,"Items"),I(state,"RoomStage"))+1e-9<threshold)throw Fail("PrestigeLocked");
        string reward=new[]{"Silver","PalaceFrame","Golden","PalaceEntrance","Magical","PalaceThemeAndBadge"}[index];
        var receipt=new JObject{{"Threshold",threshold},{"Reward",reward}};
        if(index%2==0){
            var slots=(JArray)state["Slots"];
            int slot=-1;
            for(int i=0;i<slots.Count;i++)if(slots[i].Type==JTokenType.Null){slot=i;break;}
            if(slot<0)throw Fail("NoFreeSlot");
            if(!HasEligible(user,state))throw Fail("NoEligibleCards");
            slots[slot]=Snapshot(user,state,reward,false);
            receipt["Slot"]=slot;
        }
        claimed[key]=receipt.DeepClone();
        return receipt;
    }
    private JObject UpgradeAction(User u,JObject s,JObject wallet,int id,int level)
    {
        Item(u,id);var item=(JObject)s["Items"][id.ToString()];if(I(item,"Level")!=level)throw Fail("StaleLevel");var q=Quote(u,s,id);if(I(item,"Cards")<(int)q["CardsCost"])throw Fail("InsufficientCards");SpendPalaceUpgradeCoins(u, s, wallet, (int)q["CoinCost"]);item["Cards"]=I(item,"Cards")-(int)q["CardsCost"];item["Level"]=level+1;UpdateRoomStage(u,s,AccountLevel(u,I(wallet,"XP")));s["LastUpgrade"]=q.DeepClone();return q;
    }
    private JObject Find(JObject s,string id,out int index) {if(string.IsNullOrEmpty(id))throw Fail("InvalidChestId");var slots=(JArray)s["Slots"];for(index=0;index<slots.Count;index++)if(slots[index] is JObject && (string)slots[index]["ChestId"]==id)return (JObject)slots[index];throw Fail("ChestNotFound");}
    private JObject Start(User u,JObject s,string id)
    {

 int index;var c=Find(s,id,out index);if((long)c["ReadyUtcTicks"]>0)throw Fail("ChestAlreadyStarted");
 long now=Now();foreach(var t in (JArray)s["Slots"])if(t is JObject&&(long)t["ReadyUtcTicks"]>now&&!((bool?)t["IsParallelUnlock"]??false))throw Fail("AnotherChestUnlocking");
 c["IsParallelUnlock"]=false;c["StartedUtcTicks"]=now;c["ReadyUtcTicks"]=checked(now+(long)(int)c["UnlockMinutes"]*TimeSpan.TicksPerMinute);return new JObject{{"ChestId",id},{"ReadyUtcTicks",c["ReadyUtcTicks"]}};

}
    private JObject Open(User u,JObject s,JObject wallet,string id,bool speed,int maxCashCost=-1)
    {
        int index;var c=Find(s,id,out index);long ready=(long)c["ReadyUtcTicks"],now=Now();int cost=0;
        if(ready==0)throw Fail("ChestNotStarted");if(ready>now){if(!speed)throw Fail("ChestNotReady");int unit=Config(u)["SpeedupMinutesPerCash"].AsInt;if(unit<1)throw Fail("InvalidConfig");cost=checked((int)Math.Ceiling((ready-now)/(double)TimeSpan.TicksPerMinute/unit));if(maxCashCost>=0&&cost>maxCashCost)throw Fail("PriceChanged");Delta(wallet,"Cash",-cost);}
        bool first=(bool?)c["FirstChest"]==true;
        if(!first)FilterPool(u,s,c);
        var reward=first?FirstPalaceChestReward(u,s,wallet,c):Roll(c);
        ApplyReward(u,s,wallet,reward);
        ((JArray)s["Slots"])[index]=JValue.CreateNull();
        var result=new JObject{{"ChestId",id},{"ChestType",c["ChestType"]},{"CashSpent",cost},{"Reward",reward}};
        var tutorial=s["PalaceTutorial"] as JObject;
        if(first && tutorial!=null && (string)tutorial["ChestId"]==id)
            result["PalaceTutorial"]=tutorial.DeepClone();
        return result;
    }

    private JObject FirstPalaceChestReward(User user,JObject state,JObject wallet,JObject chest)
    {
        const int tableId=1, rugId=3;
        var cards=JObject.Parse(Config(user)["FirstChestItems"].AsString);
        foreach(var entry in cards.Properties().ToList())
            if(!Eligible(user,state,Item(user,int.Parse(entry.Name))))cards.Remove(entry.Name);
        var row=Obj(chest,"RewardRow");
        int coin=RandomInt(I(row,"minCoin"),I(row,"maxCoin"));
        int tutorialBonus=0;
        int roomStage = I(state, "RoomStage");
        foreach(int id in new[]{tableId,rugId})
        {
            if(state["PalaceTutorial"]!=null)break;
            if(cards[id.ToString()]==null)continue;
            var definition = Item(user, id);
            if (definition["UnlockRoomLevel"].AsInt > roomStage) continue;
            string key = id.ToString();
            var item = Obj(Obj(state, "Items"), key);
            int start = definition["Type"].AsEntity["Start_level"].AsInt;
            if (((bool)item["Owned"] && I(item, "Level") != start) ||
                start >= MaxItemLevel(user, definition)) continue;

            int cardsCost, coinCost;
            GetUpgradeCosts(definition, start, out cardsCost, out coinCost);
            if(I(cards,key)<cardsCost)continue;
            long required = (long)MinimumPalaceCoinReserve + coinCost;
            if(required>int.MaxValue)throw Fail("InvalidFirstChestConfig");
            long shortfall=Math.Max(0L,required-I(wallet,"Coin")-coin);
            tutorialBonus=(int)shortfall;
            coin=checked(coin+tutorialBonus);
            state["PalaceTutorial"]=new JObject{{"ChestId",chest["ChestId"]},{"ItemId",id},{"FromLevel",start}};
            break;
        }
        return new JObject{{"Coin",coin},{"Cards",cards},{"TotalCards",cards.Properties().Sum(p=>(int)p.Value)},{"TutorialCoinBonus",tutorialBonus}};
    }
    private JObject Buy(User u,JObject s,JObject wallet,string offer,int maxCashCost)
    {
        if(offer!="ShopGiant"&&offer!="ShopLegendary"&&offer!="ShopRoyal")throw Fail("InvalidOffer");var e=u.GetEntity(offer,"GachaShop");if(e==null)throw Fail("MissingShopConfig");if(Arena(u)<1)throw Fail("OfferLocked");
        int cost=e["GemCost"].AsInt;if(cost<1)throw Fail("InvalidConfig");if(maxCashCost>=0&&cost>maxCashCost)throw Fail("PriceChanged");Delta(wallet,"Cash",-cost);var c=Snapshot(u,s,offer,false);var reward=Roll(c);ApplyReward(u,s,wallet,reward);return new JObject{{"Offer",offer},{"CashSpent",cost},{"Reward",reward}};
    }
    private JObject Snapshot(User u,JObject state,string name,bool first,int accountLevel=0)
    {
        var c=Chest(u,name);var cfg=Config(u);int level=accountLevel>0?accountLevel:AccountLevel(u,I(Wallet(u),"XP"));
        int room=I(RoomProgress(u,state,level),"Stage");
        var row=new JObject();foreach(string k in RewardKeys)row[k]=Exact(c[k].AsCurve.Evalulate(Math.Max(4,level)));
        if(first){row["totalCards"]=4;row["minDiffCards"]=3;row["maxDiffCards"]=3;row["GuaranteedRareCards"]=1;row["GuaranteedEpicCards"]=0;row["GuaranteedLegendaryCards"]=0;}
        if(I(row,"totalCards")<1||I(row,"minCoin")>I(row,"maxCoin")||I(row,"minDiffCards")>I(row,"maxDiffCards")||I(row,"maxDiffCards")<1)throw Fail("InvalidConfig");
        bool shop=name.StartsWith("Shop",StringComparison.Ordinal);
        var pool=new JArray();foreach(var e in Items(u)){int id=e["ItemId"].AsInt;bool owned=(bool)state["Items"][id.ToString()]["Owned"];if((e["UnlockRoomLevel"].AsInt<=room||shop&&owned)&&Eligible(u,state,e)){int rarity=Array.IndexOf(RarityNames,e["Type"].AsEntity._Entity.name);if(rarity<0)throw Fail("InvalidRarity");pool.Add(new JObject{{"Id",id},{"Rarity",rarity}});}}
        if(shop)for(int rarity=1;rarity<RarityNames.Length;rarity++){
            if(I(row,"Guaranteed"+RarityNames[rarity]+"Cards")==0||pool.OfType<JObject>().Any(x=>(int)x["Rarity"]==rarity))continue;
            int missingRarity=rarity;
            var fallback=Items(u).Where(e=>e["Type"].AsEntity._Entity.name==RarityNames[missingRarity])
                .OrderBy(e=>(bool)state["Items"][e["ItemId"].AsInt.ToString()]["Owned"])
                .ThenBy(e=>e["UnlockRoomLevel"].AsInt).FirstOrDefault();
            if(fallback==null)throw Fail("UnavailableGuarantee");
            pool.Add(new JObject{{"Id",fallback["ItemId"].AsInt},{"Rarity",missingRarity}});
        }
        var factors=new JArray();foreach(string k in new[]{"rareFactor","epicFactor","legendaryFactor"}){float f=c[k].AsFloat;if(float.IsNaN(f)||float.IsInfinity(f)||f<=0)throw Fail("InvalidConfig");factors.Add(f);}
        int minutes=c["UnlockMinutes"].AsInt;if(minutes<0)throw Fail("InvalidConfig");if(first)minutes=0;
        long now=Now();return new JObject{{"ChestId",Guid.NewGuid().ToString("N")},{"ChestType",name},{"EarnedUtcTicks",now},{"UnlockMinutes",minutes},{"StartedUtcTicks",first&&minutes==0?now:0},{"ReadyUtcTicks",first&&minutes==0?now:0},{"FirstChest",first},{"FirstTableCopies",first?cfg["FirstChestTableCards"].AsInt:0},{"RewardRow",row},{"Pool",pool},{"Factors",factors},{"SnapshotAccountLevel",level},{"SnapshotRoomStage",room},{"ConfigSource",cfg["SourceSHA256"].AsString}};
    }
    private static readonly System.Security.Cryptography.RandomNumberGenerator Rng=System.Security.Cryptography.RandomNumberGenerator.Create();
    private int RandomInt(int min,int max) {if(min>max)throw Fail("InvalidRandomRange");ulong range=(ulong)((long)max-min+1);byte[] b=new byte[4];uint v;ulong ceiling=(1UL<<32)/range*range;do{Rng.GetBytes(b);v=BitConverter.ToUInt32(b,0);}while((ulong)v>=ceiling);return checked((int)(min+(long)((ulong)v%range)));}
    private double RandomUnit() {return RandomInt(0,int.MaxValue)/(2147483648.0);}
    private bool HasCardItem(JObject state,int id)
    {
        return id==LegacyRoomItemId||(bool)state["Items"][id.ToString()]["Owned"];
    }
    private bool Eligible(User u,JObject state,Entity item)
    {
        return (int)state["Items"][item["ItemId"].AsInt.ToString()]["Level"]<MaxItemLevel(u,item);
    }
    private bool HasEligible(User u,JObject state)
    {
        int stage=I(state,"RoomStage");
        return Items(u).Any(e=>e["UnlockRoomLevel"].AsInt<=stage && Eligible(u,state,e));
    }
    private void FilterPool(User u,JObject state,JObject chest)
    {
        var pool=(JArray)chest["Pool"];
        for(int i=pool.Count-1;i>=0;i--)
            if(!Eligible(u,state,Item(u,(int)pool[i]["Id"])))pool.RemoveAt(i);
    }
    private JObject Roll(JObject c)
    {
        var row=Obj(c,"RewardRow");int total=I(row,"totalCards");var pool=(JArray)c["Pool"];if(pool.Count==0)throw Fail("NoEligibleCards");if(pool.Count>20)throw Fail("InvalidPool");int[] n=new int[4],size=new int[4];foreach(JObject v in pool)size[(int)v["Rarity"]]++;
        string[] guaranteed={"","GuaranteedRareCards","GuaranteedEpicCards","GuaranteedLegendaryCards"};
        int[] floors=new int[4];
        for(int k=1;k<4;k++){
            if(((string)c["ChestType"]).StartsWith("Shop") && size[k]==0 && I(row,guaranteed[k])>0)throw Fail("UnavailableGuarantee");
            double mean=size[k]==0?0:Math.Max(I(row,guaranteed[k]),k==3?(size[0]>0?total*(double)size[3]/size[0]/(double)c["Factors"][k-1]:0):total/(double)c["Factors"][k-1]);
            if(mean>total)throw Fail("InvalidRarityConfig");
            floors[k]=(int)Math.Floor(mean);
            n[k]=floors[k]+(RandomUnit()<mean-floors[k]?1:0);
        }
        int table=(bool)c["FirstChest"]?I(c,"FirstTableCopies"):0;
        n[0]=total-n[1]-n[2]-n[3];
        // Tutorial copies take priority over fractional extras, never over a guaranteed floor.
        for(int k=1;k<4&&n[0]<table;k++)if(n[k]>floors[k]){n[k]--;n[0]++;}
        if(n[0]<table)throw Fail("InvalidFirstChestConfig");
        if(size[0]==0 && n[0]>0) { int fallback=Array.FindIndex(size,x=>x>0); n[fallback]+=n[0]; n[0]=0; }
        // Reserve tutorial copies within the common allocation, never add cards above total.
        n[0]-=table;var rewards=new JObject();if(table>0)rewards["1"]=table;
        var candidates=new List<int[]>();int max=I(row,"maxDiffCards"),min=I(row,"minDiffCards");
        int maximumCount=0;
        for(int mask=1;mask<(1<<pool.Count);mask++){
            var chosen=new List<int>();int[] counts=new int[4];bool hasTable=false;
            for(int j=0;j<pool.Count;j++)if((mask&(1<<j))!=0){int id=(int)pool[j]["Id"],k=(int)pool[j]["Rarity"];chosen.Add(j);counts[k]++;if(id==1)hasTable=true;}
            // Reserve Table as a selected common item when tutorial copies exist.
            if(table>0&&!hasTable)continue;
            bool valid=true;for(int k=0;k<4;k++){int available=n[k]+(k==0?table:0);if((available==0&&counts[k]!=0)||(available>0&&(counts[k]==0||counts[k]>available)))valid=false;}
            if(!valid)continue;int limit=Math.Max(max,n.Count(x=>x>0)+(table>0&&n[0]==0?1:0));if(chosen.Count>limit)continue;
            // If all common copies are reserved, Table must be the only common item.
            if(table>0&&n[0]==0&&counts[0]!=1)continue;
            candidates.Add(chosen.ToArray());maximumCount=Math.Max(maximumCount,chosen.Count);
        }
        if(candidates.Count==0)throw Fail("NoRewardAllocation");int effectiveMin=Math.Min(min,maximumCount);candidates=candidates.Where(x=>x.Length>=effectiveMin).ToList();
        var lengths = candidates.Select(candidate => candidate.Length).Distinct().ToArray();
        int length = lengths[RandomInt(0, lengths.Length - 1)];
        var options = candidates.Where(candidate => candidate.Length == length).ToList();
        var subset = options[RandomInt(0, options.Count - 1)];
        for(int k=0;k<4;k++){
            var ids=subset.Where(j=>(int)pool[j]["Rarity"]==k).Select(j=>(int)pool[j]["Id"]).ToList();if(ids.Count==0)continue;
            int remaining=n[k];foreach(int id in ids){if(k==0&&table>0&&id==1)continue;if(remaining<1)throw Fail("NoRewardAllocation");rewards[id.ToString()]=1;remaining--;}
            // Symmetric random distribution after one positive copy per selected item.
            for(int t=ids.Count-1;t>0;t--){int j=RandomInt(0,t),tmp=ids[t];ids[t]=ids[j];ids[j]=tmp;}
            int q=remaining/ids.Count,r=remaining%ids.Count;for(int j=0;j<ids.Count;j++){string key=ids[j].ToString();rewards[key]=(rewards[key]==null?0:(int)rewards[key])+q+(j<r?1:0);}
        }
        // Previously earned snapshots may contain room cards. Keep their quantity as table cards.
        if(rewards[LegacyRoomItemId.ToString()]!=null){
            rewards["1"]=((int?)rewards["1"]??0)+(int)rewards[LegacyRoomItemId.ToString()];
            rewards.Remove(LegacyRoomItemId.ToString());
        }
        if(rewards.Properties().Sum(x=>(int)x.Value)!=total)throw Fail("CardConservationFailed");return new JObject{{"Coin",RandomInt(I(row,"minCoin"),I(row,"maxCoin"))},{"Cards",rewards},{"TotalCards",total}};
    }
    private void ApplyReward(User user, JObject state, JObject wallet, JObject reward)
    {
        Delta(wallet, "Coin", I(reward, "Coin"));
        var items = Obj(state, "Items");
        var newItemIds = new JArray();
        foreach (var card in Obj(reward, "Cards").Properties())
        {
            int copies = (int)card.Value;
            if (copies == 0) continue;
            var item = Obj(items, card.Name);
            AddCards(item, copies);
            if ((bool)item["Owned"]) continue;

            int id = int.Parse(card.Name);
            item["Level"] = Item(user, id)["Type"].AsEntity["Start_level"].AsInt;
            item["Owned"] = true;
            newItemIds.Add(id);
        }
        reward["NewItemIds"] = newItemIds;
    }
    private JObject Select(User u,JObject s,int id,int level){RequireRoomItem(u,s,id);var config=Item(u,id);if(!HasCardItem(s,id))throw Fail("ItemLocked");if(level<config["Type"].AsEntity["Start_level"].AsInt||level>(int)s["Items"][id.ToString()]["Level"])throw Fail("AppearanceLocked");s["SelectedItems"][id.ToString()]=level;return new JObject{{"ItemId",id},{"Level",level}};}


    private JObject StartParallel(User u,JObject s,JObject wallet,string id,int maxCashCost)
    {
        int index;var c=Find(s,id,out index);if((long)c["ReadyUtcTicks"]>0)throw Fail("ChestAlreadyStarted");
        long now=Now();var active=((JArray)s["Slots"]).OfType<JObject>().Where(x=>(long)x["ReadyUtcTicks"]>now).ToArray();
        if(active.Length==0)throw Fail("ParallelNotNeeded");if(active.Length>=2||active.Any(x=>(bool?)x["IsParallelUnlock"]??false))throw Fail("ParallelLimitReached");
        var config=Chest(u,(string)c["ChestType"]);int cost=config.HasProperty("ParallelStartCashCost")?config["ParallelStartCashCost"].AsInt:0;
        if(cost<=0||(int)c["UnlockMinutes"]<=0)throw Fail("ParallelUnavailable");if(maxCashCost<0||cost>maxCashCost)throw Fail("PriceChanged");
        Delta(wallet,"Cash",-cost);c["IsParallelUnlock"]=true;c["StartedUtcTicks"]=now;c["ReadyUtcTicks"]=checked(now+(long)(int)c["UnlockMinutes"]*TimeSpan.TicksPerMinute);
        return new JObject{{"ChestId",id},{"CashSpent",cost},{"ReadyUtcTicks",c["ReadyUtcTicks"]}};
    }

    // Editor test helper: no public account can enable this using request data.
    private JObject GrantTestChest(User user,JObject s,string type,bool readyImmediately)
    {
        var settings=user.GetEntity("GachaInventory","Manager");
        if(settings==null||!settings.HasProperty("TestChestEnabled")||!settings["TestChestEnabled"].AsBool)throw Fail("TestChestDisabled");
        if(!settings.HasProperty("TestChestAccountIds"))throw Fail("TestChestForbidden");
        var allowed=settings["TestChestAccountIds"].AsString.Split(new[]{',',';','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim());
        if(!allowed.Any(x=>string.Equals(x,user.Id,StringComparison.Ordinal)))throw Fail("TestChestForbidden");
        if(Array.IndexOf(new[]{"Wooden","Silver","Golden","Magical"},type)<0)throw Fail("InvalidChest");
        var slots=(JArray)s["Slots"];int index=-1;for(int i=0;i<slots.Count;i++)if(slots[i].Type==JTokenType.Null){index=i;break;}
        if(index<0)throw Fail("ChestSlotsFull");
        var chest=Snapshot(user,s,type,false);
        if(readyImmediately){long now=Now();chest["UnlockMinutes"]=0;chest["StartedUtcTicks"]=now;chest["ReadyUtcTicks"]=now;}
        slots[index]=chest;
        return new JObject{{"TestChest",true},{"Slot",index},{"ChestId",chest["ChestId"]},{"ChestType",type},{"ReadyImmediately",readyImmediately}};
    }

    public void InitializeArena(User user)
    {
        lock(Gate(user)){
            if(HasAccess(user) && Arena(user)>0)EnsureFirstChest(user,Load(user));
        }
    }
    private void EnsureFirstChest(User user,JObject state)
    {
        if((bool)state["FirstChestEarned"] || !HasEligible(user,state))return;
        var slots=(JArray)state["Slots"];
        for(int i=0;i<slots.Count;i++){
            if(slots[i].Type!=JTokenType.Null)continue;
            var cycle=user.GetEntity("Main","GachaCycle");
            var sequence=cycle["Sequence"].AsString.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
            int ix=I(state,"CycleIndex");
            string address=sequence[ix%sequence.Length];
            if(!address.StartsWith("GachaChest>",StringComparison.Ordinal))throw Fail("InvalidCycle");
            slots[i]=Snapshot(user,state,address.Substring("GachaChest>".Length),true);
            state["FirstChestEarned"]=true;
            state["CycleIndex"]=(ix+1)%sequence.Length;
            state["Revision"]=(long)state["Revision"]+1;
            Save(user,state);
            return;
        }
    }

    private int RewardTableXp(User user,string mode)
    {
        if(string.IsNullOrEmpty(mode))return 0;
        var tables=JObject.Parse(Config(user)["RewardTableHands"].AsString);
        var value=tables[mode];
        return value==null?0:(int)value;
    }

    // The Tetra match-finished hook is the only caller. This is not a client RPC.
    public JObject RecordCompletedMatch(User user,string sessionId,string mode,bool winner)
    {
        return RecordSettledMatch(user,sessionId,mode,winner,RewardTableXp(user,mode));
    }

    public JObject RecordSettledMatch(User user,string sessionId,string mode,bool winner,int xp)
    {
        lock(Gate(user)){
            if(!(user.Version>=MinimumClientVersion))return new JObject{{"Status","Ignored"}};
            if(string.IsNullOrEmpty(sessionId)||sessionId.Length>128)throw Fail("MissingMatchIdentity");
            if(xp==0){
                InitializeArena(user);
                return new JObject{{"Status","Ignored"}};
            }
            var state=Load(user);
            var processed=Obj(state,"ProcessedMatches");
            if(processed[sessionId]!=null)return (JObject)processed[sessionId].DeepClone();
            var before=Wallet(user);
            var after=(JObject)before.DeepClone();
            Delta(after,"XP",xp);
            JObject earned=null;
            int afterLevel=AccountLevel(user,I(after,"XP"));
            bool palaceIsOpen=Arena(user)>0;
            UpdateRoomStage(user,state,afterLevel);
            bool first=!(bool)state["FirstChestEarned"];
            if(HasAccess(user)&&palaceIsOpen&&(winner||first)&&HasEligible(user,state)){
                var slots=(JArray)state["Slots"];
                int slot=-1;
                for(int i=0;i<slots.Count;i++)if(slots[i].Type==JTokenType.Null){slot=i;break;}
                if(slot>=0){
                    var cycle=user.GetEntity("Main","GachaCycle");
                    var sequence=cycle["Sequence"].AsString.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
                    int ix=I(state,"CycleIndex");
                    if(sequence.Length!=cycle["CycleCount"].AsInt||sequence.Length<1)throw Fail("InvalidCycle");
                    string address=sequence[ix%sequence.Length];
                    if(!address.StartsWith("GachaChest>",StringComparison.Ordinal))throw Fail("InvalidCycle");
                    string type=address.Substring("GachaChest>".Length);
                    var snapshot=Snapshot(user,state,type,first,afterLevel);
                    slots[slot]=snapshot;
                    state["CycleIndex"]=(ix+1)%sequence.Length;
                    state["FirstChestEarned"]=true;
                    earned=new JObject{{"Slot",slot},{"ChestId",snapshot["ChestId"]},{"ChestType",type}};
                }
            }
            var receipt=new JObject{{"Status","Success"},{"SessionId",sessionId},{"Mode",mode},{"IsWinner",winner},{"XpGiven",xp},{"Chest",earned}};
            processed[sessionId]=receipt.DeepClone();
            while(processed.Count>256)processed.Properties().First().Remove();
            state["LastMatch"]=receipt.DeepClone();
            state["Revision"]=(long)state["Revision"]+1;
            Commit(user,state,before,after);
            return receipt;
        }
    }

    private object CashHistoryGate(User user)
    {
        // A bounded set of locks shared by all script assemblies in this process.
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    private string CashCategory(string reason)
    {
        if (reason == "Welcome Gift") return "welcomeGift";
        if (reason == "Promo Code") return "promo";
        if (reason == "Buy Avatar") return "avatar";
        if (reason == "Card Skin") return "cardSkin";
        if (reason == "Throwable") return "throwable";
        if (reason == "Gacha" || reason == "Gacha recovery") return "gacha";
        if (string.IsNullOrEmpty(reason)) return "other";
        var ordinal = System.StringComparison.Ordinal;
        if (reason.StartsWith("Daily Reward Day_", ordinal)) return "dailyReward";
        if (reason.StartsWith("Golden Path level ", ordinal)) return "goldenPath";
        if (reason.StartsWith("Monthly Leaderboard Rank_", ordinal)) return "leaderboard";
        if (reason.StartsWith("WebShop_", ordinal)) return "webPurchase";
        if (reason.StartsWith("Market purchase_", ordinal)) return "marketPurchase";
        if (reason.StartsWith("Exchange ", ordinal)) return "exchange";
        if (reason.StartsWith("ReDeal_", ordinal)) return "redeal";
        if (reason.StartsWith("Buy_", ordinal)) return "booster";
        if (reason.StartsWith("Gacha_", ordinal)) return "gacha";
        if (reason.StartsWith("Chat Pack_", ordinal)) return "chatPack";
        if (reason.StartsWith("Sticker Pack_", ordinal)) return "stickerPack";
        return "other";
    }

    // Call while holding CashHistoryGate, from the balance read through this write.
    private void RecordCashChange(User user, int before, int after, string reason,
        string orderId = null, string product = null, int requested = 0, string refundCategory = null)
    {
        long delta = (long)after - before;
        bool hasOrder = requested > 0 && !string.IsNullOrWhiteSpace(orderId);
        if (delta == 0 && !hasOrder) return;

        const Newtonsoft.Json.Formatting compact = Newtonsoft.Json.Formatting.None;
        var cashHistory = user.ClientFlexData["CashHistory"];
        long utc = CashUnixTime(System.DateTime.UtcNow);
        var summary = new Newtonsoft.Json.Linq.JObject();
        string rawSummary = cashHistory["Summary"].asStringDef("");
        if (!string.IsNullOrEmpty(rawSummary))
        {
            try { summary = Newtonsoft.Json.Linq.JObject.Parse(rawSummary); }
            catch (Newtonsoft.Json.JsonException) { }
        }
        long since = CashReadTime(summary["t"] ?? summary["sinceUtc"]);
        var earned = CashReadTotals(summary, "e", "earned");
        var spent = CashReadTotals(summary, "s", "spent");
        var refunded = CashReadTotals(summary, "r", "refunded");
        var grants = CashReadGrants(summary);
        if (delta != 0)
        {
            var totals = delta < 0 ? spent : (refundCategory == null ? earned : refunded);
            string key = CashCategoryKey(refundCategory ?? CashCategory(reason));
            totals[key] = CashAmountToken(CashAmount(totals[key]), System.Math.Abs(delta));
        }

        if (hasOrder)
        {
            int channel = CashCategory(reason) == "webPurchase" ? 1 : 0;
            long previousCredited = 0;
            long previousRequested = 0;
            foreach (var token in grants)
            {
                var item = token as Newtonsoft.Json.Linq.JArray;
                if (item == null || item.Count < 5 || (string)item[0] != orderId ||
                    (string)item[1] != product || (int)item[4] != channel) continue;
                previousCredited = CashAmount(item[3]);
                previousRequested = item.Count > 5 ? CashAmount(item[5]) : previousCredited;
                item.Remove();
                break;
            }
            grants.Add(CashGrant(orderId, product, utc, channel,
                CashAmountToken(previousCredited, System.Math.Max(0L, delta)),
                CashAmountToken(previousRequested, requested)));
        }

        while (grants.Count > 5) grants.RemoveAt(0);
        var output = new Newtonsoft.Json.Linq.JObject { { "t", since == 0 ? utc : since } };
        if (earned.Count > 0) output["e"] = earned;
        if (spent.Count > 0) output["s"] = spent;
        if (refunded.Count > 0) output["r"] = refunded;
        if (grants.Count > 0) output["p"] = grants;
        string summaryJson = output.ToString(compact);
        if (delta != 0)
        {
            var recent = new Newtonsoft.Json.Linq.JArray();
            string rawRecent = cashHistory["Recent"].asStringDef("");
            if (!string.IsNullOrEmpty(rawRecent))
            {
                try { recent = Newtonsoft.Json.Linq.JArray.Parse(rawRecent); }
                catch (Newtonsoft.Json.JsonException) { }
            }
            var lastChange = new Newtonsoft.Json.Linq.JObject
            {
                { "before", before }, { "after", after }, { "reason", reason }
            };
            var recentOutput = new Newtonsoft.Json.Linq.JArray();
            for (int i = System.Math.Max(0, recent.Count - 9); i < recent.Count; i++)
            {
                var item = recent[i] as Newtonsoft.Json.Linq.JObject;
                if (item == null)
                {
                    if (recent[i] is Newtonsoft.Json.Linq.JArray) recentOutput.Add(recent[i]);
                    continue;
                }
                if (item["before"] == null || item["after"] == null) continue;
                long previousBefore = (long)item["before"];
                recentOutput.Add(new Newtonsoft.Json.Linq.JArray(CashReadTime(item["utc"]), previousBefore,
                    (long)item["after"] - previousBefore, (string)item["reason"]));
            }
            recentOutput.Add(new Newtonsoft.Json.Linq.JArray(utc, before, delta, reason));
            string recentJson = recentOutput.ToString(compact);

            user.ClientFlexData["Resource"]["Cash"].asInt = after;
            cashHistory["Recent"].asString = recentJson;
            user.ClientFlexData["Resource"]["CashChange"].asString = lastChange.ToString(compact);
        }
        cashHistory["Summary"].asString = summaryJson;
    }

    private long CashUnixTime(System.DateTime utc)
    {
        var epoch = new System.DateTime(1970, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
        return (utc.Ticks - epoch.Ticks) / System.TimeSpan.TicksPerSecond;
    }

    private long CashReadTime(Newtonsoft.Json.Linq.JToken value)
    {
        if (value == null) return 0;
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.Integer) return CashAmount(value);
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.Date)
            return CashUnixTime(((System.DateTimeOffset)value).UtcDateTime);
        System.DateTimeOffset parsed;
        if (value.Type == Newtonsoft.Json.Linq.JTokenType.String &&
            System.DateTimeOffset.TryParse((string)value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out parsed))
            return CashUnixTime(parsed.UtcDateTime);
        return 0;
    }

    private string CashCategoryKey(string category)
    {
        switch (category)
        {
            case "welcomeGift": return "w";
            case "promo": return "p";
            case "avatar": return "a";
            case "cardSkin": return "s";
            case "throwable": return "t";
            case "gacha": return "g";
            case "dailyReward": return "d";
            case "goldenPath": return "h";
            case "leaderboard": return "l";
            case "webPurchase": return "b";
            case "marketPurchase": return "m";
            case "exchange": return "e";
            case "redeal": return "r";
            case "booster": return "u";
            case "chatPack": return "c";
            case "stickerPack": return "k";
            default: return "o";
        }
    }

    private Newtonsoft.Json.Linq.JObject CashReadTotals(Newtonsoft.Json.Linq.JObject summary, string key, string oldKey)
    {
        var current = summary[key] as Newtonsoft.Json.Linq.JObject;
        if (current != null) return current;
        var totals = new Newtonsoft.Json.Linq.JObject();
        var old = summary[oldKey] as Newtonsoft.Json.Linq.JObject;
        if (old == null) return totals;
        foreach (var item in old.Properties())
        {
            long amount = CashAmount(item.Value);
            if (amount == 0) continue;
            string category = CashCategoryKey(item.Name);
            totals[category] = CashAmountToken(CashAmount(totals[category]), amount);
        }
        return totals;
    }

    private Newtonsoft.Json.Linq.JArray CashReadGrants(Newtonsoft.Json.Linq.JObject summary)
    {
        var current = summary["p"] as Newtonsoft.Json.Linq.JArray;
        if (current != null) return current;
        var grants = new Newtonsoft.Json.Linq.JArray();
        var old = summary["purchaseGrants"] as Newtonsoft.Json.Linq.JArray;
        if (old == null) return grants;
        for (int i = System.Math.Max(0, old.Count - 5); i < old.Count; i++)
        {
            var item = old[i] as Newtonsoft.Json.Linq.JObject;
            if (item == null || item["requested"] == null || item["credited"] == null) continue;
            grants.Add(CashGrant((string)item["orderId"], (string)item["product"], CashReadTime(item["utc"]),
                (string)item["channel"] == "webPurchase" ? 1 : 0, item["credited"], item["requested"]));
        }
        return grants;
    }

    private Newtonsoft.Json.Linq.JArray CashGrant(string orderId, string product, long utc, int channel,
        Newtonsoft.Json.Linq.JToken credited, Newtonsoft.Json.Linq.JToken requested)
    {
        var grant = new Newtonsoft.Json.Linq.JArray(orderId, product, utc, credited, channel);
        if (CashAmount(credited) != CashAmount(requested)) grant.Add(requested);
        return grant;
    }

    private long CashAmount(Newtonsoft.Json.Linq.JToken value)
    {
        long amount;
        return value != null && long.TryParse(value.ToString(), out amount) && amount > 0 ? amount : 0;
    }

    private Newtonsoft.Json.Linq.JValue CashAmountToken(long previous, long amount)
    {
        long next = previous + System.Math.Min(long.MaxValue - previous, amount);
        return next <= 9007199254740991L
            ? new Newtonsoft.Json.Linq.JValue(next)
            : new Newtonsoft.Json.Linq.JValue(next.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }


    // Server-only entry point for Manager > GoldenPathV2.
    public JObject GrantGoldenPathV2Reward(User user, string season, DateTime seasonEndUtc, int level, bool premium, JObject reward)
    {
        lock (Gate(user))
        {
            Recover(user);
            if (DateTime.UtcNow >= seasonEndUtc)
                return GoldenPathClaimError("RewardsChanged");
            var progress = user.ClientFlexData["GoldenPath"];
            if (progress["SeasonId"].asStringDef("") != season)
                return GoldenPathClaimError("SeasonSyncRequired");
            if (level < 1 || level > 30 || progress["HandsWon"].asIntDef(0) < level * 2)
                return GoldenPathClaimError("LevelLocked");
            if (premium && user.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) != 1)
                return GoldenPathClaimError("PremiumRequired");

            string claimKey = premium ? "ClaimedPremium" : "ClaimedFree";
            string mark = level.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",";
            string kind = (string)reward["Kind"];
            string receiptKey = claimKey + level.ToString(System.Globalization.CultureInfo.InvariantCulture);
            bool alreadyClaimed = progress[claimKey].asStringDef(",").Contains("," + mark);
            if (alreadyClaimed && kind != "Chest")
                return GoldenPathClaimError("AlreadyClaimed");

            var state = Load(user);
            var receipts = state["GoldenPathV2Receipts"] as JObject;
            if ((string)(receipts == null ? null : receipts["SeasonId"]) != season)
                receipts = new JObject { { "SeasonId", season } };
            if (alreadyClaimed)
            {
                var previous = receipts[receiptKey] as JObject;
                return previous == null ? GoldenPathClaimError("AlreadyClaimed") : (JObject)previous.DeepClone();
            }

            var before = Wallet(user);
            var after = (JObject)before.DeepClone();
            var receipt = new JObject { { "Status", "Success" }, { "Reward", reward.DeepClone() } };
            string currency = kind;
            int amount;
            if (kind == "Chest")
            {
                JObject contents = RollGoldenPathChest(user, state, (string)reward["ChestType"], I(before, "XP"));
                currency = "Coin";
                amount = I(contents, currency);
                if ((long)I(before, currency) + amount > int.MaxValue)
                    return GoldenPathClaimError("WalletLimit");

                ApplyReward(user, state, after, contents);
                if (Obj(contents, "Cards").Count > 0)
                    state["Revision"] = checked((long)state["Revision"] + 1);
                receipt["ChestContents"] = contents;
                receipts[receiptKey] = receipt.DeepClone();
                state["GoldenPathV2Receipts"] = receipts;
            }
            else
            {
                if (kind != "Coin" && kind != "Cash")
                    throw Fail("InvalidGoldenPathReward");
                amount = I(reward, "Amount");
                if (amount == 0 || (long)I(before, kind) + amount > int.MaxValue)
                    return GoldenPathClaimError("WalletLimit");
                Delta(after, kind, amount);
            }

            ValidateState(user, state);
            if (DateTime.UtcNow >= seasonEndUtc || progress["SeasonId"].asStringDef("") != season)
                return GoldenPathClaimError("RewardsChanged");

            string reason = "Golden Path level " + level + (premium ? " premium" : " free");
            user.ServerFlexData["GachaSafe"]["JournalJson"].asString = new JObject
            {
                { "Before", before }, { "After", after }, { "State", state },
                { "AccountProgression", true }, { "CashReason", reason },
                { "GoldenPathClaim", new JObject { { "SeasonId", season }, { "Key", claimKey }, { "Mark", mark } } }
            }.ToString(Newtonsoft.Json.Formatting.None);
            Recover(user);
            if (amount > 0)
            {
                try { user.Analytics("source_resource", amount, currency.ToLowerInvariant() + "_Golden Path"); }
                catch (Exception error) { Debug.Log("GoldenPathV2 analytics failed: " + error.Message); }
            }
            return receipt;
        }
    }

    private JObject RollGoldenPathChest(User user, JObject state, string type, int accountXp)
    {
        int accountLevel = AccountLevel(user, accountXp);
        if (HasAccess(user) && Arena(user)>0 && HasEligible(user,state))
            return Roll(Snapshot(user, state, type, false, accountLevel));

        var config = Chest(user, type);
        int minCoin = Exact(config["minCoin"].AsCurve.Evalulate(Math.Max(4,accountLevel)));
        int maxCoin = Exact(config["maxCoin"].AsCurve.Evalulate(Math.Max(4,accountLevel)));
        return new JObject
        {
            { "Coin", RandomInt(minCoin, maxCoin) }, { "Cards", new JObject() }, { "TotalCards", 0 }
        };
    }

    private static JObject GoldenPathClaimError(string code)
    {
        return new JObject { { "Status", "Error" }, { "Code", code } };
    }

    private void RecoverGoldenPathV2Claim(User user, JObject journal)
    {
        var claim = journal["GoldenPathClaim"] as JObject;
        if (claim == null)
            return;

        var progress = user.ClientFlexData["GoldenPath"];
        if (progress["SeasonId"].asStringDef("") != (string)claim["SeasonId"])
            return;

        string key = (string)claim["Key"];
        string mark = (string)claim["Mark"];
        string list = progress[key].asStringDef(",");
        if (string.IsNullOrEmpty(list))
            list = ",";
        if (!list.Contains("," + mark))
            progress[key].asString = list + mark;
    }

    // Paste inside Manager > GachaInventory EntityCode. No [RPC]: only Referral may invoke it.
    public JObject GrantReferralMagicalOwnedCards(User user, int step)
    {
        if (step < 1 || step > 10) return new JObject { { "Status", "Error" }, { "Code", "InvalidReferralStep" } };
        lock (Gate(user))
        {
            Recover(user);
            JObject state = Load(user);
            JObject receipts = state["ReferralChestReceipts"] as JObject;
            if (receipts == null) receipts = new JObject();
            string key = "Step" + step.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (receipts[key] is JObject) return (JObject)receipts[key].DeepClone();

            if (!HasAccess(user) || Arena(user)==0)
                return new JObject { { "Status", "Error" }, { "Code", "GachaLocked" } };

            JObject before = Wallet(user);
            JObject after = (JObject)before.DeepClone();
            JObject chest = Snapshot(user, state, "Magical", false, AccountLevel(user, I(before, "XP")));
            JArray pool = (JArray)chest["Pool"];
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                int id = (int)pool[i]["Id"];
                if (!(bool)state["Items"][id.ToString()]["Owned"]) pool.RemoveAt(i);
            }
            if (pool.Count == 0)
                return new JObject { { "Status", "Error" }, { "Code", "NoOwnedPalaceItems" } };

            JObject contents = Roll(chest);
            if ((long)I(before, "Coin") + I(contents, "Coin") > int.MaxValue)
                return new JObject { { "Status", "Error" }, { "Code", "WalletLimit" } };
            ApplyReward(user, state, after, contents);
            state["Revision"] = checked((long)state["Revision"] + 1);

            JObject receipt = new JObject {
                { "Status", "Success" }, { "Step", step },
                { "ChestContents", contents }, { "OwnedCardsOnly", true }
            };
            receipts[key] = receipt.DeepClone();
            state["ReferralChestReceipts"] = receipts;
            Commit(user, state, before, after, "Referral step 7 magical chest");
            return receipt;
        }
    }
}
