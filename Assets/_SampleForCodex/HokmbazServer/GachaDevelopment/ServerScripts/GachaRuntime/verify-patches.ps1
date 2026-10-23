$ErrorActionPreference='Stop'
$workspace=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$header="using System;`r`nusing System.Linq;`r`nusing System.Collections.Generic;`r`nusing TetraEngine.Runtime;`r`nusing TetraEngine.Data;`r`nusing Newtonsoft.Json.Linq;`r`n"
$compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$results=@()
Push-Location $workspace
try {
 foreach($f in Get-ChildItem (Join-Path $PSScriptRoot 'scripts') -Filter '*.cs.txt'){
  $inputFile=Join-Path $PSScriptRoot 'PatchVerifyInput.txt'
  [IO.File]::WriteAllText($inputFile,$header+(Get-Content $f.FullName -Raw -Encoding UTF8))
  & $compiler /nologo /target:library "/out:$PSScriptRoot\ScriptCompileCheck.dll" /r:Assets\_SampleForCodex\HokmbazServer\TetraGameServerEngine.dll /r:Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll /r:Assets\_SampleForCodex\HokmbazServer\FastLeaderboard_lib.dll $inputFile
  if($LASTEXITCODE -ne 0){throw "Script compile failed: $($f.Name)"}
  $results+=@{file=$f.Name;passed=$true;sha256=(Get-FileHash $f.FullName).Hash}
 }
 $results|ConvertTo-Json|Set-Content (Join-Path $PSScriptRoot 'script-compilation.json') -Encoding UTF8
 Write-Output "PASS: $($results.Count) patched scripts compiled against real Tetra DLLs."
}finally{Pop-Location}
