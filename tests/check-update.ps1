$ErrorActionPreference='Stop'
$root=Join-Path $env:RUNNER_TEMP ('Helix test '+[guid]::NewGuid().ToString('N'))
New-Item $root -ItemType Directory | Out-Null
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
@'
class Fake {
 static void Main(){
   var signal=System.Environment.GetEnvironmentVariable("HELIX_FIRST_PAINT");
   if(signal!=null && System.IO.File.Exists("respond")){
     System.Threading.EventWaitHandle.OpenExisting(signal).Set();
     System.Threading.Thread.Sleep(2700);
   }
 }
}
'@ | Set-Content "$root\fake.cs" -Encoding Ascii
& "$fx\csc.exe" /nologo /target:winexe "/out:$root\Helix.exe" "$root\fake.cs"
if($LASTEXITCODE){throw "fake build"}
foreach($mode in 'pass','rollback'){
 $token=[guid]::NewGuid().ToString('N')
 $dir="$root\$mode"
 $stage="$dir.next-$token"
 New-Item $dir,$stage -ItemType Directory|Out-Null
 Copy-Item "$root/Helix.exe" $dir
 Copy-Item "$root/Helix.exe" $stage
 Set-Content "$dir/old" 'saved'
 if($mode -eq 'pass'){Set-Content "$stage/respond" 'yes'}
 $old=Start-Process powershell.exe -ArgumentList '-NoProfile -Command Start-Sleep -Seconds 2' -PassThru
 $runner=Start-Process .\dist\Helix.Update.exe -ArgumentList "$($old.Id) `"$dir`" `"$stage`" $token" -PassThru
 if(!$runner.WaitForExit(20000)){throw 'updater timeout'}
 if($mode -eq 'pass' -and ($runner.ExitCode -ne 0 -or !(Test-Path "$dir/respond") -or !(Test-Path "$dir.backup-$token/old"))){throw 'install failed'}
 if($mode -eq 'rollback' -and ($runner.ExitCode -ne 1 -or !(Test-Path "$dir/old"))){throw 'rollback failed'}
 Write-Host "Update $mode PASS"
}
