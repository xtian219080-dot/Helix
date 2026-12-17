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
@'
using System;
class TestAgent{
 static int Main(string[] args){
   Console.OutputEncoding=new System.Text.UTF8Encoding(false);
   if(args.Length!=4||args[0]!="--mode"||args[1]!="plan"||args[2]!="-p")return 35;
   Console.Write(args[3]);
   return 0;
 }
}
'@| Set-Content "$dir\TestAgent.cs" -Encoding UTF8
& "$fx\csc.exe" /nologo /target:exe "/out:$dir\TestAgent.exe" "$dir\TestAgent.cs"
if ($LASTEXITCODE) { throw 'Fake build failed' }
& "$dir\PulseHarness.exe"
if ($LASTEXITCODE) { throw 'Window checks failed' }
