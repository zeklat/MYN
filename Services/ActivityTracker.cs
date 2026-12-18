using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using MYN.Models;

namespace MYN.Services;

public class ActivityTracker : IDisposable
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    private readonly Database _db;
    private readonly System.Threading.Timer _timer;
    private readonly object _lock = new();
    private string _currentKey = "";
    private DateTime _sessionStart;
    private volatile bool _paused;
    private volatile bool _disposed;

    public bool IsPaused
    {
        get => _paused;
        set
        {
            lock (_lock)
            {
                if (value) EndSession();
                _paused = value;
            }
        }
    }

    public ActivityTracker(Database db)
    {
        _db = db;
        _timer = new System.Threading.Timer(_ => Sample(), null, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3));
    }

    private void Sample()
    {
        if (_paused || _disposed) return;
        lock (_lock)
        {
            if (_paused || _disposed) return;
            try
            {
                var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
                if (!GetLastInputInfo(ref info)) return;
                var idleMs = unchecked((uint)Environment.TickCount - info.dwTime);
                if (idleMs > 60_000)
                {
                    EndSession();
                    return;
                }

                var handle = GetForegroundWindow();
                if (handle == IntPtr.Zero) return;
                GetWindowThreadProcessId(handle, out var pid);
                if (pid == 0) return;

                using var process = Process.GetProcessById((int)pid);
                var name = process.ProcessName;
                if (string.IsNullOrWhiteSpace(name) ||
                    name.Equals("MYN", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("LockApp", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("SearchHost", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("SearchApp", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("ShellExperienceHost", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var path = "";
                try { path = process.MainModule?.FileName ?? ""; } catch { }
                var key = $"{name}|{path}";
                if (_currentKey == key) return;
                EndSession();
                _currentKey = key;
                _sessionStart = DateTime.Now;
            }
            catch
            {
                EndSession();
            }
        }
    }

    private void EndSession()
    {
        if (string.IsNullOrEmpty(_currentKey) || _sessionStart == default) return;
        var now = DateTime.Now;
        var seconds = (int)Math.Max(0, (now - _sessionStart).TotalSeconds);
        if (seconds >= 5)
        {
            var parts = _currentKey.Split('|', 2);
            try
            {
                _db.SaveUsageSession(new UsageSession
                {
                    AppName = parts[0],
                    ExecutablePath = parts.Length > 1 ? parts[1] : "",
                    Category = Classify(parts[0]),
                    StartTime = _sessionStart,
                    EndTime = now,
                    DurationSeconds = seconds
                });
            }
            catch { }
        }
        _currentKey = "";
        _sessionStart = default;
    }

    public static string Classify(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("devenv") || n.Contains("code") || n.Contains("cursor") || n.Contains("studio") || n.Contains("terminal") || n.Contains("powershell") || n.Contains("wt") || n.Contains("rider") || n.Contains("pycharm")) return "Development";
        if (n.Contains("photoshop") || n.Contains("premiere") || n.Contains("illustrator") || n.Contains("blender") || n.Contains("figma") || n.Contains("afterfx") || n.Contains("resolve")) return "Design & Editing";
        if (n.Contains("chrome") || n.Contains("edge") || n.Contains("firefox") || n.Contains("brave") || n.Contains("opera") || n.Contains("arc")) return "Browsers";
        if (n.Contains("word") || n.Contains("excel") || n.Contains("powerpnt") || n.Contains("outlook") || n.Contains("notepad") || n.Contains("onenote") || n.Contains("notion") || n.Contains("obsidian")) return "Productivity";
        if (n.Contains("steam") || n.Contains("epic") || n.Contains("game") || n.Contains("roblox") || n.Contains("minecraft") || n.Contains("valorant")) return "Gaming";
        if (n.Contains("spotify") || n.Contains("vlc") || n.Contains("discord") || n.Contains("obs") || n.Contains("music")) return "Media";
        return "Other";
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            EndSession();
            _timer.Dispose();
        }
    }
}
