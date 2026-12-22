$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$culture = [Globalization.CultureInfo]::InvariantCulture
$originalPath = Join-Path $root 'Assets/TextMesh Pro/Fonts/Vazir SDF.asset'
$fixedPath = Join-Path $root 'Assets/_Assets/Fonts/Vazir-Fixed SDF.asset'
$original = (Get-Content -LiteralPath $originalPath -Raw).Replace("`r`n", "`n")
$fixed = (Get-Content -LiteralPath $fixedPath -Raw).Replace("`r`n", "`n")
$pointSize = [double]::Parse([regex]::Match($original, '(?m)^    m_PointSize: ([^\r\n]+)').Groups[1].Value, $culture)
$units = [double]::Parse([regex]::Match($original, '(?m)^    m_UnitsPerEM: ([^\r\n]+)').Groups[1].Value, $culture)
$scale = $pointSize / $units

function Read-Pairs([string]$text) {
    $section = [regex]::Match($text, '(?ms)^    m_GlyphPairAdjustmentRecords:\r?\n(.*?)(?=^    \w|\z)').Groups[1].Value
    $result = @{}
    foreach ($record in [regex]::Matches($section, '(?ms)^    - m_FirstAdjustmentRecord:\r?\n.*?(?=^    - m_FirstAdjustmentRecord:|\z)')) {
        $ids = [regex]::Matches($record.Value, 'm_GlyphIndex: (\d+)')
        $result[($ids[0].Groups[1].Value + ',' + $ids[1].Groups[1].Value)] = $record.Value
    }
    return $result
}
$before = Read-Pairs $original
$after = Read-Pairs $fixed
if ($before.Count -ne $after.Count) { throw 'The correction must preserve the existing kerning pairs' }
$corrected = 0
foreach ($key in $before.Keys) {
    $values = [regex]::Matches($before[$key], '(?m)^          m_XPlacement: ([^\r\n]+)')
    $updated = [regex]::Matches($after[$key], '(?m)^          m_XPlacement: ([^\r\n]+)')
    for ($i = 0; $i -lt $values.Count; $i++) {
        $old = [double]::Parse($values[$i].Groups[1].Value, $culture)
        $actual = [double]::Parse($updated[$i].Groups[1].Value, $culture)
        if ([Math]::Abs($actual - $old * $scale) -gt 0.000001) { throw "Invalid scaled placement: $key" }
        if ($old -ne 0) { $corrected++ }
    }
    $pattern = '(?m)^          m_XPlacement: [^\r\n]+'
    if ([regex]::Replace($before[$key], $pattern, '') -ne [regex]::Replace($after[$key], $pattern, '')) {
        throw "Unrelated kerning data changed: $key"
    }
}
if ($corrected -ne 545) { throw "Unexpected correction count: $corrected" }
$rehSad = [double]::Parse([regex]::Match($after['410,423'], 'm_XPlacement: ([^\r\n]+)').Groups[1].Value, $culture)
if ([Math]::Abs($rehSad - (-7.822265625)) -gt .000001) { throw 'The reported Reh/Sad pair in Fursat is not fixed' }
# Dynamic atlases may legitimately acquire additional glyphs after Unity previews new text.
# Compare shared glyph metrics rather than requiring identical packing or pixel buffers forever.
function Read-Metrics([string]$text) {
    $result = @{}
    foreach ($record in [regex]::Matches($text, '(?ms)^  - m_Index: (\d+)\n    m_Metrics:\n(.*?)(?=^    m_GlyphRect:)')) {
        $result[$record.Groups[1].Value] = [regex]::Matches($record.Groups[2].Value, ': ([^\n]+)')
    }
    return $result
}
$oldMetrics = Read-Metrics $original
$fixedMetrics = Read-Metrics $fixed
if (!$fixedMetrics.ContainsKey('410')) { throw 'The corrected font must contain the reported Reh glyph' }
foreach ($key in $oldMetrics.Keys) {
    if (!$fixedMetrics.ContainsKey($key)) { continue }
    for ($i = 0; $i -lt $oldMetrics[$key].Count; $i++) {
        $old = [double]::Parse($oldMetrics[$key][$i].Groups[1].Value, $culture)
        $actual = [double]::Parse($fixedMetrics[$key][$i].Groups[1].Value, $culture)
        if ([Math]::Abs($old - $actual) -gt .00001) { throw "Changed glyph metrics: $key" }
    }
}
foreach ($setting in 'm_GetFontFeatures: 0','m_ClearDynamicDataOnBuild: 0','m_AtlasPopulationMode: 1') {
    if (!$fixed.Contains($setting)) { throw "Font runtime/build setting missing: $setting" }
}
$meta = Get-Content -LiteralPath ($fixedPath + '.meta') -Raw
$guid = [regex]::Match($meta, '(?m)^guid: (\w+)').Groups[1].Value
$prefab = Get-Content (Join-Path $root 'Assets/DownloadedUI/Gifts/HafezFortune/HafezFortunePrefab.prefab') -Raw
if ([regex]::Matches($prefab, 'm_fontAsset: \{fileID: 11400000, guid: ' + $guid).Count -ne 2 -or
    [regex]::Matches($prefab, 'm_sharedMaterial: \{fileID: -183916029557009131, guid: ' + $guid).Count -ne 2) {
    throw 'Book labels and materials must reference the corrected font together'
}
foreach ($name in 'Lalezar-Fixed SDF.asset','Lalezar-Gold.asset','Lalezar-Outline.asset','Lalezar-Underlay SDF.asset') {
    $fallback = Get-Content (Join-Path $root ('Assets/_Assets/Fonts/' + $name)) -Raw
    if (!$fallback.Contains($guid) -or $fallback.Contains('502ef1107187c4149bbd621785ab6439')) { throw "Old Vazir fallback: $name" }
}

