param(
    [string]$InputDatabase = (Join-Path $PSScriptRoot '../Data/Setup.db'),
    [string]$OutputDatabase = (Join-Path $PSScriptRoot 'Setup.chat-access.db')
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $InputDatabase).Path
$destination = [IO.Path]::GetFullPath($OutputDatabase)
if ($source -eq $destination) { throw 'Output must be a separate database.' }
if (Test-Path -LiteralPath $destination) { throw 'Output already exists; choose a new output path.' }
$originalHash = (Get-FileHash -LiteralPath $source).Hash
Copy-Item -LiteralPath $source -Destination $destination
Add-Type -Path (Join-Path $PSScriptRoot '../LiteDB.dll')
$db = [LiteDB.LiteDatabase]::new("Filename=$destination")
try {
    $entities = $db.GetCollection('Entity')
    if (@($entities.FindAll() | Where-Object { $_['group'].AsString -eq 'ChatAccess' -and $_['name'].AsString -eq 'Settings' }).Count) {
        throw 'ChatAccess>Settings already exists; do not overwrite its live configuration.'
    }
    $document = [LiteDB.BsonDocument]::new()
    $document['_id'] = [LiteDB.BsonValue]::new([LiteDB.ObjectId]::NewObjectId())
    $document['name'] = [LiteDB.BsonValue]::new('Settings')
    $document['group'] = [LiteDB.BsonValue]::new('ChatAccess')
    $document['Private'] = [LiteDB.BsonValue]::new($false)
    $document['SubEntity'] = [LiteDB.BsonValue]::new($false)
    $document['codeScript'] = [LiteDB.BsonValue]::new((Get-Content (Join-Path $PSScriptRoot 'EntityCode.cs.txt') -Raw -Encoding UTF8))
    $properties = [LiteDB.BsonArray]::new()
    $property = [LiteDB.BsonDocument]::new()
    $property['name'] = [LiteDB.BsonValue]::new('RequireVerifiedPhone')
    $property['type'] = [LiteDB.BsonValue]::new('Bool')
    $property['data'] = [LiteDB.BsonValue]::new('False')
    $properties.Add($property)
    $document['properties'] = $properties
    $null = $entities.Insert($document)
} finally { $db.Dispose() }
if ((Get-FileHash -LiteralPath $source).Hash -ne $originalHash) { throw 'Input database changed.' }
Write-Output "Created $destination (RequireVerifiedPhone=False). Input database unchanged."
