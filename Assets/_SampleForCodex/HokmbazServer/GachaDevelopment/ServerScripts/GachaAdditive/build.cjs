const fs=require('fs'),path=require('path'),assert=require('assert');
const {endBrace,replaceMethod}=require('./csharp-utils.cjs');
const dir=__dirname;
const read=p=>JSON.parse(fs.readFileSync(path.join(dir,p),'utf8').replace(/^\uFEFF/,''));
const baseline=read('baseline.json');
let runtime=fs.readFileSync(path.join(dir,'../GachaRuntime/EntityCode.cs.txt'),'utf8').replace(/\r\n/g,'\n');
runtime=runtime.slice(0,runtime.indexOf('    // Non-RPC: only MatchCode.OnFinishedGame'));
runtime=runtime.replace('Hokm.Economy.Gate.','Hokm.GachaOnly.Gate.').replace(/\["Gacha"\]/g,'["GachaSafe"]');
runtime=runtime.replace(/    private void SetWallet[^\n]*\n/,'').replace(/    public void RecoverForEconomy[^\n]*\n/,'');
runtime=replaceMethod(runtime,'Recover',`
 string raw=u.ServerFlexData["GachaSafe"]["JournalJson"].asStringDef("");if(raw=="")return;
 var j=JObject.Parse(raw);var before=Obj(j,"Before");var after=Obj(j,"After");var current=Wallet(u);
 // Only recover fields changed by this gacha action. Never write trophies.
 foreach(string k in new[]{"Coin","Cash","XP"})if(I(before,k)!=I(after,k)&&I(current,k)!=I(before,k)&&I(current,k)!=I(after,k))throw Fail("RecoveryConflict");
 foreach(string k in new[]{"Coin","Cash","XP"})if(I(before,k)!=I(after,k)) {
   if(k=="XP")u.ProfileFlexData["Progress"]["XP"].asInt=I(after,k);
   else u.ClientFlexData["Resource"][k].asInt=I(after,k);
 }
 Save(u,Obj(j,"State"));u.ServerFlexData["GachaSafe"]["JournalJson"].asString="";
`);
runtime=replaceMethod(runtime,'Load',`
 Recover(u);string raw=u.ServerFlexData["GachaSafe"]["InventoryJson"].asStringDef("");JObject s;
 if(raw=="") {
   s=new JObject();string legacy=u.ServerFlexData["Gacha"]["InventoryJson"].asStringDef("");
   if(legacy!="") {
     if(u.ServerFlexData["Gacha"]["JournalJson"].asStringDef("")!="")throw Fail("LegacyGachaNeedsReview");
     var prior=JObject.Parse(legacy);
     foreach(string key in new[]{"Items","Slots","Revision","CycleIndex","FirstChestEarned","HighestTrophies","Receipts","RoadClaims","MonthlyClaims","SelectedItems","ProcessedMatches"})if(prior[key]!=null)s[key]=prior[key].DeepClone();
   }
   if(s["Items"]==null){var items=new JObject();for(int id=1;id<ItemNames.Length;id++){var e=Item(u,id);bool owned=e["InitialOwned"].AsBool;items[id.ToString()]=new JObject{{"Owned",owned},{"Level",owned?e["Type"].AsEntity["Start_level"].AsInt:0},{"Cards",0}};}s["Items"]=items;}
 }else s=JObject.Parse(raw);
 s["Version"]=3;if(s["Revision"]==null)s["Revision"]=0L;
 if(s["Slots"]==null){var slots=new JArray();for(int i=0;i<Config(u)["ChestSlots"].AsInt;i++)slots.Add(JValue.CreateNull());s["Slots"]=slots;}
 if(s["CycleIndex"]==null)s["CycleIndex"]=0;if(s["FirstChestEarned"]==null)s["FirstChestEarned"]=false;
 s["HighestTrophies"]=Math.Max(s["HighestTrophies"]==null?0:I(s,"HighestTrophies"),I(Wallet(u),"Trophy"));
 foreach(string k in new[]{"Receipts","RoadClaims","MonthlyClaims","ProcessedMatches","SelectedItems"})if(s[k]==null)s[k]=new JObject();
 ValidateState(u,s);Save(u,s);return s;
`);
runtime=runtime.replace('Reconcile(user);','').replace('PublishPending(user,s);','');
runtime=runtime.replace('case "StartChest":', 'case "GrantTestChest":result=GrantTestChest(user,s,(string)p["ChestType"],(bool?)p["ReadyImmediately"]??true);break;\n                case "StartChest":');
// One normal timer plus one paid, per-chest timer. Existing wallet transaction owns payment.
runtime=runtime.replace('case "StartChest":', 'case "StartParallelChest":result=StartParallel(user,s,after,(string)p["ChestId"],p["MaxCashCost"]==null?-1:I(p,"MaxCashCost"));break;\n                case "StartChest":');
runtime=runtime.replace('{"FirstChest",c["FirstChest"]}', '{"IsParallelUnlock",(bool?)c["IsParallelUnlock"]??false},{"FirstChest",c["FirstChest"]}');
runtime=runtime.replace('{"UnlockMinutes",e["UnlockMinutes"].AsInt}', '{"ParallelStartCashCost",e.HasProperty("ParallelStartCashCost")?e["ParallelStartCashCost"].AsInt:0},{"UnlockMinutes",e["UnlockMinutes"].AsInt}');
runtime=runtime.replace('{"PremiumQueueEnabled",false}', '{"ParallelUnlockEnabled",true},{"PremiumQueueEnabled",false}');
runtime=replaceMethod(runtime,'Start',`
 int index;var c=Find(s,id,out index);if((long)c["ReadyUtcTicks"]>0)throw Fail("ChestAlreadyStarted");
 long now=Now();foreach(var t in (JArray)s["Slots"])if(t is JObject&&(long)t["ReadyUtcTicks"]>now&&!((bool?)t["IsParallelUnlock"]??false))throw Fail("AnotherChestUnlocking");
 c["IsParallelUnlock"]=false;c["StartedUtcTicks"]=now;c["ReadyUtcTicks"]=checked(now+(long)(int)c["UnlockMinutes"]*TimeSpan.TicksPerMinute);return new JObject{{"ChestId",id},{"ReadyUtcTicks",c["ReadyUtcTicks"]}};
`);
runtime+=`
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
`;
const golden=baseline.Entity.find(e=>e.group==='Manager'&&e.name==='GoldenPath').codeScript;
const seasonAt=golden.indexOf('private string GetGoldenPathSeasonId');
const seasonStart=golden.indexOf('{',seasonAt),seasonEnd=endBrace(golden,seasonStart);
runtime=replaceMethod(runtime,'Season',golden.slice(seasonStart+1,seasonEnd).replaceAll('nowUtc','utc'));
const constant=/private static readonly System\.DateTime GoldenPathSolarCutoverUtc\s*=\s*new System\.DateTime\([^;]+;/s.exec(golden);
assert(constant);runtime=runtime.replace('public class EntityCode\n{','public class EntityCode\n{\n    '+constant[0]);
runtime+=`
    // Editor test helper: no public account can enable this using request data.
    private JObject GrantTestChest(User user,JObject s,string type,bool readyImmediately)
    {
        var settings=user.GetEntity("GachaInventory","Manager");
        if(settings==null||!settings.HasProperty("TestChestEnabled")||!settings["TestChestEnabled"].AsBool)throw Fail("TestChestDisabled");
        if(!settings.HasProperty("TestChestAccountIds"))throw Fail("TestChestForbidden");
        var allowed=settings["TestChestAccountIds"].AsString.Split(new[]{',',';','\\n','\\r'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim());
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
`;
for(const forbidden of ['SettleFinishedMatch','ProjectProgress','SetWallet','LeaderboardTarget','PublishGachaMatch'])assert(!runtime.includes(forbidden),forbidden);
assert(!/\["Trophy"\]\.asInt\s*=/.test(runtime));
assert(!/\["GoldenPath"\].*\.as(?:Int|String)\s*=/.test(runtime));
let economy=baseline.Entity.find(e=>e.group==='Manager'&&e.name==='Economy').codeScript;
const originalEconomy=economy;
const at=economy.indexOf('public void ClaimMatchReward(RPCResponse response, User user, FlexData request)');assert(at>=0);const open=economy.indexOf('{',at);
const capture=`\n        // Gacha addition: capture identity; the original reward code below is unchanged.\n        string gachaRewardSessionId = "";\n        try { var activeGachaSession = user.CurrentGameSession(); if(activeGachaSession != null) gachaRewardSessionId = activeGachaSession.Id; } catch(Exception e) { Debug.Log("Gacha identity: "+e.Message); }\n`;
economy=economy.slice(0,open+1)+capture+economy.slice(open+1);
const insertionAt=economy.indexOf('        string metaDataString = GenerateLeaderboardMetaData(user);',open);assert(insertionAt>=0);
const grant=`        // Gacha addition: original money, trophies and GoldenPath were already handled above.\n        try { var gacha = user.GetEntity("GachaInventory", "Manager"); if(gacha != null && !string.IsNullOrEmpty(gachaRewardSessionId)) gacha.Invoke("RecordRewardedMatch", new object[]{user, gachaRewardSessionId, modeName, isWinner}); else if(gacha != null) Debug.Log("Gacha chest skipped: missing active match identity"); } catch(Exception e) { Debug.Log("Gacha chest grant failed; original match reward preserved: "+e.Message); }\n\n`;
economy=economy.slice(0,insertionAt)+grant+economy.slice(insertionAt);
assert.equal(economy.replace(capture,'').replace(grant,''),originalEconomy);
const entities=read('../GachaRuntime/entities.json').filter(e=>e.group!=='GachaMatch');
entities.find(e=>e.group==='Manager'&&e.name==='GachaInventory').codeScript=runtime;
entities.find(e=>e.group==='Manager'&&e.name==='GachaInventory').properties=[{name:'TestChestEnabled',type:'Bool',data:'false'},{name:'TestChestAccountIds',type:'String',data:''}];
for(const e of entities.filter(e=>e.group==='GachaChest')){e.properties=e.properties.filter(p=>p.name!=='ParallelStartCashCost');e.properties.push({name:'ParallelStartCashCost',type:'Int',data:String(e.name==='Wooden'?1:e.name==='Silver'?2:(e.name==='Golden'||e.name==='Magical')?4:0)});}
const cfg=entities.find(e=>e.group==='GachaConfig'&&e.name==='Main');
cfg.properties=cfg.properties.filter(p=>!['RuntimeImplemented','MatchRewardSource','MonthlySeasonPolicy'].includes(p.name));
// Older experimental clients used RuntimeImplemented to skip Economy claims.
// Keep that switch OFF: gacha availability comes from the actual RPC/catalog.
cfg.properties.push({name:'RuntimeImplemented',type:'Bool',data:'false'},{name:'GachaEnabled',type:'Bool',data:'true'},{name:'OwnsMatchRewards',type:'Bool',data:'false'},{name:'MatchRewardSource',type:'String',data:'Original Economy reward plus chest-only callback'},{name:'MonthlySeasonPolicy',type:'String',data:'Backup GoldenPath unchanged; read-only'});
fs.writeFileSync(path.join(dir,'EntityCode.cs.txt'),runtime);
fs.writeFileSync(path.join(dir,'Economy.cs.txt'),economy);
fs.writeFileSync(path.join(dir,'Economy.original.cs.txt'),originalEconomy);
fs.writeFileSync(path.join(dir,'entities.json'),JSON.stringify(entities,null,2));
fs.writeFileSync(path.join(dir,'addition-blocks.json'),JSON.stringify({capture,grant},null,2));
console.log(JSON.stringify({newEntities:entities.length,modifiedExisting:['Manager>Economy: two additive blocks only'],unchanged:['All MatchConfigs','GoldenPath','Leaderboard','PaymentCode','Trophy rules','All original reward statements']}));
