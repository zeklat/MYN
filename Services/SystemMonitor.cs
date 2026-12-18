using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace MYN.Services;

public class SystemInfoSnapshot
{
    public double CpuPercent {get;set;}public string CpuName {get;set;}="Unavailable";public int Cores {get;set;}public int Logical {get;set;}
    public ulong TotalRam {get;set;}public ulong AvailableRam {get;set;}public double RamPercent {get;set;}
    public string WindowsVersion {get;set;}="";public string ComputerName {get;set;}="";public TimeSpan Uptime {get;set;}
}

public class SystemMonitor
{
    [StructLayout(LayoutKind.Sequential)]private struct MEMORYSTATUSEX{public uint dwLength;public uint dwMemoryLoad;public ulong ullTotalPhys;public ulong ullAvailPhys;public ulong ullTotalPageFile;public ulong ullAvailPageFile;public ulong ullTotalVirtual;public ulong ullAvailVirtual;public ulong ullAvailExtendedVirtual;}
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    private readonly PerformanceCounter _cpu=new("Processor","% Processor Time","_Total",true);

    public SystemInfoSnapshot GetSnapshot()
    {
        var mem=new MEMORYSTATUSEX{dwLength=(uint)Marshal.SizeOf<MEMORYSTATUSEX>()};GlobalMemoryStatusEx(ref mem);
        var used=mem.ullTotalPhys-mem.ullAvailPhys;
        var cpuName="Unavailable";
        try{var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");cpuName=key?.GetValue("ProcessorNameString")?.ToString()?.Trim()??"Unavailable";}catch{}
        var uptime=TimeSpan.FromMilliseconds(Environment.TickCount64);
        return new SystemInfoSnapshot{CpuPercent=Math.Round(_cpu.NextValue(),1),CpuName=cpuName,Cores=Environment.ProcessorCount,Logical=Environment.ProcessorCount,TotalRam=mem.ullTotalPhys,AvailableRam=mem.ullAvailPhys,RamPercent=Math.Round(used*100.0/mem.ullTotalPhys,1),WindowsVersion=Environment.OSVersion.VersionString,ComputerName=Environment.MachineName,Uptime=uptime};
    }
}
