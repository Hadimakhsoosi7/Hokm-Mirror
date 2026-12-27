$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$paths = @(
    'Tests/Throwable/Host.cs',
    'Tests/Throwable/Checks.cs',
    'Tests/Throwable/HafezChecks.cs',
    'Tests/Throwable/GiftPanelChecks.cs',
    'Tests/Throwable/GiftPanelPositionChecks.cs',
    'Tests/Throwable/RedCarpetChecks.cs',
    'Tests/Throwable/AudioChecks.cs',
    'ServerUpdates/Entities/Manager/ThrowableManager/ThrowableManager.cs',
    'Assets/_Scripts/Throwable/ThrowableDatabase.cs',
    'Assets/_Scripts/Throwable/HafezFortuneCollection.cs',
    'Assets/_Scripts/Throwable/HafezFortuneView.cs',
    'Assets/_Scripts/Throwable/ThrowableNetworkManager.cs',
    'Assets/_Scripts/Throwable/ThrowableAnimator.cs',
    'Assets/_Scripts/Audio/AudioManager.cs',
    'Assets/_Scripts/Throwable/RedCarpetView.cs',
    'Assets/_Scripts/Throwable/ThrowableItemUI.cs',
    'Assets/_Scripts/Throwable/ThrowablePanelUI.cs',
    'Assets/_Scripts/Throwable/ThrowablePanelView.cs',
    'Assets/_Scripts/Gacha/GachaText.cs',
    'Assets/_Scripts/HokmGameSession/HokmGameSession.Throwable.cs'
)
$usings = [System.Collections.Generic.HashSet[string]]::new()
$parts = foreach ($path in $paths) {
    $source = Get-Content (Join-Path $root $path) -Raw
    foreach ($match in [regex]::Matches($source, '(?m)^using [^\r\n]+;')) { [void]$usings.Add($match.Value) }
    [regex]::Replace($source, '(?m)^using [^\r\n]+;', '')
}
# Exercise the actual palace entry point without compiling unrelated inventory features.
$inventory = Get-Content (Join-Path $root 'ServerUpdates/Entities/Manager/GachaInventory/GachaInventory.cs') -Raw
$method = [regex]::Match($inventory, '(?ms)^    public JObject GetThrowableUnlockItems\(.*?^    }').Value
if (!$method) { throw 'Missing server-only palace entry point' }
$parts += "public partial class GachaProbe { $method }"
$ui = Get-Content (Join-Path $root 'Assets/_Scripts/UI/HokmUIManager.cs') -Raw
foreach ($name in 'HandleThrowableReceived','HandleThrowableContentReceived','PlayThrowable') {
    $handler = [regex]::Match($ui, "(?ms)^    private void $name\(.*?^    }").Value
    if (!$handler) { throw "Missing UI handler: $name" }
    $parts += "public partial class HokmUIManager { $handler }"
}
$code = ($usings -join "`n") + "`n" + ($parts -join "`n")
$references = (Get-ChildItem (Join-Path $PSHOME 'ref/*.dll')).FullName + [Newtonsoft.Json.Linq.JObject].Assembly.Location
Add-Type -TypeDefinition $code -ReferencedAssemblies $references -CompilerOptions '/nowarn:1701,0649'
[ThrowableChecks]::Run()

# Check that the Unity asset and server rules reference the same ten prefabs and palace items.
$asset = Get-Content (Join-Path $root 'Assets/_Scripts/Throwable/ThrowableDatabase.asset') -Raw
$rules = [ThrowableChecks]::Rules()
$entries = [regex]::Matches($asset, '(?ms)^  - itemId: (\w+)\r?\n(.*?)(?=^  - itemId:|\z)')
if ($entries.Count -ne 17) { throw 'Expected seven public and ten palace items' }
$mapping = @{Tea='TeaCart';GoldRain='DecorativeChest';Gramophone='Gramophone';Cactus='Plant';AlarmClock='Clock';VelvetCushion='Chairs';EsfandSmoke='Brazier';GoldenLion='Lion';RedCarpet='Carpet';HafezFortune='BookShelf'}
foreach ($entry in $entries) {
    $id = $entry.Groups[1].Value
    if (!$rules.ContainsKey($id)) { throw "Missing server rule: $id" }
    # Inspector overrides are intentional; class defaults are checked by the C# tests.
    if ($entry.Value -match '(?m)^    hitSoundDelay: ([^\r\n]+)') {
        $delay = [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture)
        if ([double]::IsNaN($delay) -or [double]::IsInfinity($delay) -or $delay -lt 0) { throw "Invalid sound delay: $id" }
    }
    if ($entry.Value -match '(?m)^    rotateDuringFlight: ([^\r\n]+)' -and $Matches[1] -notin '0','1') { throw "Invalid rotation toggle: $id" }
    if (!$mapping.ContainsKey($id)) { continue }
    $folder = Join-Path $root "Assets/DownloadedUI/Gifts/$id"
    $meta = Get-Content (Join-Path $folder ($id + 'Prefab.prefab.meta')) -Raw
    $guid = [regex]::Match($meta, 'guid: (\w+)').Groups[1].Value
    if (!$entry.Value.Contains($guid)) { throw "Prefab GUID mismatch: $id" }
    $prefab = Get-Content (Join-Path $folder ($id + 'Prefab.prefab')) -Raw
    $fileId = [regex]::Match($entry.Value, 'flyPrefab: \{fileID: (\d+)').Groups[1].Value
    if ($prefab -notmatch "(?m)^--- !u!1 &$fileId\r?$") { throw "Prefab file ID mismatch: $id" }
    $item = $mapping[$id]
    $schema = Get-Content (Join-Path $root "ServerUpdates/Entities/GachaItem/$item/$item.schema.json") -Raw | ConvertFrom-Json
    $palaceId = [int]($schema | Where-Object name -eq 'ItemId').data
    if ($rules[$id][2] -ne $palaceId) { throw "Palace item mismatch: $id" }
}
Write-Host 'Unity catalog: 17 entries, ten prefab GUIDs/file IDs, palace mappings and defaults passed.'

