using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MYN.Models;
using MYN.Services;

namespace MYN.Views;

public partial class Phase2Page : Page, IDisposable
{
    private readonly string _page;
    private readonly Database _db=new();
    private readonly DispatcherTimer _systemTimer;
    private readonly DispatcherTimer _analyticsTimer;
    private readonly DownloadsMonitor? _downloads;
    private List<object> _objects=new();

    public Phase2Page(string page)
    {
        InitializeComponent();_page=page;TitleText.Text=page;
        PrimaryButton.Visibility=Visibility.Visible;SecondaryButton.Visibility=Visibility.Visible;
        Configure();
        _systemTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        if(page=="System")_systemTimer.Tick+=(s,e)=>RefreshSystem();
        if(page=="Downloads")_downloads=new DownloadsMonitor(_db);
        _analyticsTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
        if(page=="Analytics"){_analyticsTimer.Tick+=(s,e)=>RefreshAnalytics();_analyticsTimer.Start();}
        Refresh();
    }

    private void Configure()
    {
        SearchBox.Visibility=Visibility.Visible;
        switch(_page)
        {
            case "Analytics":PrimaryButton.Content="Refresh";SecondaryButton.Visibility=Visibility.Collapsed;SearchBox.Visibility=Visibility.Collapsed;AnalyticsPanel.Visibility=Visibility.Visible;ItemsList.Visibility=Visibility.Collapsed;break;
            case "Clipboard":PrimaryButton.Content=(_db.GetSetting("ClipboardEnabled","false")=="true"?"Pause":"Enable");SecondaryButton.Content="Clear history";break;
            case "Downloads":PrimaryButton.Content="Refresh";SecondaryButton.Content="Change folder";break;
            case "Startup":PrimaryButton.Content="Refresh";SecondaryButton.Content="Open location";var startup=StartupManager.Scan();_db.SaveStartupEntries(startup);break;
            case "System":PrimaryButton.Content="Refresh";SecondaryButton.Visibility=Visibility.Collapsed;SearchBox.Visibility=Visibility.Collapsed;SystemPanel.Visibility=Visibility.Visible;ItemsList.Visibility=Visibility.Collapsed;_systemTimer.Start();break;
        }
    }

    private void Refresh()
    {
        _objects.Clear();
        IEnumerable<object> source=Array.Empty<object>();
        var filter=SearchBox.Text?.Trim()??"";
        switch(_page)
        {
            case "Clipboard":source=_db.GetClipboardEntries().Cast<object>();break;
            case "Downloads":source=(_downloads!=null?_db.GetDownloads():Enumerable.Empty<DownloadRecord>().ToList()).Cast<object>();break;
            case "Startup":source=_db.GetStartupEntries().Cast<object>();break;
        }
        foreach(var item in source)
        {
            var text=item switch{ClipboardEntry c=>$"{(c.IsPinned?"★ ":"")}{c.Text}  •  {c.CopiedAt:g}",DownloadRecord d=>$"{d.Name}  •  {FormatSize(d.SizeBytes)}  •  {d.DateChanged:g}",StartupEntry s=>$"{(s.Enabled?"Enabled":"Disabled")}  •  {s.Name}  •  {s.Location}",_=>item.ToString()??""};
            if(string.IsNullOrWhiteSpace(filter)||text.Contains(filter,StringComparison.OrdinalIgnoreCase))_objects.Add(item);
        }
        ItemsList.ItemsSource=_objects.Select(item=>item switch{ClipboardEntry c=>$"{(c.IsPinned?"★ ":"")}{c.Text}  •  {c.CopiedAt:g}",DownloadRecord d=>$"{d.Name}  •  {FormatSize(d.SizeBytes)}  •  {d.DateChanged:g}",StartupEntry s=>$"{(s.Enabled?"Enabled":"Disabled")}  •  {s.Name}  •  {s.Location}",_=>item.ToString()??""}).ToList();
        if(_page=="Analytics")RefreshAnalytics();
        if(_page=="System")RefreshSystem();
        if(_page=="Downloads"&&_objects.Count==0)_downloads?.RefreshExisting();
    }

