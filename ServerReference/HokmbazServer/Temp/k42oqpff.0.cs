using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "EntityCode:Manager>GachaInventory"
public class EntityCode
{
    private static readonly System.DateTime GoldenPathSolarCutoverUtc =
        new System.DateTime(2026, 10, 22, 19, 30, 0, System.DateTimeKind.Utc);
    // Same interned stripe is used by every patched economy writer, across script assemblies.
    private object Gate(User u) { return string.Intern("Hokm.GachaOnly.Gate." + ((u.Id.GetHashCode() & 0x7fffffff)%128)); }
    private static readonly string[] ItemNames={"","Table","Room","Carpet","Plant","Vase","Throne","DecorativeChest","Lion","Gramophone","Clock","BookShelf","Brazier","Chairs","TeaCart"};
    private static readonly string[] ChestNames={"Wooden","Silver","Golden","Magical","ShopGiant","ShopLegendary","ShopRoyal"};
    private static readonly string[] RarityNames={"Common","Rare","Epic","Legendary"};
    private long Now() { return DateTime.UtcNow.Ticks; }
    private Exception Fail(string code) { return new InvalidOperationException(code); }
    private int I(JObject o,string key) { var t=o[key];if(t==null||t.Type!=JTokenType.Integer||(long)t<0||(long)t>int.MaxValue)throw Fail("InvalidState");return (int)t; }
    private int Exact(float x) { if(float.IsNaN(x)||float.IsInfinity(x)||x<0||x>=2147483648f||Math.Abs(x-Math.Round(x))>0.001)throw Fail("InvalidConfig");return checked((int)x); }
    private Entity Config(User u) {var e=u.GetEntity("Main","GachaConfig");if(e==null)throw Fail("MissingConfig");return e;}
    private Entity Item(User u,int id) {if(id<1||id>=ItemNames.Length)throw Fail("InvalidItem");var e=u.GetEntity(ItemNames[id],"GachaItem");if(e==null||e["ItemId"].AsInt!=id)throw Fail("MissingItemConfig");return e;}
    private Entity Chest(User u,string name) {if(Array.IndexOf(ChestNames,name)<0)throw Fail("InvalidChest");var e=u.GetEntity(name,"GachaChest");if(e==null)throw Fail("MissingChestConfig");return e;}
    private JObject Obj(JObject o,string name) {var v=o[name] as JObject;if(v==null)throw Fail("InvalidState");return v;}
    private void Save(User u,JObject s) {u.ServerFlexData["GachaSafe"]["InventoryJson"].asString=s.ToString(Newtonsoft.Json.Formatting.None);}
    private JObject Wallet(User u) {return new JObject { {"Coin",u.ClientFlexData["Resource"]["Coin"].asIntDef(0)},{"Cash",u.ClientFlexData["Resource"]["Cash"].asIntDef(0)},{"XP",u.ProfileFlexData["Progress"]["XP"].asIntDef(0)},{"Trophy",u.ProfileFlexData["Progress"]["Trophy"].asIntDef(0)} };}
    private void Delta(JObject w,string key,int amount) {long n=(long)I(w,key)+amount;if(n<0)throw Fail("Insufficient"+key);if(n>int.MaxValue)throw Fail(key+"Overflow");w[key]=(int)n;}

