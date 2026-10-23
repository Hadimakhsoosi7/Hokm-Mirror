$ErrorActionPreference='Stop'
$workspace=(Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..\..\..')).Path
$compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$head="using System;`nusing System.Linq;`nusing System.Collections.Generic;`nusing TetraEngine.Runtime;`nusing TetraEngine.Data;`nusing Newtonsoft.Json.Linq;`n"
Push-Location $workspace
try {
 & node (Join-Path $PSScriptRoot 'build.cjs');if($LASTEXITCODE -ne 0){throw 'Generation failed'}
 foreach($name in 'EntityCode','Economy'){
  $inputFile=Join-Path $PSScriptRoot "$name.compile.txt"
  [IO.File]::WriteAllText($inputFile,$head+(Get-Content (Join-Path $PSScriptRoot "$name.cs.txt") -Raw -Encoding UTF8))
  & $compiler /nologo /target:library "/out:$PSScriptRoot\$name.dll" /r:Assets\_SampleForCodex\HokmbazServer\TetraGameServerEngine.dll /r:Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll /r:Assets\_SampleForCodex\HokmbazServer\FastLeaderboard_lib.dll $inputFile
  if($LASTEXITCODE -ne 0){throw "$name real-engine compile failed"}
 }
 & node (Join-Path $PSScriptRoot 'make-tests.cjs');if($LASTEXITCODE -ne 0){throw 'Differential generation failed'}
 $testInput=$head+(Get-Content "$PSScriptRoot\EntityCode.cs.txt" -Raw -Encoding UTF8)+(Get-Content "$PSScriptRoot\EconomyComparison.cs.txt" -Raw -Encoding UTF8)+"`npublic class TestProgram {`n"+(Get-Content "$PSScriptRoot\TestHelpers.tmp" -Raw -Encoding UTF8)+(Get-Content "$PSScriptRoot\TestsBody.cs.txt" -Raw -Encoding UTF8)+"`n}"
 [IO.File]::WriteAllText("$PSScriptRoot\TestInput.cs.txt",$testInput)
 & $compiler /nologo "/out:$PSScriptRoot\Tests.exe" /r:Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll "$PSScriptRoot\TestSupport.cs.txt" "$PSScriptRoot\TestInput.cs.txt"
 if($LASTEXITCODE -ne 0){throw 'Behavior test compilation failed'}
 $null=[Reflection.Assembly]::LoadFrom((Resolve-Path 'Assets/_SampleForCodex/HokmbazServer/Newtonsoft.Json.dll'))
 $test=[Reflection.Assembly]::LoadFrom("$PSScriptRoot\Tests.exe")
 try{$test.EntryPoint.Invoke($null,@())}catch{throw $_.Exception.InnerException}
 $count=$test.GetType('TestProgram').GetField('count',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
 @{differentialRewardCases=384;behavioralChecks=$count;realEngineCompilation=$true;oldClientVersions=@(1.30,1.35,1.75,1.76);highTrophyCases=@(15000,50000,85000);liveServerTested=$false}|ConvertTo-Json -Depth 6|Set-Content "$PSScriptRoot\runtime-validation.json" -Encoding UTF8
}finally{Pop-Location}
