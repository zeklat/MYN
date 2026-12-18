using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MYN.Models;
using MYN.Services;

namespace MYN.Views;

public partial class HomePage : Page, IDisposable
{
    private readonly MainWindow _main;
    private readonly Database _db;
    private readonly DispatcherTimer _sysTimer;
    private bool _isLoadingSys;

    public HomePage(MainWindow main)
    {
        InitializeComponent();
        _main = main;
        _db = App.CurrentApp.Database;

        LoadHeader();
        LoadDashboardData();

        _sysTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _sysTimer.Tick += (_, _) => RefreshSystemAsync();
        _sysTimer.Start();
        RefreshSystemAsync();
    }

    private void LoadHeader()
    {
        var hour = DateTime.Now.Hour;
        GreetingText.Text = hour switch
        {
            < 12 => "Good morning",
            < 18 => "Good afternoon",
            _ => "Good evening"
        };
        DateHeaderText.Text = DateTime.Now.ToString("dddd, MMMM d", CultureInfo.InvariantCulture).ToUpperInvariant();
        WelcomeText.Text = _db.GetSetting("WelcomeMessage", "Your personal Windows control center — fast, private, and offline.");
    }

    private void LoadDashboardData()
    {
        // Active time today
        var today = DateTime.Today;
        var todaySec = _db.GetUsageSessions(today, today.AddDays(1)).Sum(s => s.DurationSeconds);
        var span = TimeSpan.FromSeconds(todaySec);
        HeroActiveTime.Text = span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes}m" : $"{span.Minutes}m";

