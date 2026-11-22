param([ValidateSet('doubles','duo','squad')][string]$Rule='doubles',[string]$Executable='Builds/Native/StormfallToy.exe')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class NetMemory {
 [StructLayout(LayoutKind.Sequential)] public struct Status {public uint length,load;public ulong totalPhysical,availablePhysical,totalPage,availablePage,totalVirtual,availableVirtual,extended;}
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Status value);
 public static double Percent(){var s=new Status();s.length=(uint)Marshal.SizeOf(s);if(!GlobalMemoryStatusEx(ref s))throw new Exception("Memory measurement failed");return 100*(1-(double)s.availablePhysical/s.totalPhysical);}
}
'@
$folder=Join-Path $root ('Validation/Network/'+$Rule+'-'+(Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$jobs=@();$server=$null;$peak=[NetMemory]::Percent();$watch=[Diagnostics.Stopwatch]::StartNew()
if($peak -ge 80){throw 'STOP: memory already at 80%'}
try {
 $server=Start-Process 'D:/DevTools/Node/node.exe' -ArgumentList 'Server/test-host.mjs' -WorkingDirectory $root -WindowStyle Hidden -RedirectStandardOutput "$folder/server.log" -RedirectStandardError "$folder/server-error.log" -PassThru
 if($server.WaitForExit(800)){throw 'Local test lobby failed to start'}
 foreach($i in 0..3){
  $jobs+=Start-Process (Join-Path $root $Executable) -WorkingDirectory $root -WindowStyle Hidden -ArgumentList "-batchmode -force-d3d11 -screen-width 960 -screen-height 600 -screen-fullscreen 0 -job-worker-count 1 -background-job-worker-count 1 -network-test -network-index $i -network-rule $Rule -network-folder $folder -logFile $folder/peer-$i.log" -PassThru
 }
 'seconds,memory_percent' | Set-Content "$folder/memory.csv"
 while(@($jobs|Where-Object{-not $_.HasExited}).Count -gt 0){
  $load=[NetMemory]::Percent();$peak=[math]::Max($peak,$load)
  "$($watch.Elapsed.TotalSeconds),$load" | Add-Content "$folder/memory.csv"
  if($load -ge 80){throw 'STOP: memory reached 80% threshold'}
  if(@($jobs|Where-Object{$_.HasExited -and $_.ExitCode -ne 0}).Count -gt 0){throw "A peer failed. See $folder"}
  if($watch.Elapsed.TotalSeconds -gt 420){throw 'Network acceptance timed out'}
  Start-Sleep -Milliseconds 500
 }
 foreach($job in $jobs){if($job.ExitCode -ne 0){throw "Peer failed. See $folder"}}
 Get-Content "$folder/peer-*.txt"
 "NETWORK_RUN_PASS peak_memory=$($peak.ToString('F1'))% folder=$folder"
} finally {
 foreach($job in $jobs){if(-not $job.HasExited){& taskkill.exe /PID $job.Id /T /F | Out-Null}}
 if($server -and -not $server.HasExited){Stop-Process -Id $server.Id}
}