    private void RefreshAnalytics()
    {
        var today=DateTime.Today;var sessions=_db.GetUsageSessions(today.AddDays(-30),today.AddDays(1));
        var todaySessions=sessions.Where(s=>s.StartTime.Date==today).ToList();var total=todaySessions.Sum(s=>s.DurationSeconds);var apps=todaySessions.GroupBy(s=>s.AppName).ToList();
        StatGrid.Children.Clear();
        AddStat("Active today",FormatDuration(total));AddStat("Applications",apps.Count.ToString());AddStat("Most used",apps.OrderByDescending(g=>g.Sum(s=>s.DurationSeconds)).FirstOrDefault()?.Key??"None");AddStat("30-day average",FormatDuration((int)Math.Round(sessions.Sum(s=>s.DurationSeconds)/30.0)));
        var daily=new List<string>();for(var i=6;i>=0;i--){var date=today.AddDays(-i);var sec=sessions.Where(s=>s.StartTime.Date==date).Sum(s=>s.DurationSeconds);daily.Add($"{date:MMM d}  •  {FormatDuration(sec)}");}ChartList.ItemsSource=daily;
        TopApps.ItemsSource=apps.OrderByDescending(g=>g.Sum(s=>s.DurationSeconds)).Take(8).Select(g=>$"{g.Key}  •  {FormatDuration(g.Sum(s=>s.DurationSeconds))}").ToList();
    }