        // Favorite Apps
        var favs = _db.GetApps().Where(a => a.IsFavorite).Take(10).ToList();
        FavoriteAppsPanel.Children.Clear();
        FavoriteAppsEmpty.Visibility = favs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var app in favs)
        {
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("AppCard"),
                Width = 178,
                Margin = new Thickness(0, 0, 10, 10),
                ToolTip = app.ExecutablePath
            };
            var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var iconHolder = BuildIconBadge(app.ExecutablePath, app.Name);
            var textStack = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            textStack.Children.Add(new TextBlock
            {
                Text = app.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 104
            });
            textStack.Children.Add(new TextBlock
            {
                Text = app.Category,
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted")
            });
            row.Children.Add(iconHolder);
            row.Children.Add(textStack);
            btn.Content = row;
            btn.Click += (_, _) =>
            {
                _db.MarkAppOpened(app.Id);
                Launcher.Open(app.ExecutablePath);
                LoadRecent();
            };
            FavoriteAppsPanel.Children.Add(btn);
        }

        // Pinned Projects
        var projects = _db.GetProjects().Where(p => p.IsPinned).Take(5).ToList();
        ProjectsPanel.Children.Clear();
        ProjectsEmpty.Visibility = projects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var proj in projects)
        {
            var btn = new System.Windows.Controls.Button { Style = (Style)FindResource("TextListButton"), Margin = new Thickness(0, 2, 0, 2) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = proj.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            left.Children.Add(new TextBlock { Text = proj.Category, FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
            var badge = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Background = (System.Windows.Media.Brush)FindResource(proj.Status == "Active" ? "Brush.SuccessSoft" : "Brush.AccentSoft")
            };
            badge.Child = new TextBlock
            {
                Text = proj.Status,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (System.Windows.Media.Brush)FindResource(proj.Status == "Active" ? "Brush.Success" : "Brush.Accent")
            };
            Grid.SetColumn(badge, 1);
            g.Children.Add(left);
            g.Children.Add(badge);
            btn.Content = g;
            btn.Click += (_, _) =>
            {
                _db.MarkProjectOpened(proj.Id);
                Launcher.OpenFolder(proj.FolderPath);
            };
            ProjectsPanel.Children.Add(btn);
        }

        LoadTasks();
        LoadRecent();
    }

    private void LoadTasks()
    {
        var pending = _db.GetTasks().Where(t => !t.IsCompleted).ToList();
        HeroTasksCount.Text = pending.Count.ToString();
        TasksPanel.Children.Clear();
        TasksEmpty.Visibility = pending.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var task in pending.Take(5))
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cb = new System.Windows.Controls.CheckBox
            {
                IsChecked = task.IsCompleted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            cb.Click += (_, _) =>
            {
                task.IsCompleted = cb.IsChecked == true;
                _db.UpdateTask(task);
                LoadTasks();
            };

            var title = new TextBlock
            {
                Text = task.Title,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text")
            };
            Grid.SetColumn(title, 1);

            var dotColor = task.Priority switch
            {
                "High" => "Brush.Danger",
                "Medium" => "Brush.Warning",
                _ => "Brush.Success"
            };
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 7,
                Height = 7,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Fill = (System.Windows.Media.Brush)FindResource(dotColor),
                ToolTip = $"{task.Priority} priority"
            };
            Grid.SetColumn(dot, 2);

            row.Children.Add(cb);
            row.Children.Add(title);
            row.Children.Add(dot);
            TasksPanel.Children.Add(row);
        }
    }

    private void LoadRecent()
    {
        var items = new List<RecentActivityItem>();
        foreach (var a in _db.GetApps().Where(x => x.LastOpened.HasValue))
            items.Add(new RecentActivityItem { Name = a.Name, Kind = "App", Path = a.ExecutablePath, LastOpened = a.LastOpened!.Value });
        foreach (var g in _db.GetGames().Where(x => x.LastOpened.HasValue))
            items.Add(new RecentActivityItem { Name = g.Name, Kind = "Game", Path = g.ExecutablePath, LastOpened = g.LastOpened!.Value });

        var recent = items.OrderByDescending(x => x.LastOpened).Take(6).ToList();
        RecentPanel.Children.Clear();
        RecentEmpty.Visibility = recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var item in recent)
        {
            var btn = new System.Windows.Controls.Button { Style = (Style)FindResource("TextListButton"), Margin = new Thickness(0, 1, 0, 1) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = BuildIconBadge(item.Path, item.Name, 30);
            var txt = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = item.Name, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            txt.Children.Add(new TextBlock { Text = item.Kind, FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
            Grid.SetColumn(txt, 1);

            var time = new TextBlock
            {
                Text = item.TimeAgo,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted")
            };
            Grid.SetColumn(time, 2);

            g.Children.Add(icon);
            g.Children.Add(txt);
            g.Children.Add(time);
            btn.Content = g;
            btn.Click += (_, _) => Launcher.Open(item.Path);
            RecentPanel.Children.Add(btn);
        }
    }

    private Border BuildIconBadge(string path, string name, int size = 36)
    {
        var border = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size >= 34 ? 8 : 7),
            Background = (System.Windows.Media.Brush)FindResource("Brush.AccentSoft")
        };
        var fallback = string.IsNullOrWhiteSpace(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
        border.Child = new TextBlock
        {
            Text = fallback,
            FontWeight = FontWeights.Bold,
            FontSize = size >= 34 ? 14 : 12,
            Foreground = (System.Windows.Media.Brush)FindResource("Brush.Accent"),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (!string.IsNullOrWhiteSpace(path))
        {
            Task.Run(() => IconHelper.GetIcon(path)).ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result != null)
                {
                    Dispatcher.InvokeAsync(() =>
                    {
                        border.Background = System.Windows.Media.Brushes.Transparent;
                        border.Child = new System.Windows.Controls.Image
                        {
                            Source = t.Result,
                            Width = size - 4,
                            Height = size - 4,
                            Stretch = Stretch.Uniform
                        };
                    });
                }
            });
        }
        return border;
    }

    private async void RefreshSystemAsync()
    {
        if (_isLoadingSys) return;
        _isLoadingSys = true;
        try
        {
            var snap = await Task.Run(() => App.CurrentApp.SystemMonitor.GetSnapshot());
            CpuValueText.Text = $"{snap.CpuPercent:0.0}%";
            CpuBar.Value = snap.CpuPercent;

            var usedRamGb = (snap.TotalRam - snap.AvailableRam) / 1024d / 1024d / 1024d;
            var totalRamGb = snap.TotalRam / 1024d / 1024d / 1024d;
            RamValueText.Text = $"{usedRamGb:0.0} / {totalRamGb:0.0} GB";
            RamBar.Value = snap.RamPercent;

            var sysDrive = snap.Drives.FirstOrDefault(d => d.Name.StartsWith("C", StringComparison.OrdinalIgnoreCase)) ?? snap.Drives.FirstOrDefault();
            if (sysDrive != null)
            {
                var freeGb = sysDrive.FreeBytes / 1024d / 1024d / 1024d;
                DiskValueText.Text = $"{freeGb:0.0} GB free";
                DiskBar.Value = sysDrive.UsedPercent;
            }
        }
        catch { }
        finally { _isLoadingSys = false; }
    }

    private void EditWelcomeMessage(object sender, MouseButtonEventArgs e)
    {
        var prompt = new PromptWindow("Customize welcome message", WelcomeText.Text) { Owner = Window.GetWindow(this) };
        if (prompt.ShowDialog() == true && !string.IsNullOrWhiteSpace(prompt.Response))
        {
            _db.SetSetting("WelcomeMessage", prompt.Response.Trim());
            WelcomeText.Text = prompt.Response.Trim();
        }
    }

    private void AddQuickTask(object sender, RoutedEventArgs e) => CreateQuickTask();
    private void QuickTaskBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { CreateQuickTask(); e.Handled = true; }
    }

    private void CreateQuickTask()
    {
        var title = QuickTaskBox.Text.Trim();
        if (string.IsNullOrEmpty(title)) return;
        _db.SaveTask(new TaskItem { Title = title, Priority = "Medium", Category = "Personal" });
        QuickTaskBox.Text = "";
        LoadTasks();
    }

    private void OpenDownloads(object s, RoutedEventArgs e) => Launcher.Open(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
    private void OpenDesktop(object s, RoutedEventArgs e) => Launcher.Open(Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
    private void OpenDocuments(object s, RoutedEventArgs e) => Launcher.Open(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
    private void OpenExplorer(object s, RoutedEventArgs e) => Launcher.Open("explorer.exe");
    private void OpenSettings(object s, RoutedEventArgs e) => Launcher.Open("ms-settings:");

    private void GoToApps(object s, RoutedEventArgs e) => _main.NavigateTo("Apps");
    private void GoToProjects(object s, RoutedEventArgs e) => _main.NavigateTo("Projects");
    private void GoToTasks(object s, RoutedEventArgs e) => _main.NavigateTo("Tasks");
    private void GoToSystem(object s, RoutedEventArgs e) => _main.NavigateTo("System");

    public void Dispose() => _sysTimer.Stop();
}
