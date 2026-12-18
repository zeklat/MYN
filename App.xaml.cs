using System;
using System.Configuration;
using System.Data;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using MYN.Services;

namespace MYN;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    public Database Database {get;}=new();
    public ActivityTracker ActivityTracker {get;}
    public ClipboardMonitor ClipboardMonitor {get;}
    private NotifyIcon? _tray;
    private readonly DispatcherTimer _reminderTimer=new(){Interval=TimeSpan.FromMinutes(15)};

    public App()
    {
        DispatcherUnhandledException+=(s,e)=>{WriteCrash(e.Exception);e.Handled=true;};
        AppDomain.CurrentDomain.UnhandledException+=(s,e)=>{if(e.ExceptionObject is Exception ex)WriteCrash(ex);};
        ActivityTracker=new ActivityTracker(Database);
        ActivityTracker.IsPaused=Database.GetSetting("ActivityTrackingEnabled","true")!="true";
        ClipboardMonitor=new ClipboardMonitor(Database);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        InitializeTray();
        if(Database.GetSetting("NotificationsEnabled","true")=="true")
        {_reminderTimer.Tick+=(s,a)=>CheckTaskReminders();_reminderTimer.Start();CheckTaskReminders();}
    }

    private void InitializeTray()
    {
        _tray=new NotifyIcon{Text="MYN — Personal Control Center",Visible=Database.GetSetting("MinimizeToTray","true")=="true",Icon=System.Drawing.SystemIcons.Application};
        var menu=new ContextMenuStrip();
        var open=new ToolStripMenuItem("Open MYN");open.Click+=(s,e)=>RestoreMainWindow();
        var pause=new ToolStripMenuItem("Pause activity tracking");pause.Click+=(s,e)=>{ActivityTracker.IsPaused=true;Database.SetSetting("ActivityTrackingEnabled","false");};
        var resume=new ToolStripMenuItem("Resume activity tracking");resume.Click+=(s,e)=>{ActivityTracker.IsPaused=false;Database.SetSetting("ActivityTrackingEnabled","true");};
        var exit=new ToolStripMenuItem("Exit MYN");exit.Click+=(s,e)=>{ActivityTracker.Dispose();ClipboardMonitor.Dispose();_tray?.Dispose();Shutdown();};
        menu.Items.Add(open);menu.Items.Add(pause);menu.Items.Add(resume);menu.Items.Add(new ToolStripSeparator());menu.Items.Add(exit);
        _tray.ContextMenuStrip=menu;_tray.DoubleClick+=(s,e)=>RestoreMainWindow();
    }

    public void RestoreMainWindow(){if(MainWindow==null)return;MainWindow.Show();MainWindow.WindowState=WindowState.Normal;MainWindow.Activate();}

    private void CheckTaskReminders()
    { foreach(var task in Database.GetTasks().Where(t=>!t.IsCompleted&&t.DueDate.HasValue)){var due=task.DueDate.GetValueOrDefault();var remaining=due-DateTime.Now;if(remaining<=TimeSpan.FromHours(24)&&remaining>-TimeSpan.FromHours(1)){_tray?.ShowBalloonTip(5000,"MYN task reminder",task.Title,ToolTipIcon.Info);break;}} }

    protected override void OnExit(ExitEventArgs e){_reminderTimer.Stop();ActivityTracker.Dispose();ClipboardMonitor.Dispose();_tray?.Dispose();base.OnExit(e);}

    private static void WriteCrash(Exception ex)
    {try{var root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MYN");System.IO.Directory.CreateDirectory(root);System.IO.File.WriteAllText(System.IO.Path.Combine(root,"crash.log"),ex.ToString());}catch{}}
}

