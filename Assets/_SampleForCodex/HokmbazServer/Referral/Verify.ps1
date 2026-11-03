$ErrorActionPreference='Stop'
$server=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output=Join-Path $PSScriptRoot 'Verification'
New-Item -ItemType Directory -Force $output|Out-Null
$header="using System;`nusing System.Linq;`nusing System.Collections.Generic;`nusing TetraEngine.Runtime;`nusing TetraEngine.Data;`nusing Newtonsoft.Json.Linq;`n"
foreach($name in @('EntityCode','Gacha.updated')){
 $code=Join-Path $output ($name+'.cs')
 [IO.File]::WriteAllText($code,$header+[IO.File]::ReadAllText((Join-Path $PSScriptRoot ($name+'.cs.txt'))))
 $argsList=@('/nologo','/target:library',('/out:"'+[IO.Path]::ChangeExtension($code,'.dll')+'"'))
 $argsList+=@('TetraGameServerEngine.dll','Newtonsoft.Json.dll')|ForEach-Object {'/r:"'+(Join-Path $server $_)+'"'}
 $argsList+='"'+$code+'"'
 $rsp=[IO.Path]::ChangeExtension($code,'.rsp');$argsList|Set-Content $rsp -Encoding utf8
 & 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' ('@'+$rsp)
 if($LASTEXITCODE -ne 0){throw "Compilation failed: $name"}
}
$test=Join-Path $output ('Run-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $test|Out-Null
Copy-Item (Join-Path $PSScriptRoot 'entities.json') $test
Copy-Item (Join-Path $server 'Newtonsoft.Json.dll') $test
$argsList=@('/nologo','/target:exe',('/out:"'+(Join-Path $test 'Tests.exe')+'"'),('/r:"'+(Join-Path $test 'Newtonsoft.Json.dll')+'"'),('"'+(Join-Path $output 'EntityCode.cs')+'"'),('"'+(Join-Path $PSScriptRoot 'Tests.cs.txt')+'"'))
$rsp=Join-Path $test 'test.rsp';$argsList|Set-Content $rsp -Encoding utf8
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' ('@'+$rsp)
if($LASTEXITCODE -ne 0){throw 'Test compilation failed'}
Push-Location $test
try{ & .\Tests.exe; if($LASTEXITCODE -ne 0){throw 'Behavioral tests failed'} }finally{Pop-Location}