$giftItem = Get-Content (Join-Path $root 'Assets/_Assets/Prefabs/Panels/GiftPanelItem.prefab') -Raw
$giftPanel = Get-Content (Join-Path $root 'Assets/_Assets/Prefabs/Panels/GiftPanel.prefab') -Raw
$gameScene = Get-Content (Join-Path $root 'Assets/_Scenes/GameScene - Copy.unity') -Raw
if ($giftItem -notmatch 'lockIndicator: \{fileID: 7099436135700424606\}') { throw 'LockedOverlay is not assigned' }
if ($giftItem -notmatch '(?s)--- !u!1 &7099436135700424606\r?\nGameObject:.*?m_Name: LockedOverlay') { throw 'Wrong overlay reference' }
foreach ($binding in @(@('notificationText', '1046485917', '6474716948198091487'), @('notificationGroup', '1046485918', '3420754121226761578'))) {
    $field, $localId, $sourceId = $binding
    if ($gameScene -notmatch "$field`: \{fileID: $localId\}") { throw "Missing scene binding: $field" }
    if ([regex]::Matches($gameScene, "(?m)^--- !u!\d+ &$localId stripped\r?$").Count -ne 1) { throw "Missing or duplicate stripped object: $field" }
    if ($gameScene -notmatch "(?s)--- !u!\d+ &$localId stripped\r?\n\w+:\r?\n  m_CorrespondingSourceObject: \{fileID: $sourceId, guid: c7c0629dc3ed9c148b6b4448bfdc2e50, type: 3\}\r?\n  m_PrefabInstance: \{fileID: 1046485909\}") { throw "Wrong notification instance: $field" }
    if ($giftPanel -notmatch "(?m)^--- !u!\d+ &$sourceId\r?$") { throw "Missing notification source: $field" }
}
Write-Host 'GiftPanel UI: LockedOverlay and scene Notification inspector bindings passed.'
$giftViewMeta = Get-Content (Join-Path $root 'Assets/_Scripts/Throwable/ThrowablePanelView.cs.meta') -Raw
$giftViewGuid = [regex]::Match($giftViewMeta, '(?m)^guid: (\w+)').Groups[1].Value
if (!$giftPanel.Contains($giftViewGuid)) { throw 'GiftPanel view component is not assigned' }
foreach ($binding in @('scrollRect: {fileID: 900001}','content: {fileID: 686599956526204761}',
    'unlockedGrid: {fileID: 920002}','lockedGrid: {fileID: 930002}',
    'lockedHeader: {fileID: 940001}','notificationPopup: {fileID: 960000}',
    'closeButton: {fileID: 966004}','columns: 4','visibleRows: 3')) {
    if (!$giftPanel.Contains($binding)) { throw "Missing gift layout binding: $binding" }
}
if ([regex]::Matches($giftPanel, 'guid: 12061010f9563e66125aaca4fa9efe21').Count -ne 2) { throw 'Locked divider needs two ReminderDivider images' }
if ($giftPanel -notmatch 'm_Horizontal: 0\r?\n  m_Vertical: 1') { throw 'Gift scrolling must be vertical only' }
if ($gameScene -notmatch 'panelRect: \{fileID: 1046485919\}' -or
    $gameScene -notmatch '(?s)--- !u!224 &1046485919 stripped\r?\nRectTransform:\r?\n  m_CorrespondingSourceObject: \{fileID: 2246133212735767142, guid: c7c0629dc3ed9c148b6b4448bfdc2e50') {
    throw 'Only the gift frame should follow the target; the modal must remain centered'
}
Write-Host 'GiftPanel layout: four columns, three visible rows, vertical scrolling, two divider images and modal OK button bindings passed.'
& (Join-Path $PSScriptRoot 'CheckRedCarpetAssets.ps1')
& (Join-Path $PSScriptRoot 'CheckServerCompatibility.ps1')
& (Join-Path $PSScriptRoot 'CheckPersianFonts.ps1')
