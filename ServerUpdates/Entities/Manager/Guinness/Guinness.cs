public class EntityCode
{
    // One live match per session. Only server hooks may open or settle it.
    private sealed class Match
    {
        public string Mode;
        public string[] Accounts;
        public bool[] Top;
        public bool Closed;
        public readonly int[,] Votes = new int[13,4];
        public JObject[] Facts;
    }

    private static readonly Dictionary<string,Match> Matches = new Dictionary<string,Match>();
    private static readonly Queue<string> Opened = new Queue<string>();

    private static int Target(string mode)
    {
        switch(mode)
        {
            case "Table_1": case "Table_1_v2": return 1;
            case "Table_2": case "Table_2_v2": return 3;
            case "Table_3": return 5;
            case "Table_4": return 7;
            default: return 0;
        }
    }

    public void Begin(GameSession session, string mode)
    {
        Match match;
        lock(Matches)
        {
            if (Matches.ContainsKey(session.Id)) return;
            var seats = session.Memebers.Where(s => s.Type.ToString() != "Viewer").ToList();
            if (seats.Count != 4) return;
            match = new Match {
                Mode = mode,
                Accounts = seats.Select(s => s.Type.ToString()=="Player" && s.User!=null ? s.User.Id : null).ToArray()
            };
            while (Opened.Count >= 8192) Matches.Remove(Opened.Dequeue());
            Opened.Enqueue(session.Id);
            Matches.Add(session.Id,match);
        }
        CaptureRanks(match,DateTime.UtcNow.AddMinutes(210));
    }

    private static async void CaptureRanks(Match match, DateTime local)
    {
        try
        {
            var calendar = new System.Globalization.PersianCalendar();
            int y = calendar.GetYear(local), m = calendar.GetMonth(local);
            string board = (y > 1405 || (y == 1405 && m >= 7) ? "monthly_v6_" : "monthly_")
                + y.ToString("0000") + "-" + m.ToString("00");
            var manager = TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
            var rows = await manager.GetTops(board,100).ConfigureAwait(false);
            var ids = new HashSet<string>(rows.Take(100).Select(r => r.AccountId));
            lock(match) match.Top = match.Accounts.Select(id => id!=null && ids.Contains(id)).ToArray();
        }
        catch(Exception e) { Debug.Log("Guinness ranks " + e.Message); }
    }

    [RPC]
    public void ReportHand(RPCResponse response, User user, FlexData request)
    {
        bool accepted = false;
        try
        {
            var session = user.CurrentGameSession();
            string id = request["SessionId"].asStringDef("");
            Match match = null;
            if (session!=null && session.Id==id && !string.IsNullOrEmpty(user.Id))
                lock(Matches) Matches.TryGetValue(id,out match);
            if (match!=null) lock(match)
            {
                int seat = Array.IndexOf(match.Accounts,user.Id);
                int index = request["Hand"].asIntDef(0)-1;
                int h = request["Hakem"].asIntDef(-1);
                int a = request["Even"].asIntDef(-1), b = request["Odd"].asIntDef(-1);
                int target = Target(match.Mode);
                if (!match.Closed && seat>=0 && index>=0 && index<2*target-1 &&
                    h>=0 && h<4 && Math.Max(a,b)==7 && Math.Min(a,b)>=0 && a!=b)
                {
                    // Zero means missing. A conflicting second vote invalidates this hand.
                    int value = 1 + h*100 + a*10 + b;
                    int old = match.Votes[index,seat];
                    accepted = old==0 || old==value;
                    match.Votes[index,seat] = accepted ? value : -1;
                }
            }
        }
        catch(Exception e) { Debug.Log("Guinness hand " + e.Message); }
        response.Echo(accepted ? "OK" : "Ignored");
    }

    public JObject Snapshot(GameSession session,int seat,string mode)
    {
        Match match;
        lock(Matches) if (!Matches.TryGetValue(session.Id,out match)) return null;
        lock(match)
        {
            if (match.Mode!=mode) return null;
            if (!match.Closed)
            {
                match.Closed = true;
                var scores = session.Memebers.Where(s => s.Type.ToString()!="Viewer").Select(s => s.TeamScore).ToArray();
                var facts = new JObject[4];
                for(int i=0;i<4;i++)
                {
                    int player = i;
                    facts[i] = new JObject {{"TopOpponent",match.Top!=null && Enumerable.Range(0,4)
                        .Any(j => j!=player && (mode=="Liars" || j%2!=player%2) && match.Top[j])}};
                }
                var totals = VerifiedHands(match.Votes,Target(mode),scores);
                if(totals!=null)
                    for(int i=0;i<4;i++) facts[i]["Hands"] = totals[i];
                match.Facts = facts;
            }
            return match.Facts==null ? null : (JObject)match.Facts[seat].DeepClone();
        }
    }

    private static JObject[] VerifiedHands(int[,] votes,int target,float[] final)
    {
        if(target==0 || final.Length!=4 || final[0]!=final[2] || final[1]!=final[3]) return null;
        var totals = Enumerable.Range(0,4).Select(i => new JObject()).ToArray();
        int[] score = new int[2];
        int next = -1;
        for(int n=0;n<2*target-1;n++)
        {
            int value=0, sides=0;
            for(int i=0;i<4;i++)
            {
                int v=votes[n,i];
                if(v==0) continue;
                if(v<0 || (value!=0 && value!=v)) return null;
                value=v;
                sides |= 1 << (i%2);
            }
            if(sides!=3) return null;
            int h=(value-1)/100, a=(value-1)/10%10, b=(value-1)%10;
            if(next>=0 && next!=h) return null;
            int winner=a==7 ? 0 : 1;
            bool held=h%2==winner;
            next=held ? h : (h+1)%4;
            int points=Math.Min(a,b)==0 ? (held ? 2 : 3) : 1;
            score[winner]+=points;
            for(int i=winner;i<4;i+=2)
            {
                if(points>1) Add(totals[i],held ? "TotalKot" : "TotalHakemKot",1);
                if(i!=h) Add(totals[i],"TotalNonHakemWins",1);
            }
            if(score[winner]>=target)
                return score[0]==final[0] && score[1]==final[1] ? totals : null;
        }
        return null;
    }

    private static long Add(JObject stats,string key,long delta)
    {
        long value=checked(((long?)stats[key] ?? 0L)+delta);
        stats[key]=value;
        return value;
    }

    private static void Best(JObject stats,string key,long value)
    {
        if(value>((long?)stats[key] ?? 0L)) stats[key]=value;
    }

    private static void ApplyMatch(JObject stats,JObject receipt)
    {
        bool quit=(bool)receipt["Quit"], won=!quit && (bool)receipt["IsWinner"];
        if(Target((string)receipt["Mode"])>0)
        {
            if(!won) stats["CurrentWinStreak"]=0;
            else Best(stats,"BestWinStreak",Add(stats,"CurrentWinStreak",1));
        }
        if(quit) return;
        var facts=receipt["Guinness"] as JObject;
        if(facts!=null)
        {
            if(won && (bool?)facts["TopOpponent"]==true) Add(stats,"TotalTop100Wins",1);
            var hands=facts["Hands"] as JObject;
            if(hands!=null) foreach(var field in hands.Properties()) Add(stats,field.Name,(long)field.Value);
        }
        if(!won) return;
        string day=new DateTime((long)receipt["EndedUtcTicks"],DateTimeKind.Utc).AddMinutes(210)
            .ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        if((string)stats["DailyCoinDate"]!=day)
        {
            stats["DailyCoinDate"]=day;
            stats["DailyMatchCoins"]=0;
        }
        Best(stats,"BestDailyMatchCoins",Add(stats,"DailyMatchCoins",(long)receipt["CoinsGiven"]));
    }

    public void RecordMatch(User user,JObject receipt)
    {
        Record(user,"M:"+ (string)receipt["SessionId"],receipt,0);
    }

    public void RecordGift(User user,string giftId,int amount)
    {
        if(amount>0 && !string.IsNullOrEmpty(giftId)) Record(user,"G:"+giftId,null,amount);
    }

    private static readonly string[] Titles = {
        "BestWinStreak","TotalKot","TotalHakemKot","TotalNonHakemWins",
        "TotalTop100Wins","BestDailyMatchCoins","TotalDonatedCoins"
    };

    private static void Record(User user,string key,JObject receipt,int amount)
    {
        lock(string.Intern("Hokm.Guinness." + (user.Id.GetHashCode() & 255)))
        {
            var data=user.ServerFlexData["Guinness"];
            var stats=JObject.Parse(data["Stats"].asStringDef("{}"));
            if(!ApplyOnce(stats,key,receipt,amount)) return;
            data["Stats"].asString=stats.ToString(Newtonsoft.Json.Formatting.None);
            Publish(user.Id,Titles.Select(t => (long?)stats[t] ?? 0L).ToArray(),DateTime.UtcNow);
        }
    }

    private static bool ApplyOnce(JObject stats,string key,JObject receipt,int amount)
    {
        // Gift traffic must never evict a pending settlement's deduplication key.
        string list=receipt==null ? "RecentGifts" : "RecentMatches";
        var recent=stats[list] as JArray ?? new JArray();
        if(recent.Values<string>().Contains(key)) return false;
        if(receipt!=null) ApplyMatch(stats,receipt);
        else Add(stats,"TotalDonatedCoins",amount);
        recent.Add(key);
        while(recent.Count>(receipt==null ? 16 : 64)) recent.RemoveAt(0);
        stats[list]=recent;
        return true;
    }

    // Store exact 64-bit totals together in metadata. Leaderboard scores are floats.
    private const string Board="guinness_world_v1";
    private const string Row="records";
    private static JObject world;
    private static bool pendingWrite;
    private static readonly System.Threading.SemaphoreSlim Writer=new System.Threading.SemaphoreSlim(1,1);

    private static bool Improve(JObject state,string title,string id,long value,long ticks)
    {
        var old=state[title] as JObject;
        if(value<=0 || (old!=null && value<=(long)old["Value"])) return false;
        bool same=old!=null && (string)old["Holder"]==id;
        state[title]=new JObject {
            {"Holder",id},{"Value",value},{"AchievedUtcTicks",ticks},
            {"SinceUtcTicks",same ? (long)old["SinceUtcTicks"] : ticks},
            {"Previous",old==null ? null : (string)old[same ? "Previous" : "Holder"]}
        };
        return true;
    }

    private static bool UpdateTitles(JObject state,string id,long[] values,long ticks)
    {
        bool changed=false;
        for(int i=0;i<Titles.Length;i++) changed |= Improve(state,Titles[i],id,values[i],ticks);
        if(changed)
        {
            int held=Titles.Count(t => state[t]!=null && (string)state[t]["Holder"]==id);
            Improve(state,"BestRecordCount",id,held,ticks);
        }
        return changed;
    }

    private static void CloseWeek(JObject state,DateTime week,string clan)
    {
        int count=string.IsNullOrEmpty(clan) ? 0 :
            ((string)state["LastClan"]==clan ? (int)state["ClanRun"]+1 : 1);
        state["LastClan"]=clan;
        state["ClanRun"]=count;
        state["LastWeek"]=week.Ticks;
        Improve(state,"Empire",clan,count,week.AddDays(7).AddMinutes(-270).Ticks);
    }

    // Serialize the shared row on the game server. No user/session object crosses the await.
    private static async void Publish(string id,long[] values,DateTime now)
    {
        await Writer.WaitAsync().ConfigureAwait(false);
        try
        {
            var manager=TetraGameServerEngine.modules.custom_leaderboard.logic.CustomLeaderboardManager.Instance;
            if(world==null)
            {
                string raw=await manager.GetMetaData(Board,Row).ConfigureAwait(false);
                world=string.IsNullOrEmpty(raw) ? new JObject() : JObject.Parse(raw);
            }
            var next=(JObject)world.DeepClone();
            bool changed=UpdateTitles(next,id,values,now.Ticks);
            // Follow ClanWeeklyLeaderboard's Saturday boundary, allowing five minutes for settlement.
            var local=now.AddMinutes(270-5);
            DateTime last=local.Date.AddDays(-7-(7+(int)local.DayOfWeek-(int)DayOfWeek.Saturday)%7);
            DateTime week=next["LastWeek"]==null ? last : new DateTime((long)next["LastWeek"]).AddDays(7);
            while(week<=last)
            {
                try
                {
                    string board="clan_weekly_"+week.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                    var rows=await manager.GetTops(board,1).ConfigureAwait(false);
                    if(rows==null) break;
                    CloseWeek(next,week,rows.Count==0 ? null : rows[0].AccountId);
                    changed=true;
                    week=week.AddDays(7);
                }
                catch(Exception e) { Debug.Log("Guinness week " + e.Message); break; }
            }
            if(changed) { world=next; pendingWrite=true; }
            if(pendingWrite)
            {
                await manager.SetValue(Board,Row,1,world.ToString(Newtonsoft.Json.Formatting.None)).ConfigureAwait(false);
                pendingWrite=false;
            }
        }
        catch(Exception e) { Debug.Log("Guinness world " + e.Message); }
        finally { Writer.Release(); }
    }
}

