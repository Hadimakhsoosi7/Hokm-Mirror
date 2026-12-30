public class EntityCode
{
    private object Gate(User user)
    {
        return string.Intern("Hokm.CashHistory.Gate." + ((user.Id.GetHashCode() & 0x7fffffff) % 128));
    }

    private int Round(double value)
    {
        return (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    private int[] Gates(User user)
    {
        return user.GetEntity("Main","GachaRoom")["TrophyRequirements"].AsString.Split(',').Select(int.Parse).ToArray();
    }

    // Tetra uses one team per seat. Partners occupy opposite seats.
    public void Begin(User user, GameSession session, SessionMember seat)
    {
        PrepareStart(user,session,seat,true);
    }

    private void PrepareStart(User user,GameSession session,SessionMember seat,bool atStart)
    {
        var previous=user.ServerFlexData["MatchReward"];
        if(previous["LastSessionId"].asStringDef("")==session.Id ||
            JObject.Parse(previous["Starts"].asStringDef("{}"))[session.Id]!=null)return;
        var members = session.Memebers.Where(x=>x.Type.ToString()!="Viewer").ToList();
        int index = members.FindIndex(x=>x.PlayerId==seat.PlayerId);
        if (members.Count != 4 || index < 0) throw new Exception("Invalid roster");
        var cfg = user.GetEntity("MatchSettlement","Manager");
        string mode = seat.MatchMakeInputFlexData["ModeName"].asStringDef("");
        bool modern = user.Version >= 1.81;
        bool legacyTable=mode=="Table_1" && !modern && (session.Name=="main" || session.Name=="match_table_1_v2");
        if (string.IsNullOrEmpty(mode) || (!legacyTable && (string)JObject.Parse(cfg["Profiles"].AsString)[mode] != session.Name))
            throw new Exception("Invalid reward profile");
        var model = JObject.Parse(cfg[modern ? "Model" : "LegacyModel"].AsString);
        JObject rewards = null;
        int min;
        int? max = null;
        if (modern)
        {
            rewards = JObject.Parse(cfg["Rewards"].AsString)[mode] as JObject;
            if (rewards == null) throw new Exception("Missing rewards for " + mode);
            min = Math.Max(0, (int)rewards["winTrophyMin"]);
            max = Math.Max(min, (int)rewards["winTrophyMax"]);
        }
        else
        {
            min = legacyTable ? 13 : (int)JObject.Parse(cfg["WinMinimum"].AsString)[mode];
        }
        var roster = new JArray();
        foreach (var member in members)
        {
            bool bot = member.Type.ToString()=="Bot";
            if (!bot && member.User == null) throw new Exception("Missing session user");
            int trophy = 0;
            if (!bot)
            {
                var player = member.User;
                lock (Gate(player))
                {
                    player.GetEntity("Economy","Manager").Invoke("PrepareMonthlySeasonForMatch",new object[]{player});
                    trophy = player.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);
                }
            }
            roster.Add(new JObject{{"Player",member.PlayerId},{"Team",member.TeamId},{"Bot",bot},{"Trophy",trophy}});
        }
        lock (Gate(user))
        {
            var ledger = user.ServerFlexData["MatchReward"];
            var snapshots = JObject.Parse(ledger["Starts"].asStringDef("{}"));
            if (snapshots[session.Id]!=null) return;
            var snapshot = new JObject {
                {"Mode",mode},{"Seat",index},{"Roster",roster},{"Modern",modern},
                {"Season",ledger["ConvertedMonth"].asStringDef("")},{"Gates",new JArray(Gates(user))},
                {"Min",min},{"Model",model}
            };
            if (max.HasValue) snapshot["Max"] = max.Value;
            if (rewards != null)
            {
                snapshot["WinCoins"] = Math.Max(0, (int)rewards["rewardAmount"]);
                snapshot["AccountXp"] = Math.Max(0, (int)rewards["xpReward"]);
            }
            snapshots[session.Id] = snapshot;
            while(snapshots.Count>8) snapshots.Properties().First().Remove();
            ledger["Starts"].asString=snapshots.ToString(Newtonsoft.Json.Formatting.None);
        }
        // Publish only the seat identity, never the reward roster. Begin runs once per human.
        if (atStart) try {
            var info = session.ClientFlexData["MatchInfo"];
            if (info["PalaceHostPlayerId"].asIntDef(-1) < 0)
            {
                var host = roster.Where(p => !(bool)p["Bot"])
                    .OrderByDescending(p => (int)p["Trophy"])
                    .ThenBy(p => (int)p["Player"]).FirstOrDefault();
                if (host != null) info["PalaceHostPlayerId"].asInt = (int)host["Player"];
            }
        } catch(Exception e) { Debug.Log("Palace host " + e.Message); }
        if (atStart) try {
            user.GetEntity("Guinness","Manager").Invoke("Begin",new object[]{session,mode});
        } catch(Exception e) { Debug.Log("Guinness begin " + e.Message); }
    }

    private int TrophyDelta(JObject start, bool win)
    {
        if ((string)start["Mode"]=="Liars" && start["Max"]==null) return 0;
        var players=(JArray)start["Roster"];
        var gates=start["Gates"].Values<int>().ToArray();
        var model=(JObject)start["Model"];
        int i=(int)start["Seat"], current=(int)players[i]["Trophy"];
        var mate=players[(i+2)%4];
        double own=(bool)mate["Bot"] ? current : (current+(double)mate["Trophy"])/2;
        var rivals=new[]{players[(i+1)%4],players[(i+3)%4]}.Where(x=>!(bool)x["Bot"]).ToArray();
        bool modern=(bool)start["Modern"];
        int? max=modern ? (int?)start["Max"] : null;
        int min=(int)start["Min"], width=max.HasValue ? max.Value-min : (int)model["width"];
        int gap=current-gates.Last();
        if (win && max.HasValue && current <= ((int?)model["maxWinThroughTrophy"] ?? 200)) return max.Value;
        double factor=rivals.Length==0 ? -1 : Math.Max(-1d,Math.Min(1d,
            (rivals.Average(x=>(double)x["Trophy"])-own)/(double)model["diffScale"]));
        if(win) return Round(min+width*(1+factor)/2);
        if(current<((int?)model["noLossThreshold"]??500)) return 0;
        int raw=rivals.Length==0 && gap<0 ? min : Round(min+width*(1-factor)/2);
        string tier=gap<0?"road":gap<(int)model["masterOffset"]?"competitive":gap<(int)model["legendOffset"]?"master":"legend";
        double multiplier = (double)model[tier];
        if (modern) return -Round(raw*multiplier);
        int floor=gates.Where(v=>v<=current).DefaultIfEmpty(0).Max();
        return -Math.Min(current-floor,Round(raw*Math.Min(1d,multiplier)));
    }

    public void GiveUp(User user,GameSession session,SessionMember seat)
    {
        PrepareStart(user,session,seat,false);
        Settle(user,session,seat,true);
    }

    public void Finish(User user,GameSession session,SessionMember seat)
    {
        // Recover pre-deployment sessions when the original roster is still available.
        PrepareStart(user,session,seat,false);
        Settle(user,session,seat,seat.IsGiveup || seat.IsLeft);
    }

    private void Settle(User user,GameSession session,SessionMember seat,bool quit)
    {
        lock(Gate(user))
        {
            var ledger=user.ServerFlexData["MatchReward"];
            string id=session.Id;
            var receipts=JObject.Parse(ledger["Receipts"].asStringDef("{}"));
            var start=JObject.Parse(ledger["Starts"].asStringDef("{}"))[id] as JObject;
            if(start==null || (int)start["Roster"][(int)start["Seat"]]["Player"]!=seat.PlayerId) return;
            string mode=(string)start["Mode"];
            bool modern=(bool)start["Modern"];
            var receipt=receipts[id] as JObject;
            if(receipt==null)
            {
                if(ledger["LastSessionId"].asStringDef("")==id) return;
                // A result without a valid winner never creates a paid receipt.
                var economy=user.GetEntity("Economy","Manager");
                economy.Invoke("PrepareMonthlySeasonForMatch",new object[]{user});
                bool win=false;
                int points=0;
                if(!quit)
                {
                    if(session.Teams==null || session.Teams.Count!=4) return;
                    float best=session.Teams.Max(x=>x.Score);
                    if(best<=0 || float.IsInfinity(best) || float.IsNaN(best)) return;
                    if(session.Teams.Any(x=>float.IsNaN(x.Score)||float.IsInfinity(x.Score)||x.Score<0))return;
                    int winners=session.Teams.Count(x=>x.Score==best);
                    if(winners==4 || (mode=="Liars" && winners!=1))return;
                    win=seat.TeamScore==best;
                    points=mode.StartsWith("Table_")?Math.Max(0,Math.Min(7,(int)seat.TeamScore)):(seat.TeamScore>0?1:0);
                }
                int coins=150, xp=15;
                switch(mode)
                {
                    case "Table_2_v2": coins=1700; xp=25; break;
                    case "Table_2": coins=4500; xp=30; break;
                    case "Table_3": coins=4700; xp=30; break;
                    case "Table_4": coins=30000; xp=35; break;
                    case "Liars": coins=300; break;
                }
                if (modern) coins = (int?)start["WinCoins"] ?? coins;
                float boost=1;
                if(win && DateTime.UtcNow<user.ClientFlexData["Booster"]["ExpiryTime"].asDatetimeDef(DateTime.MinValue))
                    boost=user.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1f);
                coins=win?(int)(coins*boost):0;
                xp=modern||quit?0:(int)(xp*boost);
                var progress=user.ProfileFlexData["Progress"];
                var stats=user.ProfileFlexData["Stats"];
                int before=progress["Trophy"].asIntDef(0);
                int change=TrophyDelta(start,win);
                if (!modern)
                {
                    int floor=Gates(user).Where(v=>v<=before).DefaultIfEmpty(0).Max();
                    change=Math.Max(change,floor-before);
                }
                int after=(int)Math.Min(int.MaxValue,Math.Max(0L,(long)before+change));
                var money=user.ClientFlexData["Resource"];
                receipt=new JObject{
                    {"Status","Applying"},{"Modern",modern},{"SessionId",id},
                    {"CoinBefore",money["Coin"].asIntDef(0)},{"XpBefore",progress["XP"].asIntDef(0)},
                    {"GamesBefore",stats["TotalGames"].asIntDef(0)},{"WinsBefore",stats["TotalWins"].asIntDef(0)},{"Mode",mode},{"IsWinner",win},{"Quit",quit},
                    {"CoinsGiven",coins},{"XpGiven",xp},{"BoosterMultiplier",boost},{"Points",points},
                    {"TrophyBefore",before},{"TrophyAfter",after},{"TrophyChange",after-before},
                    {"CoinTarget",Math.Min(int.MaxValue,(long)money["Coin"].asIntDef(0)+coins)},
                    {"XpTarget",Math.Min(int.MaxValue,(long)progress["XP"].asIntDef(0)+xp)},
                    {"GamesTarget",stats["TotalGames"].asIntDef(0)+1},
                    {"WinsTarget",stats["TotalWins"].asIntDef(0)+(win?1:0)}
                };
                long ended = DateTime.UtcNow.Ticks;
                if (win) receipt["WinUtcTicks"] = ended;
                receipt["EndedUtcTicks"] = ended;
                if (!quit) try {
                    var facts = user.GetEntity("Guinness","Manager").Invoke("Snapshot",
                        new object[]{session,(int)start["Seat"],mode}) as JObject;
                    if (facts != null) receipt["Guinness"] = facts;
                } catch(Exception e) { Debug.Log("Guinness snapshot " + e.Message); }
                if (start["AccountXp"] != null) receipt["AccountXp"] = (int)start["AccountXp"];
                receipts[id]=receipt;
                while(receipts.Count>64){
                    var oldest=receipts.Properties().FirstOrDefault(x=>(string)x.Value["Status"]=="Success");
                    if(oldest==null)break;
                    oldest.Remove();
                }
                ledger["Receipts"].asString=receipts.ToString(Newtonsoft.Json.Formatting.None);
            }
            Complete(user,id,receipts,receipt);
        }
    }

    public void RecoverPending(User user)
    {
        lock(Gate(user))
        {
            var ledger=user.ServerFlexData["MatchReward"];
            var receipts=JObject.Parse(ledger["Receipts"].asStringDef("{}"));
            foreach(var entry in receipts.Properties().ToList())
            {
                var receipt=(JObject)entry.Value;
                if((string)receipt["Status"]!="Success")Complete(user,entry.Name,receipts,receipt);
            }
        }
    }

    private void CheckValue(int current,int before,int after)
    {
        if(before!=after && current!=before && current!=after)throw new Exception("Settlement conflict");
    }

    private void Complete(User user,string id,JObject receipts,JObject receipt)
    {
        var ledger=user.ServerFlexData["MatchReward"];
        string mode=(string)receipt["Mode"];
        if((string)receipt["Status"]=="Applying")
        {
            var money=user.ClientFlexData["Resource"];
            var progress=user.ProfileFlexData["Progress"];
            var stats=user.ProfileFlexData["Stats"];
            int coins=(int)receipt["CoinsGiven"],xp=(int)receipt["XpGiven"],change=(int)receipt["TrophyChange"];
            int after=(int)receipt["TrophyAfter"];
            CheckValue(money["Coin"].asIntDef(0),(int)receipt["CoinBefore"],(int)receipt["CoinTarget"]);
            CheckValue(progress["XP"].asIntDef(0),(int)receipt["XpBefore"],(int)receipt["XpTarget"]);
            CheckValue(progress["Trophy"].asIntDef(0),(int)receipt["TrophyBefore"],after);
            CheckValue(stats["TotalGames"].asIntDef(0),(int)receipt["GamesBefore"],(int)receipt["GamesTarget"]);
            CheckValue(stats["TotalWins"].asIntDef(0),(int)receipt["WinsBefore"],(int)receipt["WinsTarget"]);
            if(coins>0)money["Coin"].asInt=(int)receipt["CoinTarget"];
            if(xp>0)progress["XP"].asInt=(int)receipt["XpTarget"];
            if(change!=0)progress["Trophy"].asInt=after;
            int peak=Math.Max((int)receipt["TrophyBefore"],after);
            progress["MaxArenaUnlocked"].asInt=Math.Max(progress["MaxArenaUnlocked"].asIntDef(0),Gates(user).Count(x=>x<=peak));
            stats["TotalGames"].asInt=(int)receipt["GamesTarget"];
            if((bool)receipt["IsWinner"])stats["TotalWins"].asInt=(int)receipt["WinsTarget"];
            receipt["Status"]="Paid";
            ledger["LastSessionId"].asString=id;
            ledger["Receipts"].asString=receipts.ToString(Newtonsoft.Json.Formatting.None);
            try {
                if(coins>0) user.Analytics("source_resource",coins,"coin_Match Win_"+mode);
                if(change!=0) user.Analytics(change>0?"source_resource":"drain_resource",Math.Abs(change),"trophy_Match_"+mode);
            } catch(Exception e){ Debug.Log("Analytics "+e.Message); }
        }
        if((string)receipt["Status"]!="Paid") return;
        if (receipt["WinUtcTicks"] != null && (bool)receipt["IsWinner"])
        {
            try
            {
                user.GetEntity("DailyWinStreak","Manager").Invoke("RecordWin",
                    new object[]{user,(long)receipt["WinUtcTicks"]});
            }
            catch (Exception error)
            {
                Debug.Log("Daily win streak unavailable: " + error.GetType().Name);
            }
            receipt.Remove("WinUtcTicks");
        }
        if((bool)receipt["Modern"] && !(bool)receipt["Quit"])
        {
            var gacha = user.GetEntity("GachaInventory","Manager");
            bool winner = (bool)receipt["IsWinner"];
            int? accountXp = (int?)receipt["AccountXp"];
            // Use the original settlement multiplier on retries. Keep base XP unchanged in the receipt.
            if (winner && accountXp.HasValue)
                accountXp = Round(accountXp.Value * ((double?)receipt["BoosterMultiplier"] ?? 1d));
            var reward = accountXp.HasValue
                ? gacha.Invoke("RecordSettledMatch", new object[]{user,id,mode,winner,accountXp.Value}) as JObject
                : gacha.Invoke("RecordCompletedMatch", new object[]{user,id,mode,winner}) as JObject;
            if(reward!=null) { receipt["XpGiven"]=(int?)reward["XpGiven"]??0; receipt["Chest"]=reward["Chest"]; }
        }
        if (receipt["EndedUtcTicks"] != null) try {
            user.GetEntity("Guinness","Manager").Invoke("RecordMatch",new object[]{user,receipt});
        } catch(Exception e) { Debug.Log("Guinness match " + e.Message); }
        receipt["Status"]="Success";
        ledger["Receipts"].asString=receipts.ToString(Newtonsoft.Json.Formatting.None);
        // Referral tracking must never interrupt settlement of legacy receipts.
        try
        {
            var quit = receipt["Quit"];
            if (quit != null && quit.Type == Newtonsoft.Json.Linq.JTokenType.Boolean &&
                !(bool)quit && !ledger["HasCompletedMatch"].asBoolDef(false))
                ledger["HasCompletedMatch"].asBool = true;
        }
        catch (Exception error)
        {
            Debug.Log("Referral match tracking unavailable: " + error.GetType().Name);
        }
        user.GetEntity("Economy","Manager").Invoke("PublishMatch",
            new object[]{user,id,(int)receipt["TrophyChange"],(int)receipt["Points"]});
    }
}