    private void Recover(User u)
    {

 string raw=u.ServerFlexData["GachaSafe"]["JournalJson"].asStringDef("");if(raw=="")return;
 var j=JObject.Parse(raw);var before=Obj(j,"Before");var after=Obj(j,"After");var current=Wallet(u);
 // Only recover fields changed by this gacha action. Never write trophies.
 foreach(string k in new[]{"Coin","Cash","XP"})if(I(before,k)!=I(after,k)&&I(current,k)!=I(before,k)&&I(current,k)!=I(after,k))throw Fail("RecoveryConflict");
 foreach(string k in new[]{"Coin","Cash","XP"})if(I(before,k)!=I(after,k)) {
   if(k=="XP")u.ProfileFlexData["Progress"]["XP"].asInt=I(after,k);
   else u.ClientFlexData["Resource"][k].asInt=I(after,k);
 }
 Save(u,Obj(j,"State"));u.ServerFlexData["GachaSafe"]["JournalJson"].asString="";

}
    private JObject Load(User u)
    {

 Recover(u);string raw=u.ServerFlexData["GachaSafe"]["InventoryJson"].asStringDef("");JObject s;
 if(raw=="") {
   // Only GachaSafe exists. The old ServerFlexData/Gacha storage is no longer read.
   s=new JObject();
   if(s["Items"]==null){var items=new JObject();for(int id=1;id<ItemNames.Length;id++){var e=Item(u,id);bool owned=e["InitialOwned"].AsBool;items[id.ToString()]=new JObject{{"Owned",owned},{"Level",owned?e["Type"].AsEntity["Start_level"].AsInt:0},{"Cards",0}};}s["Items"]=items;}
 }else s=JObject.Parse(raw);
 s["Version"]=3;if(s["Revision"]==null)s["Revision"]=0L;
 if(s["Slots"]==null){var slots=new JArray();for(int i=0;i<Config(u)["ChestSlots"].AsInt;i++)slots.Add(JValue.CreateNull());s["Slots"]=slots;}
 if(s["CycleIndex"]==null)s["CycleIndex"]=0;if(s["FirstChestEarned"]==null)s["FirstChestEarned"]=false;
 s["HighestTrophies"]=Math.Max(s["HighestTrophies"]==null?0:I(s,"HighestTrophies"),I(Wallet(u),"Trophy"));
 foreach(string k in new[]{"Receipts","RoadClaims","MonthlyClaims","ProcessedMatches","SelectedItems"})if(s[k]==null)s[k]=new JObject();
 Normalize(u,s);ValidateState(u,s);Save(u,s);return s;

}
    // Config edits (MaxLevel, Start_level, ChestSlots, new items) must not lock a player's gacha.
    // Brings stored data back into the current config range instead of failing with InvalidState.
    private void Normalize(User u,JObject s)
    {
        var items=s["Items"] as JObject;if(items==null){items=new JObject();s["Items"]=items;}
        for(int id=1;id<ItemNames.Length;id++){
            var e=Item(u,id);int start=e["Type"].AsEntity["Start_level"].AsInt;int max=e["MaxLevel"].AsInt;
            var it=items[id.ToString()] as JObject;
            if(it==null||it["Owned"]==null||it["Owned"].Type!=JTokenType.Boolean){bool owned=e["InitialOwned"].AsBool;it=new JObject{{"Owned",owned},{"Level",owned?start:0},{"Cards",0}};items[id.ToString()]=it;}
            if(it["Cards"]==null||it["Cards"].Type!=JTokenType.Integer||(long)it["Cards"]<0||(long)it["Cards"]>int.MaxValue)it["Cards"]=0;
            if(!(bool)it["Owned"])it["Level"]=0;
            else{long level=it["Level"]!=null&&it["Level"].Type==JTokenType.Integer?(long)it["Level"]:start;it["Level"]=(int)Math.Max((long)start,Math.Min((long)max,level));}
        }
        var slots=s["Slots"] as JArray;if(slots==null){slots=new JArray();s["Slots"]=slots;}
        int count=Config(u)["ChestSlots"].AsInt;
        while(slots.Count<count)slots.Add(JValue.CreateNull());
        for(int i=slots.Count-1;i>=count&&slots[i].Type==JTokenType.Null;i--)slots.RemoveAt(i);
    }
    private void ValidateState(User u,JObject s)
    {
        if((long)s["Revision"]<0||!(s["Slots"] is JArray)||((JArray)s["Slots"]).Count!=Config(u)["ChestSlots"].AsInt)throw Fail("InvalidState");
        var items=Obj(s,"Items");for(int id=1;id<ItemNames.Length;id++){var it=items[id.ToString()] as JObject;if(it==null||it["Owned"]==null||it["Owned"].Type!=JTokenType.Boolean)throw Fail("InvalidState");int level=I(it,"Level");I(it,"Cards");if((bool)it["Owned"]){var e=Item(u,id);if(level<e["Type"].AsEntity["Start_level"].AsInt||level>e["MaxLevel"].AsInt)throw Fail("InvalidState");}else if(level!=0)throw Fail("InvalidState");}
    }
    private void Commit(User u,JObject s,JObject before,JObject after)
    {
        ValidateState(u,s);foreach(string key in new[]{"Coin","Cash","XP","Trophy"})I(after,key);
        u.ServerFlexData["GachaSafe"]["JournalJson"].asString=new JObject{{"Before",before},{"After",after},{"State",s}}.ToString(Newtonsoft.Json.Formatting.None);
        Recover(u);
    }
    // Called by other patched server scripts before they touch shared money/XP. Never an RPC.
    private void AddCards(User u,JObject s,int id,int copies)
    {
        if(copies<0)throw Fail("InvalidCards");if(copies==0)return;
        var i=(JObject)s["Items"][id.ToString()];if(!(bool)i["Owned"]){i["Owned"]=true;i["Level"]=Item(u,id)["Type"].AsEntity["Start_level"].AsInt;copies--;}
        long n=(long)I(i,"Cards")+copies;if(n>int.MaxValue)throw Fail("CardOverflow");i["Cards"]=(int)n;
    }
    private JObject PublicState(User u,JObject s)
    {
        var result=new JObject{{"Version",2},{"Revision",s["Revision"].DeepClone()},{"Items",s["Items"].DeepClone()},{"SelectedItems",s["SelectedItems"].DeepClone()},{"HighestTrophies",s["HighestTrophies"].DeepClone()},{"Wallet",Wallet(u)},{"ServerUtcTicks",Now()}};
        result["GoldenPath"]=new JObject{{"SeasonId",u.ClientFlexData["GoldenPath"]["SeasonId"].asStringDef("")},{"HandsWon",u.ClientFlexData["GoldenPath"]["HandsWon"].asIntDef(0)}};
        var slots=new JArray();foreach(var token in (JArray)s["Slots"]){if(token.Type==JTokenType.Null){slots.Add(JValue.CreateNull());continue;}var c=(JObject)token;slots.Add(new JObject{{"ChestId",c["ChestId"]},{"ChestType",c["ChestType"]},{"EarnedUtcTicks",c["EarnedUtcTicks"]},{"UnlockMinutes",c["UnlockMinutes"]},{"StartedUtcTicks",c["StartedUtcTicks"]},{"ReadyUtcTicks",c["ReadyUtcTicks"]},{"IsParallelUnlock",(bool?)c["IsParallelUnlock"]??false},{"FirstChest",c["FirstChest"]},{"RewardRow",c["RewardRow"].DeepClone()}});}
        result["Slots"]=slots;result["RoadClaims"]=s["RoadClaims"].DeepClone();result["MonthlyClaims"]=s["MonthlyClaims"].DeepClone();result["CycleIndex"]=s["CycleIndex"];result["LastMatch"]=s["LastMatch"]==null?JValue.CreateNull():s["LastMatch"].DeepClone();result["SeasonId"]=Season(DateTime.UtcNow);return result;
    }
    private void Reply(RPCResponse r,JObject value) {value["Status"]="Success";r.Echo(value);}
    private void Error(RPCResponse r,Exception e) {r.Echo(new JObject{{"Status","Error"},{"Code",e is InvalidOperationException?e.Message:"GachaInternalError"}});}
    private JObject Quote(User u,JObject s,int id)
    {
        var e=Item(u,id);var i=(JObject)s["Items"][id.ToString()];if(!(bool)i["Owned"])throw Fail("ItemLocked");int level=I(i,"Level");if(level>=Math.Min(e["MaxLevel"].AsInt,Config(u)["MaxLevel"].AsInt))throw Fail("MaxLevel");
        var r=e["Type"].AsEntity;int cards=Exact(r["Count"].AsCurve.Evalulate(level)),coin=Exact(r["Coin"].AsCurve.Evalulate(level)),xp=Exact(r["Xp"].AsCurve.Evalulate(level));if(cards<1)throw Fail("InvalidConfig");
        return new JObject{{"ItemId",id},{"FromLevel",level},{"ToLevel",level+1},{"CardsCost",cards},{"CoinCost",coin},{"XpGiven",xp},{"CanUpgrade",I(i,"Cards")>=cards&&I(Wallet(u),"Coin")>=coin}};
    }
    // Release gate. GachaOpenToAll=true opens gacha for everyone; otherwise only GachaAccountIds (comma separated).
    private bool HasAccess(User u)
    {
        var settings=u.GetEntity("GachaInventory","Manager");if(settings==null)return false;
        if(settings.HasProperty("GachaOpenToAll")&&settings["GachaOpenToAll"].AsBool)return true;
        if(!settings.HasProperty("GachaAccountIds"))return false;
        return settings["GachaAccountIds"].AsString.Split(new[]{',',';','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Any(x=>string.Equals(x.Trim(),u.Id,StringComparison.Ordinal));
    }
    private void RequireAccess(User u){if(!HasAccess(u))throw Fail("GachaLocked");}
    [RPC] public void GetInventory(RPCResponse response,User user){GetState(response,user);}
    [RPC] public void GetState(RPCResponse response,User user){lock(Gate(user))try{RequireAccess(user);var s=Load(user);Reply(response,PublicState(user,s));}catch(Exception e){Error(response,e);}}
    [RPC] public void GetUpgradeQuote(RPCResponse response,User user,int itemId){lock(Gate(user))try{RequireAccess(user);Reply(response,Quote(user,Load(user),itemId));}catch(Exception e){Error(response,e);}}
    [RPC] public void GetCatalog(RPCResponse response,User user)
    {
        lock(Gate(user))try {
            RequireAccess(user);var s=Load(user);var items=new JArray();for(int id=1;id<ItemNames.Length;id++){var e=Item(user,id);var rarity=e["Type"].AsEntity;items.Add(new JObject{{"ItemId",id},{"Name",ItemNames[id]},{"Title",e["Title"].AsString},{"Rarity",rarity._Entity.name},{"UnlockTrophies",e["UnlockTrophies"].AsInt},{"MaxLevel",e["MaxLevel"].AsInt},{"StartLevel",rarity["Start_level"].AsInt}});}
            var rarities=new JArray();foreach(string name in RarityNames){var e=user.GetEntity(name,"GachaRarity");var curve=new JArray();for(int index=0;index<Config(user)["MaxLevel"].AsInt;index++)curve.Add(new JObject{{"Index",index},{"Count",Exact(e["Count"].AsCurve.Evalulate(index))},{"Coin",Exact(e["Coin"].AsCurve.Evalulate(index))},{"XP",Exact(e["Xp"].AsCurve.Evalulate(index))}});rarities.Add(new JObject{{"Name",name},{"StartLevel",e["Start_level"].AsInt},{"CoinCost",e["CoinCost"].AsInt},{"CashValuePerCard",e["GemCost"].AsFloat},{"Curve",curve}});}
            var chests=new JArray();foreach(string name in ChestNames){var e=Chest(user,name);var rows=new JArray();int step=Config(user)["TrophyStep"].AsInt;if(step<=0)throw Fail("InvalidConfig");for(int t=0;t<=Config(user)["TrophyMax"].AsInt;t+=step){var row=new JObject{{"Trophies",t}};foreach(string key in new[]{"totalCards","minCoin","maxCoin","GuaranteedRareCards","GuaranteedEpicCards","GuaranteedLegendaryCards","newCharacters","minDiffCards","maxDiffCards"})row[key]=Exact(e[key].AsCurve.Evalulate(t));rows.Add(row);}var c=new JObject{{"Name",name},{"Title",e["Title"].AsString},{"UnlockTrophies",e["UnlockTrophies"].AsInt},{"ParallelStartCashCost",e.HasProperty("ParallelStartCashCost")?e["ParallelStartCashCost"].AsInt:0},{"UnlockMinutes",e["UnlockMinutes"].AsInt},{"Rows",rows},{"RareFactor",e["rareFactor"].AsFloat},{"EpicFactor",e["epicFactor"].AsFloat},{"LegendaryFactor",e["legendaryFactor"].AsFloat}};if(name.StartsWith("Shop"))c["CashCost"]=user.GetEntity(name,"GachaShop")["GemCost"].AsInt;chests.Add(c);}
            Reply(response,new JObject{{"Items",items},{"Rarities",rarities},{"Chests",chests},{"ChestSlots",Config(user)["ChestSlots"].AsInt},{"SpeedupMinutesPerCash",Config(user)["SpeedupMinutesPerCash"].AsInt},{"TrophyStep",Config(user)["TrophyStep"].AsInt},{"TrophyMax",Config(user)["TrophyMax"].AsInt},{"ParallelUnlockEnabled",true},{"PremiumQueueEnabled",false},{"DirectCardCashPurchaseEnabled",false},{"SeasonId",Season(DateTime.UtcNow)}});
        }catch(Exception e){Error(response,e);}
    }
    [RPC] public void UpgradeItem(RPCResponse response,User user,int itemId,int expectedLevel)
    {
        lock(Gate(user))try {
            RequireAccess(user);var s=Load(user);var e=Item(user,itemId);var i=(JObject)s["Items"][itemId.ToString()];var last=s["LastUpgrade"] as JObject;
            if(last!=null&&(int)last["ItemId"]==itemId&&(int)last["FromLevel"]==expectedLevel&&I(i,"Level")==expectedLevel+1){var replay=(JObject)last.DeepClone();replay["Replayed"]=true;replay["Revision"]=s["Revision"];Reply(response,replay);return;}
            if(I(i,"Level")!=expectedLevel)throw Fail("StaleLevel");var q=Quote(user,s,itemId);if(I(i,"Cards")<(int)q["CardsCost"])throw Fail("InsufficientCards");
            var before=Wallet(user);var after=(JObject)before.DeepClone();Delta(after,"Coin",-(int)q["CoinCost"]);Delta(after,"XP",(int)q["XpGiven"]);
            i["Cards"]=I(i,"Cards")-(int)q["CardsCost"];i["Level"]=expectedLevel+1;s["LastUpgrade"]=q.DeepClone();s["Revision"]=(long)s["Revision"]+1;Commit(user,s,before,after);q["Revision"]=s["Revision"];Reply(response,q);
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
                case "GrantTestChest":result=GrantTestChest(user,s,(string)p["ChestType"],(bool?)p["ReadyImmediately"]??true);break;
                case "StartParallelChest":result=StartParallel(user,s,after,(string)p["ChestId"],p["MaxCashCost"]==null?-1:I(p,"MaxCashCost"));break;
                case "StartChest":result=Start(user,s,(string)p["ChestId"]);break;
                case "OpenChest":result=Open(user,s,after,(string)p["ChestId"],false);break;
                case "SpeedupChest":result=Open(user,s,after,(string)p["ChestId"],true,p["MaxCashCost"]==null?-1:I(p,"MaxCashCost"));break;
                case "BuyChest":result=Buy(user,s,after,(string)p["Offer"]);break;
                case "ClaimRoad":result=Road(user,s,after,I(p,"Trophies"));break;
                case "ClaimMonthly":result=Monthly(user,s);break;
                case "SelectAppearance":result=Select(user,s,I(p,"ItemId"),I(p,"Level"));break;
                case "UpgradeItem":result=UpgradeAction(user,s,after,I(p,"ItemId"),I(p,"ExpectedLevel"));break;
                default:throw Fail("InvalidAction");
            }
            s["Revision"]=(long)s["Revision"]+1;result["Revision"]=s["Revision"];receipts[id]=new JObject{{"Signature",signature},{"Result",result.DeepClone()}};
            while(receipts.Count>64){var first=receipts.Properties().First();first.Remove();}
            Commit(user,s,before,after);Reply(response,result);
        }catch(Exception e){Error(response,e);}
    }
    private JObject UpgradeAction(User u,JObject s,JObject wallet,int id,int level)
    {
        Item(u,id);var item=(JObject)s["Items"][id.ToString()];if(I(item,"Level")!=level)throw Fail("StaleLevel");var q=Quote(u,s,id);if(I(item,"Cards")<(int)q["CardsCost"])throw Fail("InsufficientCards");Delta(wallet,"Coin",-(int)q["CoinCost"]);Delta(wallet,"XP",(int)q["XpGiven"]);item["Cards"]=I(item,"Cards")-(int)q["CardsCost"];item["Level"]=level+1;s["LastUpgrade"]=q.DeepClone();return q;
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
        var reward=Roll(u,s,c);ApplyReward(u,s,wallet,reward);((JArray)s["Slots"])[index]=JValue.CreateNull();return new JObject{{"ChestId",id},{"ChestType",c["ChestType"]},{"CashSpent",cost},{"Reward",reward}};
    }
    private JObject Buy(User u,JObject s,JObject wallet,string offer)
    {
        if(offer!="ShopGiant"&&offer!="ShopLegendary"&&offer!="ShopRoyal")throw Fail("InvalidOffer");var e=u.GetEntity(offer,"GachaShop");if(e==null)throw Fail("MissingShopConfig");if(I(s,"HighestTrophies")<e["UnlockTrophies"].AsInt)throw Fail("OfferLocked");
        int cost=e["GemCost"].AsInt;if(cost<1)throw Fail("InvalidConfig");Delta(wallet,"Cash",-cost);var c=Snapshot(u,s,offer,false);var reward=Roll(u,s,c);ApplyReward(u,s,wallet,reward);return new JObject{{"Offer",offer},{"CashSpent",cost},{"Reward",reward}};
    }
    private JObject Snapshot(User u,JObject s,string name,bool first)
    {
        var c=Chest(u,name);var cfg=Config(u);int trophy=Math.Min(cfg["TrophyMax"].AsInt,I(Wallet(u),"Trophy")),step=cfg["TrophyStep"].AsInt;if(step<1)throw Fail("InvalidConfig");int at=trophy/step*step;
        var row=new JObject();foreach(string k in new[]{"totalCards","minCoin","maxCoin","GuaranteedRareCards","GuaranteedEpicCards","GuaranteedLegendaryCards","newCharacters","minDiffCards","maxDiffCards"})row[k]=Exact(c[k].AsCurve.Evalulate(at));
        if(I(row,"totalCards")<1||I(row,"minCoin")>I(row,"maxCoin")||I(row,"minDiffCards")>I(row,"maxDiffCards")||I(row,"maxDiffCards")<1)throw Fail("InvalidConfig");
        var pool=new JArray();for(int id=1;id<ItemNames.Length;id++){var e=Item(u,id);if(e["UnlockTrophies"].AsInt<=I(s,"HighestTrophies")){int rarity=Array.IndexOf(RarityNames,e["Type"].AsEntity._Entity.name);if(rarity<0)throw Fail("InvalidRarity");pool.Add(new JObject{{"Id",id},{"Rarity",rarity}});}}
        var factors=new JArray();foreach(string k in new[]{"rareFactor","epicFactor","legendaryFactor"}){float f=c[k].AsFloat;if(float.IsNaN(f)||float.IsInfinity(f)||f<=0)throw Fail("InvalidConfig");factors.Add(f);}
        int minutes=c["UnlockMinutes"].AsInt;if(minutes<0)throw Fail("InvalidConfig");if(first&&cfg["FirstChestInstant"].AsBool)minutes=0;
        long now=Now();return new JObject{{"ChestId",Guid.NewGuid().ToString("N")},{"ChestType",name},{"EarnedUtcTicks",now},{"UnlockMinutes",minutes},{"StartedUtcTicks",first&&minutes==0?now:0},{"ReadyUtcTicks",first&&minutes==0?now:0},{"FirstChest",first},{"FirstTableCopies",first?cfg["FirstChestTableCards"].AsInt:0},{"RewardRow",row},{"Pool",pool},{"Factors",factors},{"SnapshotTrophies",trophy},{"SnapshotHighestTrophies",s["HighestTrophies"]},{"ConfigSource",cfg["SourceSHA256"].AsString}};
    }
    private static readonly System.Security.Cryptography.RandomNumberGenerator Rng=System.Security.Cryptography.RandomNumberGenerator.Create();
    private int RandomInt(int min,int max) {if(min>max)throw Fail("InvalidRandomRange");ulong range=(ulong)((long)max-min+1);byte[] b=new byte[4];uint v;ulong ceiling=(1UL<<32)/range*range;do{Rng.GetBytes(b);v=BitConverter.ToUInt32(b,0);}while((ulong)v>=ceiling);return checked((int)(min+(long)((ulong)v%range)));}
    private double RandomUnit() {return RandomInt(0,int.MaxValue)/(2147483648.0);}
    private JObject Roll(User u,JObject s,JObject c)
    {
        var row=Obj(c,"RewardRow");int total=I(row,"totalCards");var pool=(JArray)c["Pool"];if(pool.Count==0||pool.Count>20)throw Fail("InvalidPool");int[] n=new int[4],size=new int[4];foreach(JObject v in pool)size[(int)v["Rarity"]]++;
        string[] guaranteed={"","GuaranteedRareCards","GuaranteedEpicCards","GuaranteedLegendaryCards"};
        for(int k=1;k<4;k++){double mean=size[k]==0?0:Math.Max(I(row,guaranteed[k]),k==3?(size[0]>0?total*(double)size[3]/size[0]/(double)c["Factors"][k-1]:0):total/(double)c["Factors"][k-1]);if(mean>total)throw Fail("InvalidRarityConfig");n[k]=(int)Math.Floor(mean)+(RandomUnit()<mean-Math.Floor(mean)?1:0);}
        n[0]=total-n[1]-n[2]-n[3];if(n[0]<0)throw Fail("InvalidRarityConfig");int table=(bool)c["FirstChest"]?I(c,"FirstTableCopies"):0;if(table>n[0])throw Fail("InvalidFirstChestConfig");
        // Reserve tutorial copies within the common allocation, never add cards above total.
        n[0]-=table;var rewards=new JObject();if(table>0)rewards["1"]=table;
        var candidates=new List<int[]>();int max=I(row,"maxDiffCards"),min=I(row,"minDiffCards"),freshGoal=I(row,"newCharacters");
        int maximumFresh=-1,maximumCount=0;
        for(int mask=1;mask<(1<<pool.Count);mask++){
            var chosen=new List<int>();int[] counts=new int[4];int fresh=0;bool hasTable=false;
            for(int j=0;j<pool.Count;j++)if((mask&(1<<j))!=0){int id=(int)pool[j]["Id"],k=(int)pool[j]["Rarity"];chosen.Add(j);counts[k]++;if(id==1)hasTable=true;if(!(bool)s["Items"][id.ToString()]["Owned"])fresh++;}
            // Reserve Table as a selected common item when tutorial copies exist.
            if(table>0&&!hasTable)continue;
            bool valid=true;for(int k=0;k<4;k++){int available=n[k]+(k==0?table:0);if((available==0&&counts[k]!=0)||(available>0&&(counts[k]==0||counts[k]>available)))valid=false;}
            if(!valid)continue;int limit=Math.Max(max,n.Count(x=>x>0)+(table>0&&n[0]==0?1:0));if(chosen.Count>limit)continue;
            // If all common copies are reserved, Table must be the only common item.
            if(table>0&&n[0]==0&&counts[0]!=1)continue;
            candidates.Add(chosen.ToArray());maximumFresh=Math.Max(maximumFresh,fresh);maximumCount=Math.Max(maximumCount,chosen.Count);
        }
        if(candidates.Count==0)throw Fail("NoRewardAllocation");int effectiveMin=Math.Min(min,maximumCount);candidates=candidates.Where(x=>x.Length>=effectiveMin).ToList();
        int achievable=candidates.Max(x=>x.Count(j=>!(bool)s["Items"][((int)pool[j]["Id"]).ToString()]["Owned"]));int required=Math.Min(freshGoal,achievable);
        candidates=candidates.Where(x=>x.Count(j=>!(bool)s["Items"][((int)pool[j]["Id"]).ToString()]["Owned"])>=required).ToList();var lengths=candidates.Select(x=>x.Length).Distinct().ToArray();int length=lengths[RandomInt(0,lengths.Length-1)];var options=candidates.Where(x=>x.Length==length).ToList();var subset=options[RandomInt(0,options.Count-1)];
        for(int k=0;k<4;k++){
            var ids=subset.Where(j=>(int)pool[j]["Rarity"]==k).Select(j=>(int)pool[j]["Id"]).ToList();if(ids.Count==0)continue;
            int remaining=n[k];foreach(int id in ids){if(k==0&&table>0&&id==1)continue;if(remaining<1)throw Fail("NoRewardAllocation");rewards[id.ToString()]=1;remaining--;}
            // Symmetric random distribution after one positive copy per selected item.
            for(int t=ids.Count-1;t>0;t--){int j=RandomInt(0,t),tmp=ids[t];ids[t]=ids[j];ids[j]=tmp;}
            int q=remaining/ids.Count,r=remaining%ids.Count;for(int j=0;j<ids.Count;j++){string key=ids[j].ToString();rewards[key]=(rewards[key]==null?0:(int)rewards[key])+q+(j<r?1:0);}
        }
        if(rewards.Properties().Sum(x=>(int)x.Value)!=total)throw Fail("CardConservationFailed");return new JObject{{"Coin",RandomInt(I(row,"minCoin"),I(row,"maxCoin"))},{"Cards",rewards},{"TotalCards",total}};
    }
    private void ApplyReward(User u,JObject s,JObject wallet,JObject reward){Delta(wallet,"Coin",I(reward,"Coin"));foreach(var p in Obj(reward,"Cards").Properties())AddCards(u,s,int.Parse(p.Name),(int)p.Value);}
    private JObject Road(User u,JObject s,JObject wallet,int trophy)
    {
        int step=Config(u)["TrophyStep"].AsInt;if(trophy<0||trophy>Config(u)["TrophyMax"].AsInt||trophy%step!=0)throw Fail("InvalidRoadStep");if(I(s,"HighestTrophies")<trophy)throw Fail("RoadLocked");string key=trophy.ToString();if(s["RoadClaims"][key]!=null)throw Fail("AlreadyClaimed");var e=u.GetEntity("T"+trophy.ToString("00000"),"GachaRoad");if(e==null)throw Fail("MissingRoadConfig");var given=new JObject();
        foreach(string address in e["UnlockItems"].AsString.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)){var parts=address.Split('>');if(parts.Length!=2||parts[0]!="GachaItem")throw Fail("InvalidRoadConfig");var item=u.GetEntity(parts[1],parts[0]);if(item==null||item["UnlockTrophies"].AsInt>trophy)throw Fail("InvalidRoadConfig");int id=item["ItemId"].AsInt;if(trophy==0&&item["InitialOwned"].AsBool)continue;int count=e["FirstCardPerItem"].AsInt;AddCards(u,s,id,count);given[id.ToString()]=count;}
        int coin=e["Coin"].AsInt;Delta(wallet,"Coin",coin);s["RoadClaims"][key]=true;return new JObject{{"Trophies",trophy},{"Coin",coin},{"Cards",given}};
    }
    private string Season(DateTime utc)
    {

        if (utc < GoldenPathSolarCutoverUtc)
            return utc.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

        System.DateTime iranTime = utc.AddMinutes(270);
        var calendar = new System.Globalization.PersianCalendar();
        return "IR-" + calendar.GetYear(iranTime).ToString("0000") + "-" +
               calendar.GetMonth(iranTime).ToString("00");
    
}
    private JObject Monthly(User u,JObject s)
    {
        var e=u.GetEntity("LegendaryBonus","GachaMonthly");if(e==null)throw Fail("MissingMonthlyConfig");int itemId=e["Item"].AsEntity["ItemId"].AsInt;if(I(s,"HighestTrophies")<e["UnlockTrophies"].AsInt||!(bool)s["Items"][itemId.ToString()]["Owned"])throw Fail("MonthlyLocked");string season=Season(DateTime.UtcNow);
        if(u.ClientFlexData["GoldenPath"]["SeasonId"].asString!=season||u.ClientFlexData["GoldenPath"]["HandsWon"].asIntDef(0)<e["RequiredStep"].AsInt*(u.Version>1.35?2:5))throw Fail("MonthlyNotCompleted");
        if(s["MonthlyClaims"][season]!=null)throw Fail("AlreadyClaimed");int count=e["Copies"].AsInt;AddCards(u,s,itemId,count);s["MonthlyClaims"][season]=true;return new JObject{{"SeasonId",season},{"ItemId",itemId},{"Copies",count}};
    }
    private JObject Select(User u,JObject s,int id,int level){var config=Item(u,id);if(!(bool)s["Items"][id.ToString()]["Owned"])throw Fail("ItemLocked");if(level<config["Type"].AsEntity["Start_level"].AsInt||level>(int)s["Items"][id.ToString()]["Level"])throw Fail("AppearanceLocked");s["SelectedItems"][id.ToString()]=level;return new JObject{{"ItemId",id},{"Level",level}};}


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