    private void AddStat(string title,string value)
    { var b=new Border{Margin=new Thickness(0,0,10,0),Padding=new Thickness(14),CornerRadius=new CornerRadius(10),Background=(System.Windows.Media.Brush)FindResource("Brush.CardHover"),BorderBrush=(System.Windows.Media.Brush)FindResource("Brush.Border"),BorderThickness=new Thickness(1)};var p=new StackPanel();p.Children.Add(new TextBlock{Text=title,Foreground=(System.Windows.Media.Brush)FindResource("Brush.Muted")});p.Children.Add(new TextBlock{Text=value,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,0),Foreground=(System.Windows.Media.Brush)FindResource("Brush.Text")});b.Child=p;StatGrid.Children.Add(b); }

    private void RefreshSystem()
    {
        var monitor=new SystemMonitor();var s=monitor.GetSnapshot();SystemContent.Children.Clear();
        AddSystemCard("CPU",$"{s.CpuName}\nUsage: {s.CpuPercent:N1}%\nCores: {s.Cores}  Logical processors: {s.Logical}");
        AddSystemCard("Memory",$"Used: {FormatBytes(s.TotalRam-s.AvailableRam)} / {FormatBytes(s.TotalRam)}\nAvailable: {FormatBytes(s.AvailableRam)}  •  {s.RamPercent:N1}% used");
        AddSystemCard("GPU","Unavailable on this hardware using lightweight Windows monitoring.");
        var drives=string.Join("\n",DriveInfo.GetDrives().Where(d=>d.IsReady).Select(d=>{var used=d.TotalSize-d.AvailableFreeSpace;var pct=used*100.0/d.TotalSize;return $"{d.Name}  {FormatBytes((ulong)d.AvailableFreeSpace)} free / {FormatBytes((ulong)d.TotalSize)}  •  {pct:N1}% used";}));AddSystemCard("Storage",drives);
        AddSystemCard("System",$"Windows: {s.WindowsVersion}\nComputer: {s.ComputerName}\nUptime: {s.Uptime.Days}d {s.Uptime.Hours}h {s.Uptime.Minutes}m");
    }

    private void AddSystemCard(string title,string value){var b=new Border{Margin=new Thickness(0,0,0,10),Padding=new Thickness(16),CornerRadius=new CornerRadius(10),Background=(System.Windows.Media.Brush)FindResource("Brush.CardHover"),BorderBrush=(System.Windows.Media.Brush)FindResource("Brush.Border"),BorderThickness=new Thickness(1)};var p=new StackPanel();p.Children.Add(new TextBlock{Text=title,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=(System.Windows.Media.Brush)FindResource("Brush.Text")});p.Children.Add(new TextBlock{Text=value,Margin=new Thickness(0,8,0,0),Foreground=(System.Windows.Media.Brush)FindResource("Brush.Text")});b.Child=p;SystemContent.Children.Add(b);}

    private void PrimaryAction(object sender,RoutedEventArgs e)
    {
        if(_page=="Clipboard")
        {var enabled=_db.GetSetting("ClipboardEnabled","false")=="true";var next=!enabled;_db.SetSetting("ClipboardEnabled",next?"true":"false");if(System.Windows.Application.Current is App app)app.ClipboardMonitor.SetPaused(!next);PrimaryButton.Content=next?"Pause":"Enable";}
        if(_page=="Downloads")Refresh();
        if(_page=="Startup"){var entries=StartupManager.Scan();_db.SaveStartupEntries(entries);Refresh();}
        if(_page=="Analytics")Refresh();
        if(_page=="System")RefreshSystem();
    }

    private void SecondaryAction(object sender,RoutedEventArgs e)
    {
        if(_page=="Clipboard"){if(System.Windows.MessageBox.Show("Clear unpinned clipboard history?","MYN",System.Windows.MessageBoxButton.YesNo)==System.Windows.MessageBoxResult.Yes)_db.ClearClipboard();}
        if(_page=="Downloads")
        {var path=new PromptWindow("Downloads folder path",_db.GetSetting("DownloadsFolder","")){Owner=Window.GetWindow(this)};if(path.ShowDialog()==true&&Directory.Exists(path.Response)){_db.SetSetting("DownloadsFolder",path.Response);System.Windows.MessageBox.Show("The folder preference will be used after MYN restarts.","MYN");}}
        if(_page=="Startup"&&ItemsList.SelectedIndex>=0&&ItemsList.SelectedIndex<_objects.Count)if(_objects[ItemsList.SelectedIndex] is StartupEntry s)Launcher.OpenFolder(Path.GetDirectoryName(s.Command)??Environment.GetFolderPath(Environment.SpecialFolder.Startup));
        Refresh();
    }

    private void SearchChanged(object sender,TextChangedEventArgs e)=>Refresh();

    private void ItemDoubleClick(object sender,MouseButtonEventArgs e)
    {
        if(ItemsList.SelectedIndex<0||ItemsList.SelectedIndex>=_objects.Count)return;
        switch(_objects[ItemsList.SelectedIndex])
        {case ClipboardEntry c:try{System.Windows.Clipboard.SetText(c.Text);}catch{}break;case DownloadRecord d:Launcher.Open(d.Path);break;case StartupEntry s:
            if(s.IsReadOnly){System.Windows.MessageBox.Show("This startup entry is read-only or requires elevated permissions.","MYN");break;}if(System.Windows.MessageBox.Show($"{(s.Enabled?"Disable":"Enable")} startup entry '{s.Name}'?","MYN",System.Windows.MessageBoxButton.YesNo)==System.Windows.MessageBoxResult.Yes){if(StartupManager.SetEnabled(s,!s.Enabled)){Refresh();}else System.Windows.MessageBox.Show("MYN could not change this startup entry.","MYN");}break;}
    }

    private static string FormatDuration(int seconds){var span=TimeSpan.FromSeconds(seconds);return span.TotalHours>=1?$"{(int)span.TotalHours}h {span.Minutes}m":$"{span.Minutes}m {span.Seconds}s";}
    private static string FormatSize(long bytes){if(bytes<1024)return $"{bytes} B";if(bytes<1048576)return $"{bytes/1024.0:F1} KB";return $"{bytes/1048576.0:F1} MB";}
    private static string FormatBytes(ulong bytes)=>$"{bytes/1024d/1024d/1024d:F1} GB";
    public void Dispose(){_systemTimer.Stop();_analyticsTimer.Stop();_downloads?.Dispose();}
}
