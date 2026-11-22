param(
    [Parameter(Mandatory=$true)][string]$Executable,
    [Parameter(Mandatory=$true)][string]$Log
)
$ErrorActionPreference='Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class StormPlayerMemoryGuard {
    [StructLayout(LayoutKind.Sequential)] public struct Status {
        public uint length,load; public ulong totalPhysical,availablePhysical,totalPage,availablePage,totalVirtual,availableVirtual,extended;
    }
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref Status value);
    public static double Percent(){var s=new Status();s.length=(uint)Marshal.SizeOf(s);if(!GlobalMemoryStatusEx(ref s))throw new Exception("Cannot measure memory");return 100.0*(1.0-(double)s.availablePhysical/s.totalPhysical);}
}
'@
$percent=[StormPlayerMemoryGuard]::Percent()
if($percent -ge 80){throw "STOP: memory is $percent%; user threshold is 80%."}
$root='D:/Unity/project/Stormfall'
$fullLog=[IO.Path]::GetFullPath((Join-Path $root $Log))
$trace="$fullLog.memory.csv"
"seconds,memory_percent" | Set-Content $trace
$playerPath=if([IO.Path]::IsPathRooted($Executable)){[IO.Path]::GetFullPath($Executable)}else{[IO.Path]::GetFullPath((Join-Path $root $Executable))}
$job=Start-Process $playerPath -WorkingDirectory $root -ArgumentList "-storm-startup-shell-test -storm-map 3 -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile $fullLog" -WindowStyle Hidden -PassThru
$watch=[Diagnostics.Stopwatch]::StartNew();$peak=$percent
try {
    while(-not $job.WaitForExit(500)){
        $percent=[StormPlayerMemoryGuard]::Percent();$peak=[math]::Max($peak,$percent)
        "$($watch.Elapsed.TotalSeconds.ToString('F1')),$($percent.ToString('F2'))" | Add-Content $trace
        if($percent -ge 80){throw "STOP: memory reached $($percent.ToString('F1'))%; user threshold is 80%."}
        if($watch.Elapsed.TotalSeconds -gt 90){throw 'STOP: lightweight startup shell timed out.'}
    }
    "Player exit=$($job.ExitCode); peak physical memory=$($peak.ToString('F1'))%; log=$Log"
    if($job.ExitCode -ne 0){throw "Player shell check failed: $Log"}
} finally {
    if(-not $job.HasExited){& taskkill.exe /PID $job.Id /T /F | Out-Null}
}
