$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$root=Resolve-Path "$PSScriptRoot/../../ServerReference/HokmbazServer"
Add-Type -Path "$root/LiteDB.dll"
$stream=[IO.MemoryStream]::new([IO.File]::ReadAllBytes("$root/Data/Setup.db"),$false)
$db=[LiteDB.LiteDatabase]::new($stream)
foreach($t in $db.GetCollectionNames()){
$col=$db.GetCollection($t)
$docs=@($col.FindAll())

if ($docs.Count -ne $col.Count()) { throw $t }
foreach ($d in $docs) {
    $hashes = @{}
    foreach ($key in $d.Keys) {
        if ($d[$key].IsString) {
            $hashes[$key] = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($d[$key].AsString)))
        }
    }
    $json = [LiteDB.JsonSerializer]::Serialize($d)
    [Console]::WriteLine($t + [char]9 + ($hashes | ConvertTo-Json -Compress) + [char]9 + $json)
}
}
$db.Dispose()
