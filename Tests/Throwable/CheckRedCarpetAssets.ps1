$ErrorActionPreference = 'Stop'
$carpetRoot = Resolve-Path (Join-Path $PSScriptRoot '../..')
$carpetFolder = Join-Path $carpetRoot 'Assets/DownloadedUI/Gifts/RedCarpet'
$carpetPrefab = Get-Content -LiteralPath (Join-Path $carpetFolder 'RedCarpetPrefab.prefab') -Raw
$carpetScriptMeta = Get-Content -LiteralPath (Join-Path $carpetRoot 'Assets/_Scripts/Throwable/RedCarpetView.cs.meta') -Raw
$carpetScriptGuid = [regex]::Match($carpetScriptMeta, '(?m)^guid: (\w+)').Groups[1].Value
if (!$carpetPrefab.Contains($carpetScriptGuid)) { throw 'RedCarpetView is not assigned to its prefab' }
foreach ($carpetPart in 'ProfileWalker','ProfileUpright','Profile_IMG','ProfileIMG2ndBG','AvatarImage','TimerFilledIMG','Level','LevelNumberTXT','LiarsSpeakingRing','LiarsDeadOverlay','BulletHole') {
    if ($carpetPrefab -notmatch ('(?m)^  m_Name: ' + [regex]::Escape($carpetPart) + '\r?$')) { throw "Missing copied profile part: $carpetPart" }
}
foreach ($carpetBinding in 'profileWalker: {fileID: 2001}','profileUpright: {fileID: 2011}','profileGroup: {fileID: 2002}','avatarImage: {fileID: 10016}') {
    if (!$carpetPrefab.Contains($carpetBinding)) { throw "Missing carpet binding: $carpetBinding" }
}
if ($carpetPrefab -match '(?m)^  m_RaycastTarget: 1\r?$') { throw 'The decorative carpet profile must not intercept gameplay clicks' }
foreach ($carpetSourceId in '2001','2011','2002','10016') {
    if ([regex]::Matches($carpetPrefab, "(?m)^--- !u!\d+ &$carpetSourceId\r?$").Count -ne 1) { throw "Missing or duplicate carpet component: $carpetSourceId" }
}
$carpetIdle = Get-Content -LiteralPath (Join-Path $carpetFolder 'RedCarpetIdle.anim') -Raw
$carpetMain = Get-Content -LiteralPath (Join-Path $carpetFolder 'RedCarpetAnim.anim') -Raw
if ($carpetIdle -notmatch 'm_StopTime: 0\.6\r?\n' -or $carpetIdle -notmatch 'm_LoopTime: 1\r?\n') { throw 'Carpet Idle must use the authored 0.6-second loop' }
if ($carpetMain -notmatch 'm_StopTime: 4\.4\r?\n' -or $carpetMain -notmatch 'm_LoopTime: 0\r?\n') { throw 'Carpet impact must use the complete nonlooping walk clip' }
foreach ($carpetClip in @($carpetIdle, $carpetMain)) {
    if ($carpetClip -notmatch 'path: ProfileWalker\r?\n' -or $carpetClip -notmatch 'attribute: m_FillAmount\r?\n') { throw 'The carpet clip must animate its roll reveal and decorative profile' }
    if ($carpetClip -notmatch 'm_Events: \[\]') { throw 'Avatar restoration must not rely on Animation Events' }
}
Write-Host 'Red carpet assets: complete authored profile, avatar and visibility bindings, click-through graphics, looping flight pose and full walk clip passed.'
