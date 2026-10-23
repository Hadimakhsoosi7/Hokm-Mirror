$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 $header="using System;`r`nusing System.Linq;`r`nusing System.Collections.Generic;`r`nusing TetraEngine.Runtime;`r`nusing TetraEngine.Data;`r`nusing Newtonsoft.Json.Linq;`r`n"
 [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'CompileInput.cs.txt'),$header+(Get-Content EntityCode.cs.txt -Raw))
 & $compiler /nologo /target:library /out:CompileCheck.dll /r:..\..\Assets\_SampleForCodex\HokmbazServer\TetraGameServerEngine.dll /r:..\..\Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll CompileInput.cs.txt
 if($LASTEXITCODE -ne 0){throw 'Actual Tetra DLL compilation failed'}
 & $compiler /nologo /out:Tests.exe /r:..\..\Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll CompileInput.cs.txt Tests.cs.txt
 if($LASTEXITCODE -ne 0){throw 'Behavioral test compilation failed'}
 $null=[Reflection.Assembly]::LoadFrom((Resolve-Path '..\..\Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll'))
 $test=[Reflection.Assembly]::LoadFrom((Resolve-Path Tests.exe));$null=$test.EntryPoint.Invoke($null,@())
 $checks=$test.GetType('TestProgram').GetField('count',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
 @{behavioralChecks=$checks;realEngineCompilation=$true;sourceSHA256=(Get-FileHash EntityCode.cs.txt).Hash}|ConvertTo-Json|Set-Content (Join-Path $PSScriptRoot 'runtime-validation.json') -Encoding UTF8
} finally {Pop-Location}