# Use the actual shaping library read-only, independently of the Unity API stand-ins.
$usings = [System.Collections.Generic.HashSet[string]]::new()
$parts = foreach ($file in (Get-ChildItem (Join-Path $root 'Assets/RTLTMPro/Scripts/Runtime') -Recurse -Filter '*.cs' | Where-Object Name -NotLike 'RTLTextMeshPro*')) {
    $source = Get-Content -LiteralPath $file.FullName -Raw
    foreach ($match in [regex]::Matches($source, '(?m)^using [^\r\n]+;')) { [void]$usings.Add($match.Value) }
    [regex]::Replace($source, '(?m)^using [^\r\n]+;', '')
}
Add-Type -TypeDefinition (($usings -join "`n") + "`n" + ($parts -join "`n"))
foreach ($sample in @(
    @('فرصت', 'FED3 FEAE FEBB FE96'),
    @('درخت', 'FEA9 FEAD FEA7 FE96'),
    @('آرامش', 'FE81 FEAD FE8D FEE3 FEB6')
)) {
    $buffer = [RTLTMPro.FastStringBuilder]::new(2048)
    [RTLTMPro.RTLSupport]::FixRTL($sample[0], $buffer, $true, $true, $true)
    $buffer.Reverse()
    $codes = ($buffer.ToString().ToCharArray() | ForEach-Object { '{0:X4}' -f [int]$_ }) -join ' '
    if ($codes -ne $sample[1]) { throw ('Unexpected Persian shaping: ' + $sample[0]) }
}

$content = Get-Content (Join-Path $root 'Assets/DownloadedUI/Gifts/HafezFortune/HafezFortunes.asset') -Raw
$entries = [regex]::Matches($content, '(?ms)^  - id: ([^\r\n]+)\r?\n(.*?)(?=^  - id:|\z)')
$keys = [System.Collections.Generic.HashSet[string]]::new()
if ($entries.Count -ne 20) { throw 'The book must have exactly twenty fortunes' }
foreach ($entry in $entries) {
    if (!$keys.Add($entry.Groups[1].Value)) { throw 'Duplicate fortune ID' }
    foreach ($field in 'title','verse','interpretation','sourceUrl') {
        $value = [regex]::Match($entry.Groups[2].Value, '(?m)^    ' + $field + ': ("[^\r\n]+")').Groups[1].Value | ConvertFrom-Json
        if ([string]::IsNullOrWhiteSpace($value)) { throw ('Missing fortune field: ' + $field) }
    }
}
Write-Host 'Persian font: 545 placements corrected, Fursat Reh/Sad regression, shared glyph metrics, font references and actual RTL shaping passed. Twenty unique, populated fortunes passed.'
