param()
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$out = Join-Path $root 'Temp/ClanAccessVerification'
$null = New-Item -ItemType Directory -Path $out -Force
$engine = Join-Path $root 'Assets/_SampleForCodex/HokmbazServer/TetraGameServerEngine.dll'
$json = Join-Path $root 'Assets/_SampleForCodex/HokmbazServer/Newtonsoft.Json.dll'
$csc = 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$source = Join-Path $out 'EntityCode.cs'
$header = "using System;`r`nusing TetraEngine.Runtime;`r`nusing TetraEngine.Data;`r`n"
[IO.File]::WriteAllText($source, $header + (Get-Content (Join-Path $PSScriptRoot 'EntityCode.cs.txt') -Raw -Encoding UTF8))
& $csc /nologo /target:library "/out:$(Join-Path $out 'EngineCheck.dll')" "/r:$engine" "/r:$json" $source
if ($LASTEXITCODE -ne 0) { throw 'Real engine compilation failed.' }
$tests = Join-Path $out 'PolicyTests.exe'
& $csc /nologo "/out:$tests" "/r:$json" $source (Join-Path $PSScriptRoot 'Tests.cs.txt')
if ($LASTEXITCODE -ne 0) { throw 'Behavioral test compilation failed.' }
$null = [Reflection.Assembly]::LoadFrom($json)
$assembly = [Reflection.Assembly]::LoadFrom($tests)
$null = $assembly.EntryPoint.Invoke($null, @())
