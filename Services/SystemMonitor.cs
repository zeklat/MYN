using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MYN.Services;

public class DriveInfoSnapshot
{
    public string Name { get; set; } = "";
    public string Label { get; set; } = "";
    public ulong TotalBytes { get; set; }
    public ulong FreeBytes { get; set; }
    public ulong UsedBytes => TotalBytes >= FreeBytes ? TotalBytes - FreeBytes : 0;
    public double UsedPercent => TotalBytes > 0 ? Math.Round(UsedBytes * 100.0 / TotalBytes, 1) : 0;
}

public class SystemInfoSnapshot
{
    public double CpuPercent { get; set; }
    public string CpuName { get; set; } = "Unavailable";
    public int Logical { get; set; }
    public string GpuName { get; set; } = "Unavailable";
    public ulong TotalRam { get; set; }
    public ulong AvailableRam { get; set; }
    public double RamPercent { get; set; }
    public string WindowsVersion { get; set; } = "";
    public string ComputerName { get; set; } = "";
    public TimeSpan Uptime { get; set; }
    public List<DriveInfoSnapshot> Drives { get; set; } = new();
}

public class SystemMonitor : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    private PerformanceCounter? _cpu;
    private readonly string _cpuName;
    private readonly string _gpuName;
    private readonly string _windowsVersion;
    private readonly object _lock = new();
    private double _lastCpu;
    private bool _disposed;

    public SystemMonitor()
    {
        _cpuName = ReadCpuName();
        _gpuName = ReadGpuName();
        _windowsVersion = ReadWindowsVersion();
        try
        {
            _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", true);
            _ = _cpu.NextValue(); // Prime first reading
        }
        catch
        {
            _cpu = null;
        }
    }

    private static string ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return key?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? "Unavailable";
        }
        catch { return "Unavailable"; }
    }

    private static string ReadGpuName()
    {
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (root == null) return "Unavailable";
            foreach (var subName in root.GetSubKeyNames())
            {
                if (!int.TryParse(subName, out _)) continue;
                using var sub = root.OpenSubKey(subName);
                var desc = sub?.GetValue("DriverDesc")?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(desc)) return desc;
            }
        }
        catch { }
        return "Unavailable";
    }

    private static string ReadWindowsVersion()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var product = key?.GetValue("ProductName")?.ToString() ?? "Windows";
            var display = key?.GetValue("DisplayVersion")?.ToString() ?? key?.GetValue("ReleaseId")?.ToString() ?? "";
            var build = key?.GetValue("CurrentBuildNumber")?.ToString() ?? "";
            return string.IsNullOrWhiteSpace(display) ? product : $"{product} {display} (Build {build})";
        }
        catch { return Environment.OSVersion.VersionString; }
    }

    public SystemInfoSnapshot GetSnapshot()
    {
        double cpuVal = _lastCpu;
        lock (_lock)
        {
            if (!_disposed && _cpu != null)
            {
                try { cpuVal = Math.Clamp(Math.Round(_cpu.NextValue(), 1), 0, 100); _lastCpu = cpuVal; }
                catch { }
            }
        }

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref mem);
        var used = mem.ullTotalPhys >= mem.ullAvailPhys ? mem.ullTotalPhys - mem.ullAvailPhys : 0;
        var ramPct = mem.ullTotalPhys > 0 ? Math.Round(used * 100.0 / mem.ullTotalPhys, 1) : 0;

        var drives = new List<DriveInfoSnapshot>();
        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady && x.DriveType == DriveType.Fixed))
            {
                drives.Add(new DriveInfoSnapshot
                {
                    Name = d.Name.TrimEnd('\\'),
                    Label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Local Disk" : d.VolumeLabel,
                    TotalBytes = (ulong)d.TotalSize,
                    FreeBytes = (ulong)d.AvailableFreeSpace
                });
            }
        }
        catch { }

        return new SystemInfoSnapshot
        {
            CpuPercent = cpuVal,
            CpuName = _cpuName,
            Logical = Environment.ProcessorCount,
            GpuName = _gpuName,
            TotalRam = mem.ullTotalPhys,
            AvailableRam = mem.ullAvailPhys,
            RamPercent = ramPct,
            WindowsVersion = _windowsVersion,
            ComputerName = Environment.MachineName,
            Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            Drives = drives
        };
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _cpu?.Dispose();
            _cpu = null;
        }
    }
}
