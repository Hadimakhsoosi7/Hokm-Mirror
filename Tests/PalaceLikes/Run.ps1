$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$server = Get-Content (Join-Path $root 'ServerUpdates/Entities/Manager/PalaceLikes/PalaceLikes.cs') -Raw
$server = $server.Replace('public class EntityCode', 'public class PalaceLikesProbe')
$pricedServer = $server.Replace('public class PalaceLikesProbe', 'public class PricedPalaceLikesProbe').Replace('private const int LikeCost = 1;', 'private const int LikeCost = 3;')
if ($pricedServer -eq $server -or !$pricedServer.Contains('private const int LikeCost = 3;')) { throw 'Missing server price test configuration' }
$leaderboard = Get-Content (Join-Path $root 'ServerUpdates/Entities/Manager/Leaderboard/Leaderboard.cs') -Raw
$start = $leaderboard.IndexOf('    private const string RichBoardId')
$end = $leaderboard.IndexOf('    private static readonly System.Collections.Generic.Dictionary<string, System.Threading.Tasks.Task> RichWrites', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Missing all-time leaderboard block' }
$read = [regex]::Match($leaderboard, '(?ms)^    private (?:async )?void ReadPlayerLeaderboard\(.*?^    }').Value
if (!$read) { throw 'Missing production leaderboard reader' }
$probe = "public partial class LeaderboardProbe {`n" + $leaderboard.Substring($start, $end - $start) + $read + "`n}"
$avatar = (Get-Content (Join-Path $root 'ServerUpdates/Entities/Manager/Avatar/Avatar.cs') -Raw).Replace('public class EntityCode', 'public class AvatarProbe')
$code = (Get-Content (Join-Path $PSScriptRoot 'Host.cs') -Raw) + "`n" + $server + "`n" + $pricedServer + "`n" + $probe + "`n" + $avatar + "`n" + (Get-Content (Join-Path $PSScriptRoot 'Checks.cs') -Raw)
$references = (Get-ChildItem (Join-Path $PSHOME 'ref/*.dll')).FullName + [Newtonsoft.Json.Linq.JObject].Assembly.Location
# Tetra's script compiler uses C# 5; compile the real server methods with that constraint.
Add-Type -TypeDefinition $code -ReferencedAssemblies $references -CompilerOptions '/langversion:5','/nowarn:1701,0649'
[Checks]::Run()

$clientPaths = @(
    'Tests/PalaceLikes/ClientHost.cs',
    'Assets/_Scripts/ServerEntities.cs',
    'Assets/_Scripts/Palace/PalaceLikesClient.cs',
    'Assets/_Scripts/Palace/ProfilePalaceLikesUI.cs',
    'Assets/_Scripts/Palace/ProfilePalaceLikePaymentUI.cs',
    'Assets/_Scripts/Client/NotEnoughCurrencyManager.cs',
    'Assets/_Scripts/Client/CashPaymentQuantitySelector.cs',
    'Assets/_Scripts/LeaderBoard/LeaderboardManager.cs',
    'Tests/PalaceLikes/ClientChecks.cs'
)
$usings = [System.Collections.Generic.HashSet[string]]::new()
$parts = foreach ($path in $clientPaths) {
    $source = Get-Content (Join-Path $root $path) -Raw
    foreach ($match in [regex]::Matches($source, '(?m)^using [^\r\n]+;')) { [void]$usings.Add($match.Value) }
    [regex]::Replace($source, '(?m)^using [^\r\n]+;', '')
}
$clientCode = ($usings -join "`n") + "`n" + ($parts -join "`n")
Add-Type -TypeDefinition $clientCode -ReferencedAssemblies $references -CompilerOptions '/nowarn:1701,0649'
[ClientChecks]::Run()
