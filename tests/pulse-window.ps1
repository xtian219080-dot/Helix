$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$test = Join-Path $env:RUNNER_TEMP 'PulseHarness.exe'
& "$fx\csc.exe" /nologo /target:exe "/out:$test" /r:Microsoft.CSharp.dll /r:System.Xaml.dll "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" (Resolve-Path tests/PulseHarness.cs).Path
if ($LASTEXITCODE) { throw 'Harness build failed' }
$dir = Join-Path $env:RUNNER_TEMP 'PulseTest'
Copy-Item dist $dir -Recurse -Force
Copy-Item dist/Helix.exe.config "$test.config"
Copy-Item $test $dir
Copy-Item "$test.config" $dir
& "$dir\PulseHarness.exe"
if ($LASTEXITCODE) { throw 'Window checks failed' }
