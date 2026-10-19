const fs=require('fs'),path=require('path'),assert=require('assert');const dir=__dirname;
const read=n=>JSON.parse(fs.readFileSync(path.join(dir,n),'utf8').replace(/^\uFEFF/,''));
const managers=read('managers.before.json'),matches=read('matches.before.json');
const base=JSON.parse(fs.readFileSync(path.join(dir,'../../Design/gacha/tetra-entities/entities.json'),'utf8'));
function prop(name,type,v){return {name,type,data:String(v)};}
const configs=[['Table_1',150,15,50,25],['Table_2',4500,30,125,25],['Table_3',4700,30,150,30],['Table_4',30000,35,200,40],['Table_1_v2',150,15,50,10],['Table_2_v2',1700,25,100,20]];
for(const [name,coin,xp,trophy,penalty]of configs)base.push({name,group:'GachaMatch',Private:false,SubEntity:false,properties:[prop('WinCoin','Int',coin),prop('XP','Int',xp),prop('WinTrophy','Int',trophy),prop('LoseTrophyPenalty','Int',penalty)]});
let runtime=fs.readFileSync(path.join(dir,'EntityCode.cs.txt'),'utf8');base.push({name:'GachaInventory',group:'Manager',Private:false,SubEntity:false,properties:[],codeScript:runtime});
const changes=[];
const previousMatchHooks=read('previous-match-hooks.json');
const compatibilityBefore=read('compatibility-before.json');
// Brace scanner ignores C# strings, chars and comments. Used for surgical method-body changes.
function endBrace(s,at){let depth=0,mode='code';for(let i=at;i<s.length;i++){const c=s[i],n=s[i+1];if(mode==='line'){if(c==='\n')mode='code';continue;}if(mode==='block'){if(c==='*'&&n==='/'){i++;mode='code';}continue;}if(mode==='string'||mode==='char'){if(c==='\\'){i++;continue;}if(c===(mode==='char'?"'":'"'))mode='code';continue;}if(mode==='verbatim'){if(c==='"'){if(n==='"')i++;else mode='code';}continue;}if(c==='/'&&n==='/'){i++;mode='line';continue;}if(c==='/'&&n==='*'){i++;mode='block';continue;}if(c==='@'&&n==='"'){i++;mode='verbatim';continue;}if(c==='"'){mode='string';continue;}if(c==="'"){mode='char';continue;}if(c==='{')depth++;if(c==='}'&&--depth===0)return i;}throw Error('Unbalanced C#');}
function replaceMethod(code,name,body){const re=new RegExp('(?:public|private|protected)\\s+(?:static\\s+)?[\\w.<>]+\\s+'+name+'\\s*\\([^)]*\\)\\s*\\{');const m=re.exec(code);assert(m,name);const start=m.index+m[0].length-1,end=endBrace(code,start);return code.slice(0,start+1)+'\n'+body+'\n'+code.slice(end);}
const recover='var gacha = user.GetEntity("GachaInventory", "Manager"); if(gacha == null) throw new Exception("GachaUnavailable"); gacha.Invoke("RecoverForEconomy", new object[]{user});';
function wrapUserMethods(code){const re=/(?:public|private|protected)\s+(?:static\s+)?[\w.<>]+\s+(\w+)\s*\(([^)]*\bUser\s+user\b[^)]*)\)\s*\{/g;let m,edits=[];while((m=re.exec(code))){if(m[1]==='GachaGate')continue;let start=m.index+m[0].length-1,end=endBrace(code,start);edits.push({start,end});re.lastIndex=end+1;}for(const e of edits.reverse())code=code.slice(0,e.start+1)+'\nlock(GachaGate(user)) { '+recover+'\n'+code.slice(e.start+1,e.end)+'\n}\n'+code.slice(e.end);const pos=code.indexOf('{');return code.slice(0,pos+1)+'\nprivate static object GachaGate(User user) { return string.Intern("Hokm.Economy.Gate."+((user.Id.GetHashCode() & 0x7fffffff)%128)); }\n'+code.slice(pos+1);}
for(const manager of managers){if(manager.name==='GachaInventory')continue;let code=manager.codeScript||'';if(!code||!(/\bUser\s+user\b/.test(code)))continue;
 if(manager.name==='Economy'){
  code=replaceMethod(code,'ClaimMatchReward','var manager = user.GetEntity("GachaInventory", "Manager"); response.Echo(manager.Invoke("LastMatch", new object[]{user}));');
  code=replaceMethod(code,'PrepareMonthlySeasonForMatch','return false; // Permanent gacha trophy road; no seasonal trophy conversion.');
  const oldTarget='int target = user.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);';
  assert(code.includes(oldTarget));
  code=code.replace(oldTarget,'int target = checked((int)(double)user.GetEntity("GachaInventory","Manager").Invoke("LeaderboardTarget", new object[]{user,leaderboardId,(double)row.score}));');
  code=code.replace('if (correction == 0d)\r\n                            {','if (correction == 0d)\r\n                            {\r\n                                user.GetEntity("GachaInventory","Manager").Invoke("MarkLeaderboardSynced",new object[]{user,leaderboardId,(double)target});');
  code=code.replace('if (verified == null ||','if (verified != null && (double)verified.score == (double)target) user.GetEntity("GachaInventory","Manager").Invoke("MarkLeaderboardSynced",new object[]{user,leaderboardId,(double)target});\r\n                                        if (verified == null ||');
  // Legacy monthly trophy conversion contradicts permanent trophy gates. Keep method for callers, disable conversion.
  if(/\bApplyMonthlyTrophyConversion\s*\(/.test(code))code=replaceMethod(code,'ApplyMonthlyTrophyConversion','return;');
  // Remove calls to legacy conversion even if method has a different historical name.
  code=code.replace(/^(\s*)(\w*Convert\w*Troph\w*|\w*TrophyConversion\w*)\(user\);\s*$/gm,'$1// Gacha permanent trophy road: legacy seasonal conversion disabled.');
 }
 code=wrapUserMethods(code);
 if(manager.name==='Economy'){
  // Publish daily/weekly increments once per verified server-session notification; monthly is reconciled to trophy.
  const insert=`
 public void PublishGachaMatch(User user, Newtonsoft.Json.Linq.JObject receipt)
 {
   foreach(var period in (Newtonsoft.Json.Linq.JArray)receipt["Periods"])
     QueueMonthlyTrophySync(user,(string)period,()=>{});
 }
`;
  code=code.slice(0,code.lastIndexOf('}'))+insert+code.slice(code.lastIndexOf('}'));
 }
 changes.push({collection:'Entity',group:manager.group,name:manager.name,before:manager.codeScript,codeScript:code});
}
for(const g of read('global-writers.before.json')){
 if(!/class PaymentActivity/.test(g.Value))continue;
 changes.push({collection:'GlobalConfig',key:g.Key,before:g.Value,Value:wrapUserMethods(g.Value)});
}
const hook=`
 private void SettleGachaMember(GameSession session, SessionMember member, bool giveup)
 {
   if(member.User==null || member.User.IsBot)return;
   string mode=member.MatchMakeInputFlexData["ModeName"].asStringDef("");
   if(mode=="Friendly" || mode=="")return;
   int memberScore=(int)member.TeamScore;
   // Published clients through 1.75 sent Hokm team 0 to Tetra team 0,
   // and Hokm team 1 to all three other Tetra teams. Decode that 1+3
   // shape; the corrected client sends the distinct 2+2 shape.
   if(!giveup && session.Teams.Count==4) {
     var zero=session.Teams.FirstOrDefault(t=>t.Id==0);
     var others=session.Teams.Where(t=>t.Id!=0).ToArray();
     if(zero!=null && others.Length==3 && others.All(t=>t.Score==others[0].Score) && zero.Score!=others[0].Score) {
       int seat=session.Memebers.ToList().IndexOf(member);
       if(seat<0)throw new Exception("MissingMatchSeat");
       memberScore=seat%2==0?(int)zero.Score:(int)others[0].Score;
     }
   }
   int maxScore=0, minScore=int.MaxValue;
   foreach(var team in session.Teams){int score=(int)team.Score;maxScore=Math.Max(maxScore,score);minScore=Math.Min(minScore,score);}
   // Four one-member Tetra teams represent two Hokm partnerships. Two
   // teammates sharing the highest score are both winners, not a draw.
   if(!giveup && (maxScore<=0||maxScore==minScore))return;
   bool winner=!giveup&&!member.IsGiveup&&memberScore==maxScore;
   int points=giveup?0:memberScore;
   var manager=member.User.GetEntity("GachaInventory","Manager");
   if(manager==null)throw new Exception("GachaUnavailable");
   manager.Invoke("CaptureFinishedMatch",new object[]{member.User,session.Id,mode,winner,points});
 }
`;
for(const match of matches){let code=match.CodeScript;if(!code)continue;
 if(match.Name==='FriendlyMatch') {code=wrapUserMethods(code);changes.push({collection:'MatchConfig',name:match.Name,before:match.CodeScript,CodeScript:code});continue;}
 code=replaceMethod(code,'OnFinishedGame','foreach(var member in session.Memebers) { try { SettleGachaMember(session,member,false); } catch(Exception e) { Debug.Log("Gacha settlement pending: "+e.Message); } }');
 code=replaceMethod(code,'OnGiveupMember','SettleGachaMember(session,member,true);');
 code=wrapUserMethods(code);code=code.slice(0,code.lastIndexOf('}'))+hook+code.slice(code.lastIndexOf('}'));
 changes.push({collection:'MatchConfig',name:match.Name,before:match.CodeScript,CodeScript:code,acceptedPreviousCode:previousMatchHooks.find(p=>p.name===match.Name)?.code,acceptedPreviousCodes:compatibilityBefore.filter(p=>p.name===match.Name).map(p=>p.CodeScript)});
}
const cfg=base.find(e=>e.group==='GachaConfig');cfg.properties=cfg.properties.filter(p=>!['PremiumQueue','DirectCardCashPurchase','RuntimeImplemented'].includes(p.name));cfg.properties.push(prop('RuntimeImplemented','Bool',true),prop('PremiumQueueEnabled','Bool',false),prop('DirectCardCashPurchaseEnabled','Bool',false),prop('MatchRewardSource','String','Server OnFinishedGame / OnGiveupMember'),prop('MonthlySeasonPolicy','String','Existing GoldenPath season calendar'));
fs.writeFileSync(path.join(dir,'entities.json'),JSON.stringify(base,null,2));fs.writeFileSync(path.join(dir,'patches.json'),JSON.stringify(changes,null,2));
const scripts=path.join(dir,'scripts');fs.mkdirSync(scripts,{recursive:true});for(const c of changes)fs.writeFileSync(path.join(scripts,c.collection+'-'+(c.name||c.key)+'.cs.txt'),c.codeScript||c.CodeScript||c.Value);
console.log(JSON.stringify({entities:base.length,patchedManagers:changes.filter(c=>c.collection==='Entity').map(c=>c.name),patchedMatches:changes.filter(c=>c.collection==='MatchConfig').map(c=>c.name)}));
