param(
    [Parameter(Mandatory=$true)][string]$Method,
    [Parameter(Mandatory=$true)][string]$Log,
    [string]$Extra='',
    [switch]$Graphics,
    [switch]$EditorUI
)
$ErrorActionPreference='Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class StormMemoryGuard {
    [StructLayout(LayoutKind.Sequential)] public struct Status {
        public uint length,load; public ulong totalPhysical,availablePhysical,totalPage,availablePage,totalVirtual,availableVirtual,extended;
    }
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref Status value);
    public static double Percent() {var s=new Status();s.length=(uint)Marshal.SizeOf(s);if(!GlobalMemoryStatusEx(ref s))throw new Exception("Cannot measure memory");return 100.0*(1.0-(double)s.availablePhysical/s.totalPhysical);}
}
'@
$percent=[StormMemoryGuard]::Percent()
if($percent -ge 80){throw "STOP: memory is $([math]::Round($percent,1))%; user threshold is 80%."}
$root='D:/Unity/project/Stormfall'
$display=if($Graphics){''}else{'-nographics'}
$batch=if($EditorUI){''}else{'-batchmode'}
$fullLog=[IO.Path]::GetFullPath((Join-Path $root $Log))
$trace="$fullLog.memory.csv"
"seconds,memory_percent" | Set-Content $trace
$job=Start-Process 'D:/Unity/Editors/6000.3.15f1/Editor/Unity.exe' -ArgumentList "$batch $display -projectPath $root -executeMethod $Method $Extra -logFile $fullLog" -WindowStyle Hidden -PassThru
$watch=[Diagnostics.Stopwatch]::StartNew();$peak=$percent
try {
    while(-not $job.WaitForExit(500)){
        $percent=[StormMemoryGuard]::Percent();$peak=[math]::Max($peak,$percent)
        "$($watch.Elapsed.TotalSeconds.ToString('F1')),$($percent.ToString('F2'))" | Add-Content $trace
        if($percent -ge 80){throw "STOP: memory reached $($percent.ToString('F1'))%; user threshold is 80%."}
        if($watch.Elapsed.TotalMinutes -gt 15){throw 'STOP: guarded Unity operation timed out.'}
    }
    "Unity exit=$($job.ExitCode); peak physical memory=$($peak.ToString('F1'))%; log=$Log"
    if($job.ExitCode -ne 0){throw "Unity failed: $Log"}
} finally {
    if(-not $job.HasExited){& taskkill.exe /PID $job.Id /T /F | Out-Null}
}
