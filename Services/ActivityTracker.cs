using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using MYN.Models;

namespace MYN.Services;

public class ActivityTracker : IDisposable
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint processId);
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    private readonly Database _db;
    private readonly DispatcherTimer _timer;
    private string _currentKey="";
    private DateTime _sessionStart;
    private bool _paused;

    public bool IsPaused { get=>_paused; set { if(value) EndSession(); _paused=value; if(!value&&_currentKey=="") StartSample(); } }

    public ActivityTracker(Database db)
    {
        _db=db;
        _timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        _timer.Tick+=(s,e)=>Sample();
        _timer.Start();
    }

    private void StartSample()
    { try {
        var handle=GetForegroundWindow();if(handle==IntPtr.Zero)return;
        GetWindowThreadProcessId(handle,out var pid);
        using var process=Process.GetProcessById((int)pid);
        var name=process.ProcessName;
        if(name.Equals("MYN",StringComparison.OrdinalIgnoreCase)||name.Equals("Idle",StringComparison.OrdinalIgnoreCase)||name.Equals("SearchHost",StringComparison.OrdinalIgnoreCase)||name.Equals("ShellExperienceHost",StringComparison.OrdinalIgnoreCase)||name.Equals("StartMenuExperienceHost",StringComparison.OrdinalIgnoreCase))return;
        var path="";try{path=process.MainModule?.FileName??"";}catch{}
        var key=$"{name}|{path}";
        if(_currentKey==key)return;
        EndSession();
        _currentKey=key;_sessionStart=DateTime.Now;
    } catch { EndSession(); } }

    private void Sample()
    {
        if(_paused)return;
        var info=new LASTINPUTINFO{cbSize=(uint)Marshal.SizeOf<LASTINPUTINFO>()};
        if(!GetLastInputInfo(ref info))return;
        var idle=Environment.TickCount64-info.dwTime;
        if(idle>60_000){EndSession();return;}
        StartSample();
    }

    private void EndSession()
    {
        if(string.IsNullOrEmpty(_currentKey)||_sessionStart==default)return;
        var seconds=(int)Math.Max(0,(DateTime.Now-_sessionStart).TotalSeconds);
        if(seconds>=5)
        {
            var parts=_currentKey.Split('|',2);
            _db.SaveUsageSession(new UsageSession{AppName=parts[0],ExecutablePath=parts.Length>1?parts[1]:"",Category=Classify(parts[0]),StartTime=_sessionStart,EndTime=DateTime.Now,DurationSeconds=seconds});
        }
        _currentKey="";_sessionStart=default;
    }

    public static string Classify(string name)
    {
        var n=name.ToLowerInvariant();
        if(n.Contains("devenv")||n.Contains("code")||n.Contains("studio")||n.Contains("terminal")||n.Contains("powershell"))return "Development";
        if(n.Contains("photoshop")||n.Contains("premiere")||n.Contains("illustrator")||n.Contains("blender")||n.Contains("figma"))return "Design & Editing";
        if(n.Contains("chrome")||n.Contains("edge")||n.Contains("firefox")||n.Contains("brave"))return "Browsers";
        if(n.Contains("word")||n.Contains("excel")||n.Contains("outbox")||n.Contains("notepad")||n.Contains("onenote"))return "Productivity";
        if(n.Contains("steam")||n.Contains("epic")||n.Contains("game")||n.Contains("roblox"))return "Gaming";
        return "Other";
    }

    public void Dispose(){EndSession();_timer.Stop();}
}