    // Called AFTER the existing Economy reward. Changes gacha inventory only.
    public JObject RecordRewardedMatch(User user,string sessionId,string mode,bool winner)
    {
        lock(Gate(user)) {
            if(!HasAccess(user))return new JObject{{"Status","Ignored"},{"Reason","GachaLocked"}};
            if(Array.IndexOf(new[]{"Table_1","Table_2","Table_3","Table_4","Table_1_v2","Table_2_v2"},mode)<0)return new JObject{{"Status","Ignored"}};
            if(string.IsNullOrEmpty(sessionId)||sessionId.Length>128)throw Fail("MissingMatchIdentity");
            var s=Load(user);var processed=Obj(s,"ProcessedMatches");
            if(processed[sessionId]!=null)return (JObject)processed[sessionId].DeepClone();
            JObject earned=null;
            if(winner){var slots=(JArray)s["Slots"];int slot=-1;for(int i=0;i<slots.Count;i++)if(slots[i].Type==JTokenType.Null){slot=i;break;}
                if(slot>=0){var cycle=user.GetEntity("Main","GachaCycle");var sequence=cycle["Sequence"].AsString.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);int ix=I(s,"CycleIndex");if(sequence.Length!=cycle["CycleCount"].AsInt||sequence.Length<1)throw Fail("InvalidCycle");
                    string address=sequence[ix%sequence.Length];if(!address.StartsWith("GachaChest>"))throw Fail("InvalidCycle");string type=address.Substring("GachaChest>".Length);
                    var snapshot=Snapshot(user,s,type,!(bool)s["FirstChestEarned"]);slots[slot]=snapshot;s["CycleIndex"]=(ix+1)%sequence.Length;s["FirstChestEarned"]=true;
                    earned=new JObject{{"Slot",slot},{"ChestId",snapshot["ChestId"]},{"ChestType",type}};
                }
            }
            var receipt=new JObject{{"Status","Success"},{"SessionId",sessionId},{"Mode",mode},{"IsWinner",winner},{"Chest",earned}};
            processed[sessionId]=receipt.DeepClone();while(processed.Count>256)processed.Properties().First().Remove();s["LastMatch"]=receipt.DeepClone();s["Revision"]=(long)s["Revision"]+1;Save(user,s);return receipt;
        }
    }
}
}