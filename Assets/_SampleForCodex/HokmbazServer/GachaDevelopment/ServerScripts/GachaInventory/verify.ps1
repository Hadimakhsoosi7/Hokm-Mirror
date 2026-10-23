$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'CompileInput.cs.txt'),"using TetraEngine.Runtime;`r`n"+(Get-Content EntityCode.cs.txt -Raw))
 & $compiler /nologo /target:library /out:CompileCheck.dll /r:..\..\Assets\_SampleForCodex\HokmbazServer\TetraGameServerEngine.dll /r:..\..\Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll CompileInput.cs.txt
 if($LASTEXITCODE -ne 0){throw 'Actual Tetra DLL compilation failed'}
 & $compiler /nologo /out:Tests.exe /r:..\..\Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll CompileInput.cs.txt Tests.cs.txt
 if($LASTEXITCODE -ne 0){throw 'Test compilation failed'}
 $null=[Reflection.Assembly]::LoadFrom((Resolve-Path '..\..\Assets\_SampleForCodex\HokmbazServer\Newtonsoft.Json.dll'))
 $test=[Reflection.Assembly]::LoadFrom((Resolve-Path Tests.exe))
 $oldDirectory=[Environment]::CurrentDirectory
 try {[Environment]::CurrentDirectory=$PSScriptRoot;$null=$test.EntryPoint.Invoke($null,@())}finally{[Environment]::CurrentDirectory=$oldDirectory}
} finally {Pop-Location}
