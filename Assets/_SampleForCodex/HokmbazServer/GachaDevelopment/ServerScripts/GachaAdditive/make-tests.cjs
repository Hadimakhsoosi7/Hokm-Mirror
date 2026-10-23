const fs=require('fs'),path=require('path'),assert=require('assert');
const {endBrace}=require('./csharp-utils.cjs');const dir=__dirname;
const data=JSON.parse(fs.readFileSync(path.join(dir,'baseline.json'),'utf8').replace(/^\uFEFF/,''));
const original=data.Entity.find(e=>e.group==='Manager'&&e.name==='Economy').codeScript;
const modified=fs.readFileSync(path.join(dir,'Economy.cs.txt'),'utf8');
function method(source,name){const re=new RegExp('(?:public|private|protected)\\s+(?:static\\s+)?[\\w.<>]+\\s+'+name+'\\s*\\([^)]*\\)\\s*\\{');const m=re.exec(source);assert(m,name);const brace=m.index+m[0].length-1;return source.slice(m.index,endBrace(source,brace)+1);}
const names=['GetIranTime','GetDailyLeaderboardId','GetWeeklyLeaderboardId','GetMonthlyLeaderboardId','PrepareMonthlySeasonForMatch','AddGoldenPathPointsInternal','GetGoldenPathSeasonId','AddCoinInternal','AddXpInternal','AddTrophyInternal','DeductTrophyInternal'];
let helpers=names.map(n=>method(original,n)).join('\n');
helpers+='\nprivate System.Globalization.PersianCalendar pc=new System.Globalization.PersianCalendar();\n'+/private static readonly System\.DateTime GoldenPathSolarCutoverUtc\s*=\s*new System\.DateTime\([^;]+;/s.exec(original)[0];
helpers+=`
private string GenerateLeaderboardMetaData(User u){return "metadata";}
private void QueueMonthlyTrophySync(User u,string p,Action done){CustomLeaderboardManager.IncValue(p,u.Id,0,"sync");done();}
public string Month(){return GetMonthlyLeaderboardId();}
`;
fs.writeFileSync(path.join(dir,'EconomyComparison.cs.txt'),
'public class OriginalEconomy {\n'+helpers+'\n'+method(original,'ClaimMatchReward')+'\n}\n'+
'public class AdditiveEconomy {\n'+helpers+'\n'+method(modified,'ClaimMatchReward')+'\n}\n');
console.log('Generated differential tests from the actual backup methods and additive methods.');
