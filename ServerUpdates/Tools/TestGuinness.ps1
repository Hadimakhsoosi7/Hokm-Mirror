# Run with PowerShell 7 from the project root. Compile in memory against the reference server.
$m='ServerUpdates/Entities/Manager'
$test=@'
public static void Check(bool ok,string name){if(!ok) throw new Exception(name);}
public static string Verify(){
    var v=new int[13,4];
    var scores=new float[]{2,0,2,0};
    v[0,0]=71;
    Check(VerifiedHands(v,1,scores)==null,"no opponent");
    v[0,1]=72;
    Check(VerifiedHands(v,1,scores)==null,"disagreement");
    v[0,1]=71;
    var t=VerifiedHands(v,1,scores);
    Check((long)t[0]["TotalKot"]==1 && t[0]["TotalNonHakemWins"]==null &&
        (long)t[2]["TotalNonHakemWins"]==1 && (long)t[2]["TotalKot"]==1,"sweep/partner");
    Check(VerifiedHands(v,1,new float[]{1,0,1,0})==null,"wrong score");
    v[0,0]=v[0,1]=8;
    t=VerifiedHands(v,3,new float[]{0,3,0,3});
    Check((long)t[1]["TotalHakemKot"]==1 && (long)t[3]["TotalNonHakemWins"]==1,"hakem sweep");
    v[1,2]=v[1,3]=138;
    v[2,0]=v[2,1]=138;
    Check(VerifiedHands(v,5,new float[]{0,5,0,5})!=null,"rotation");
    v[2,0]=v[2,1]=38;
    Check(VerifiedHands(v,5,new float[]{0,5,0,5})==null,"bad rotation");
    var s=new JObject();
    var r=new JObject{{"Mode","Table_4"},{"IsWinner",true},{"Quit",false},{"CoinsGiven",320},
        {"EndedUtcTicks",new DateTime(2026,1,1,20,29,59).Ticks},{"Guinness",new JObject{{"TopOpponent",true},{"Hands",t[1]}}}};
    Check(ApplyOnce(s,"M:1",r,0) && !ApplyOnce(s,"M:1",r,0),"duplicate settlement");
    ApplyMatch(s,r);
    Check((long)s["TotalTop100Wins"]==2 && (long)s["BestWinStreak"]==2 && (long)s["TotalHakemKot"]==2,"streak/hunter");
    r["EndedUtcTicks"]=new DateTime(2026,1,1,20,30,0).Ticks;
    r["Mode"]="Liars";ApplyMatch(s,r);
    Check((long)s["DailyMatchCoins"]==320 && (long)s["BestDailyMatchCoins"]==640 && (long)s["CurrentWinStreak"]==2,"midnight/mode");
    r["Mode"]="Table_1"; r["Quit"]=true; ApplyMatch(s,r);
    Check((long)s["CurrentWinStreak"]==0 && (long)s["TotalTop100Wins"]==3,"quit");
    Check(ApplyOnce(s,"G:1",null,int.MaxValue) && !ApplyOnce(s,"G:1",null,int.MaxValue)
        && ApplyOnce(s,"G:2",null,10) && (long)s["TotalDonatedCoins"]==2147483657L,"gift total and retry");
    var w=new JObject();
    var week=new DateTime(2026,1,3);
    CloseWeek(w,week,"clan"); CloseWeek(w,week.AddDays(7),"clan"); CloseWeek(w,week.AddDays(14),null);
    Check((int)w["Empire"]["Value"]==2 && (int)w["ClanRun"]==0,"empire");
    UpdateTitles(w,"a",new long[]{1,2,3,0,0,0,0},1);
    UpdateTitles(w,"b",new long[]{1,3,4,0,0,0,0},2);
    Check((string)w["BestWinStreak"]["Holder"]=="a" && (int)w["BestRecordCount"]["Value"]==3 &&
        (string)w["BestRecordCount"]["Holder"]=="a","tie/peak");
    UpdateTitles(w,"b",new long[]{2,3,4,1,0,0,0},3);
    Check((int)w["BestRecordCount"]["Value"]==4 && (string)w["BestRecordCount"]["Previous"]=="a","transfer");
    return "PASS";
}
'@
$ErrorActionPreference='Stop'
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll"
$dir=Resolve-Path ServerReference/HokmbazServer
$fx='C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8'
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(('mscorlib','System','System.Core','System.Xml','System.Data','System.Runtime.Serialization','System.Numerics','System.Xml.Linq' | ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$fx/$_.dll")});('TetraGameServerEngine','TetraUtility','TetraConnection_lib','Newtonsoft.Json','FastLeaderboard_lib' | ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$dir/$_.dll")}))
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$parse=[Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::new([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::CSharp5)
foreach($n in 'Guinness','MatchSettlement','Donation'){
$code='using System; using System.Collections.Generic; using System.Linq; using TetraEngine.Runtime; using TetraEngine.Data; using Newtonsoft.Json.Linq;'+(Get-Content "$m/$n/$n.cs" -Raw)
if($n -eq 'Guinness'){$code=$code.Substring(0,$code.LastIndexOf('}'))+$test+'}'}
$tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code,$parse)
$c=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($n,[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$refs,$opts)
$ms=[IO.MemoryStream]::new()
$out=$c.Emit($ms)
"$n $($out.Success)"
$out.Diagnostics | Where-Object Severity -eq Error | Select-Object -First 10 | ForEach-Object ToString
if(!$out.Success){throw "Compilation failed: $n"}
if($n -eq 'Guinness'){$lib=[Reflection.Assembly]::Load($ms.ToArray())}
}
[Reflection.Assembly]::LoadFrom("$dir/TetraGameServerEngine.dll") | Out-Null
$lib.GetType('EntityCode').GetMethod('Verify').Invoke($null,@())
