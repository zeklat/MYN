using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Threading;
using MYN.Services;

namespace MYN;

public partial class App : System.Windows.Application
{
    public Database Database { get; } = new();
    public SystemMonitor SystemMonitor { get; } = new();
    public ActivityTracker ActivityTracker { get; }
    public ClipboardMonitor ClipboardMonitor { get; }
    public DownloadsMonitor DownloadsMonitor { get; }

    private NotifyIcon? _tray;
    private readonly DispatcherTimer _reminderTimer = new() { Interval = TimeSpan.FromMinutes(15) };
    public bool IsExplicitExit { get; set; }

    public static App CurrentApp => (App)Current;

    public App()
    {
        DispatcherUnhandledException += (_, e) => { WriteCrash(e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) WriteCrash(ex); };

        ActivityTracker = new ActivityTracker(Database);
        ActivityTracker.IsPaused = Database.GetSetting("ActivityTrackingEnabled", "true") != "true";
        ClipboardMonitor = new ClipboardMonitor(Database);
        DownloadsMonitor = new DownloadsMonitor(Database);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ApplySavedTheme();
        ApplySavedAccent();
        InitializeTray();

        if (Database.GetSetting("NotificationsEnabled", "true") == "true")
        {
            _reminderTimer.Tick += (_, _) => CheckTaskReminders();
            _reminderTimer.Start();
        }
    }

    public void ApplySavedTheme()
    {
        var saved = Database.GetSetting("Theme", "Dark");
        ApplyTheme(saved);
    }

    public void ApplyTheme(string theme)
    {
        string target = theme;
        if (theme == "System")
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                target = (val is int i && i == 1) ? "Light" : "Dark";
            }
            catch { target = "Dark"; }
        }
        var dicts = Resources.MergedDictionaries;
        var current = dicts.FirstOrDefault(d => d.Source?.OriginalString.Contains("Themes/") == true);
        if (current != null) dicts.Remove(current);
        dicts.Insert(0, new ResourceDictionary { Source = new Uri($"Themes/{target}.xaml", UriKind.Relative) });
        ApplySavedAccent();
    }

    public void ApplySavedAccent()
    {
        var hex = Database.GetSetting("AccentColor", "#6C7BFF");
        ApplyAccent(hex);
    }

    public void ApplyAccent(string hex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            var soft = System.Windows.Media.Color.FromArgb(42, color.R, color.G, color.B);
            var hover = System.Windows.Media.Color.FromRgb(
                (byte)Math.Min(255, color.R + 20),
                (byte)Math.Min(255, color.G + 20),
                (byte)Math.Min(255, color.B + 20));
            Resources["Brush.Accent"] = new SolidColorBrush(color);
            Resources["Brush.AccentHover"] = new SolidColorBrush(hover);
            Resources["Brush.AccentSoft"] = new SolidColorBrush(soft);
            Resources["Color.Accent"] = color;
        }
        catch { }
    }

    private void InitializeTray()
    {
        System.Drawing.Icon trayIcon = System.Drawing.SystemIcons.Application;
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "myn.ico");
            if (File.Exists(iconPath)) trayIcon = new System.Drawing.Icon(iconPath);
        }
        catch { }

        _tray = new NotifyIcon
        {
            Text = "MYN — Personal Control Center",
            Visible = Database.GetSetting("MinimizeToTray", "true") == "true",
            Icon = trayIcon
        };
        var menu = new ContextMenuStrip();
        var open = new ToolStripMenuItem("Open MYN");
        open.Click += (_, _) => RestoreMainWindow();
        var pause = new ToolStripMenuItem("Pause activity tracking");
        pause.Click += (_, _) => { ActivityTracker.IsPaused = true; Database.SetSetting("ActivityTrackingEnabled", "false"); };
        var resume = new ToolStripMenuItem("Resume activity tracking");
        resume.Click += (_, _) => { ActivityTracker.IsPaused = false; Database.SetSetting("ActivityTrackingEnabled", "true"); };
        var exit = new ToolStripMenuItem("Exit MYN");
        exit.Click += (_, _) => { IsExplicitExit = true; Shutdown(); };
        menu.Items.Add(open);
        menu.Items.Add(pause);
        menu.Items.Add(resume);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exit);
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => RestoreMainWindow();
    }

    public void UpdateTrayVisibility()
    {
        if (_tray != null)
            _tray.Visible = Database.GetSetting("MinimizeToTray", "true") == "true";
    }

    public void RestoreMainWindow()
    {
        if (MainWindow == null) return;
        MainWindow.Show();
        MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
    }

    private void CheckTaskReminders()
    {
        if (Database.GetSetting("NotificationsEnabled", "true") != "true") return;
        foreach (var task in Database.GetTasks().Where(t => !t.IsCompleted && t.DueDate.HasValue))
        {
            var remaining = task.DueDate!.Value - DateTime.Now;
            if (remaining <= TimeSpan.FromHours(24) && remaining > -TimeSpan.FromHours(1))
            {
                _tray?.ShowBalloonTip(5000, "MYN Task Reminder", task.Title, ToolTipIcon.Info);
                break;
            }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _reminderTimer.Stop();
        ActivityTracker.Dispose();
        ClipboardMonitor.Dispose();
        DownloadsMonitor.Dispose();
        SystemMonitor.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }

    private static void WriteCrash(Exception ex)
    {
        try
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYN");
            Directory.CreateDirectory(root);
            File.AppendAllText(Path.Combine(root, "crash.log"), $"[{DateTime.Now:O}]\n{ex}\n\n");
        }
        catch { }
    }
}
