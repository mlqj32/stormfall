param(
    [Parameter(Mandatory=$true)][string]$Arguments,
    [Parameter(Mandatory=$true)][string]$Log,
    [int]$TimeoutSeconds=600,
    [string]$ProjectRoot='D:/Unity/project/StormfallToy',
    [string]$Executable='Builds/Native/StormfallToy.exe'
)
$ErrorActionPreference='Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ToyPlayerMemory {
    [StructLayout(LayoutKind.Sequential)] public struct Status {
        public uint length,load; public ulong totalPhysical,availablePhysical,totalPage,availablePage,totalVirtual,availableVirtual,extended;
    }
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref Status value);
    public static double Percent() {var s=new Status();s.length=(uint)Marshal.SizeOf(s);if(!GlobalMemoryStatusEx(ref s))throw new Exception("Cannot measure memory");return 100.0*(1.0-(double)s.availablePhysical/s.totalPhysical);}
}
'@
$root=$ProjectRoot
$percent=[ToyPlayerMemory]::Percent()
if($percent -ge 80){throw 'STOP: physical memory already at 80% threshold.'}
$fullLog=[IO.Path]::GetFullPath((Join-Path $root $Log));$trace="$fullLog.memory.csv"
'seconds,memory_percent' | Set-Content $trace
$job=Start-Process (Join-Path $root $Executable) -WorkingDirectory $root -ArgumentList "-batchmode -force-d3d11 -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -job-worker-count 2 $Arguments -logFile $fullLog" -WindowStyle Hidden -PassThru
$watch=[Diagnostics.Stopwatch]::StartNew();$peak=$percent
try {
    while(-not $job.WaitForExit(500)){
        $percent=[ToyPlayerMemory]::Percent();$peak=[math]::Max($peak,$percent)
        "$($watch.Elapsed.TotalSeconds.ToString('F1')),$($percent.ToString('F2'))" | Add-Content $trace
        if($percent -ge 80){throw 'STOP: physical memory reached 80% threshold.'}
        if($watch.Elapsed.TotalSeconds -gt $TimeoutSeconds){throw 'STOP: player validation timed out.'}
    }
    "Player exit=$($job.ExitCode); peak physical memory=$($peak.ToString('F1'))%; log=$Log"
    if($job.ExitCode -ne 0){throw "Native validation failed: $Log"}
} finally {
    if(-not $job.HasExited){& taskkill.exe /PID $job.Id /T /F | Out-Null}
}
