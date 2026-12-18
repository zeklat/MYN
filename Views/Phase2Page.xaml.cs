using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MYN.Models;
using MYN.Services;

namespace MYN.Views;

public partial class Phase2Page : Page, IDisposable
{
    private readonly string _page;
    private readonly Database _db;
    private readonly DispatcherTimer _systemTimer;
    private readonly DispatcherTimer _analyticsTimer;
    private string _activeFilter = "All";
    private string _sortMode = "Date";
    private bool _loadingSystem;

    public Phase2Page(string page)
    {
        InitializeComponent();
        _page = page;
        _db = App.CurrentApp.Database;
        _systemTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _analyticsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };

        Configure();
        Refresh();
    }

    private void Configure()
    {
        TitleText.Text = _page;
        switch (_page)
        {
            case "Analytics":
                SubtitleText.Text = "Real local screen time and application usage statistics";
                PrimaryButton.Content = "Refresh";
                SecondaryButton.Visibility = Visibility.Collapsed;
                SearchRow.Visibility = Visibility.Collapsed;
                ListScroll.Visibility = Visibility.Collapsed;
                AnalyticsPanel.Visibility = Visibility.Visible;
                _analyticsTimer.Tick += (_, _) => RefreshAnalytics();
                _analyticsTimer.Start();
                break;

            case "Clipboard":
                SubtitleText.Text = "Local copied text history — completely offline and private";
                var clipOn = _db.GetSetting("ClipboardEnabled", "false") == "true";
                PrimaryButton.Content = clipOn ? "Pause" : "Enable";
                SecondaryButton.Content = "Clear unpinned";
                PrivacyBanner.Visibility = Visibility.Visible;
                break;

            case "Downloads":
                SubtitleText.Text = $"Monitoring: {App.CurrentApp.DownloadsMonitor.FolderPath}";
                PrimaryButton.Content = "Rescan";
                SecondaryButton.Content = "Change folder";
                SortButton.Visibility = Visibility.Visible;
                SortButton.Content = "Sort: Date";
                BuildFilterChips(new[] { "All", "Documents", "Images", "Videos", "Archives", "Installers", "Other" });
                App.CurrentApp.DownloadsMonitor.DownloadsChanged += OnDownloadsChanged;
                if (_db.GetDownloads(1).Count == 0)
                    App.CurrentApp.DownloadsMonitor.RefreshExisting();
                break;

            case "Startup":
                SubtitleText.Text = "Manage applications that launch automatically with Windows";
                PrimaryButton.Content = "Refresh";
                SecondaryButton.Visibility = Visibility.Collapsed;
                Task.Run(StartupManager.Scan).ContinueWith(t =>
                {
                    if (t.Status == TaskStatus.RanToCompletion)
                    {
                        _db.SaveStartupEntries(t.Result);
                        Dispatcher.InvokeAsync(Refresh);
                    }
                });
                break;

            case "System":
                SubtitleText.Text = "Live hardware and operating system status";
                PrimaryButton.Content = "Refresh";
                SecondaryButton.Visibility = Visibility.Collapsed;
                SearchRow.Visibility = Visibility.Collapsed;
                ListScroll.Visibility = Visibility.Collapsed;
                SystemPanel.Visibility = Visibility.Visible;
                _systemTimer.Tick += (_, _) => RefreshSystemAsync();
                _systemTimer.Start();
                break;
        }
    }

    private void OnDownloadsChanged()
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_page == "Downloads") Refresh();
        });
    }

    private void BuildFilterChips(string[] chips)
    {
        FilterPanel.Children.Clear();
        FilterPanel.Visibility = Visibility.Visible;
        foreach (var chip in chips)
        {
            var btn = new System.Windows.Controls.Button { Content = chip, Style = (Style)FindResource("ChipButton"), Tag = chip };
            UpdateChipVisual(btn, chip == _activeFilter);
            btn.Click += (_, _) =>
            {
                _activeFilter = chip;
                foreach (var child in FilterPanel.Children)
                    if (child is System.Windows.Controls.Button b)
                        UpdateChipVisual(b, b.Tag?.ToString() == _activeFilter);
                Refresh();
            };
            FilterPanel.Children.Add(btn);
        }
    }

    private void UpdateChipVisual(System.Windows.Controls.Button btn, bool active)
    {
        btn.Background = (System.Windows.Media.Brush)FindResource(active ? "Brush.AccentSoft" : "Brush.Card");
        btn.BorderBrush = (System.Windows.Media.Brush)FindResource(active ? "Brush.Accent" : "Brush.Border");
        btn.Foreground = (System.Windows.Media.Brush)FindResource(active ? "Brush.Accent" : "Brush.Muted");
    }

    private void Refresh()
    {
        if (_page == "Analytics") { RefreshAnalytics(); return; }
        if (_page == "System") { RefreshSystemAsync(); return; }

        ListHost.Children.Clear();
        var filter = SearchBox.Text?.Trim() ?? "";
        int count = _page switch
        {
            "Clipboard" => RenderClipboard(filter),
            "Downloads" => RenderDownloads(filter),
            "Startup" => RenderStartup(filter),
            _ => 0
        };

        EmptyPanel.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _page switch
        {
            "Clipboard" => _db.GetSetting("ClipboardEnabled", "false") == "true" ? "Clipboard history is empty" : "Clipboard monitoring is disabled",
            "Downloads" => "No downloads found",
            "Startup" => "No startup entries found",
            _ => "No items found"
        };
        EmptySubText.Text = _page switch
        {
            "Clipboard" => "Copy text or click Enable above to start capturing locally",
            "Downloads" => "New files in your Downloads folder appear automatically",
            _ => ""
        };
    }

    // ─── Clipboard ───────────────────────────────────────────────────────────────
    private int RenderClipboard(string filter)
    {
        var entries = _db.GetClipboardEntries(200)
            .Where(c => string.IsNullOrWhiteSpace(filter) || c.Text.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var c in entries)
        {
            var card = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var preview = c.Text.Replace("\r", " ").Replace("\n", " ");
            if (preview.Length > 180) preview = preview.Substring(0, 180) + "…";

            var info = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            info.Children.Add(new TextBlock { Text = preview, FontSize = 13, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"), TextWrapping = TextWrapping.Wrap });
            info.Children.Add(new TextBlock { Text = $"{(c.IsPinned ? "Pinned  •  " : "")}Copied {c.CopiedAt:MMM d, h:mm tt}", FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), Margin = new Thickness(0, 4, 0, 0) });

            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var copyBtn = new System.Windows.Controls.Button { Content = "Copy", Height = 28, Style = (Style)FindResource("PrimaryButton"), FontSize = 11.5 };
            copyBtn.Click += (_, _) => { try { System.Windows.Clipboard.SetText(c.Text); } catch { } };

            var pinBtn = new System.Windows.Controls.Button
            {
                Content = c.IsPinned ? "★" : "☆",
                Width = 28,
                Height = 28,
                Margin = new Thickness(5, 0, 0, 0),
                Style = (Style)FindResource("IconButton"),
                Foreground = (System.Windows.Media.Brush)FindResource(c.IsPinned ? "Brush.Warning" : "Brush.Muted")
            };
            pinBtn.Click += (_, _) => { _db.SetClipboardPinned(c.Id, !c.IsPinned); Refresh(); };

            var delBtn = new System.Windows.Controls.Button { Content = "Delete", Height = 28, Margin = new Thickness(5, 0, 0, 0), Style = (Style)FindResource("DangerButton"), FontSize = 11.5 };
            delBtn.Click += (_, _) => { _db.DeleteClipboardEntry(c.Id); Refresh(); };

            btns.Children.Add(copyBtn);
            btns.Children.Add(pinBtn);
            btns.Children.Add(delBtn);
            Grid.SetColumn(btns, 1);

            g.Children.Add(info);
            g.Children.Add(btns);
            card.Child = g;
            ListHost.Children.Add(card);
        }
        return entries.Count;
    }

    // ─── Downloads ───────────────────────────────────────────────────────────────
    private int RenderDownloads(string filter)
    {
        var items = _db.GetDownloads(500).AsEnumerable();
        if (_activeFilter != "All")
            items = items.Where(d => ClassifyFile(d.Name) == _activeFilter);
        if (!string.IsNullOrWhiteSpace(filter))
            items = items.Where(d => d.Name.Contains(filter, StringComparison.OrdinalIgnoreCase));

        items = _sortMode switch
        {
            "Name" => items.OrderBy(d => d.Name),
            "Size" => items.OrderByDescending(d => d.SizeBytes),
            _ => items.OrderByDescending(d => d.DateChanged)
        };

        var list = items.ToList();
        foreach (var d in list)
        {
            var card = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = CreateAsyncIcon(d.Path, 32);
            var info = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = d.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"), TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = $"{ClassifyFile(d.Name)}  •  {FormatSize(d.SizeBytes)}  •  {d.DateChanged:MMM d, h:mm tt}", FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
            Grid.SetColumn(info, 1);

            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var open = new System.Windows.Controls.Button { Content = "Open", Height = 28, Style = (Style)FindResource("PrimaryButton"), FontSize = 11.5 };
            open.Click += (_, _) => Launcher.Open(d.Path);
            var reveal = new System.Windows.Controls.Button { Content = "Show", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("SecondaryButton"), FontSize = 11.5 };
            reveal.Click += (_, _) => Launcher.RevealInExplorer(d.Path);

            btns.Children.Add(open);
            btns.Children.Add(reveal);
            Grid.SetColumn(btns, 2);

            g.Children.Add(icon);
            g.Children.Add(info);
            g.Children.Add(btns);
            card.Child = g;
            ListHost.Children.Add(card);
        }
        return list.Count;
    }

    private static string ClassifyFile(string name)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext is ".pdf" or ".doc" or ".docx" or ".txt" or ".xlsx" or ".pptx" or ".csv" or ".md") return "Documents";
        if (ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".svg" or ".bmp") return "Images";
        if (ext is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".mp3" or ".wav") return "Videos";
        if (ext is ".zip" or ".rar" or ".7z" or ".tar" or ".gz") return "Archives";
        if (ext is ".exe" or ".msi" or ".msix" or ".appx") return "Installers";
        return "Other";
    }

    // ─── Startup ─────────────────────────────────────────────────────────────────
    private int RenderStartup(string filter)
    {
        var items = _db.GetStartupEntries()
            .Where(s => string.IsNullOrWhiteSpace(filter) || s.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || s.Location.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var s in items)
        {
            var card = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            var top = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            top.Children.Add(new TextBlock { Text = s.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });

            var statusBadge = new Border
            {
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(7, 2, 7, 2),
                CornerRadius = new CornerRadius(5),
                Background = (System.Windows.Media.Brush)FindResource(s.Enabled ? "Brush.SuccessSoft" : "Brush.DangerSoft"),
                Child = new TextBlock
                {
                    Text = s.Enabled ? "Enabled" : "Disabled",
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (System.Windows.Media.Brush)FindResource(s.Enabled ? "Brush.Success" : "Brush.Danger")
                }
            };
            top.Children.Add(statusBadge);

            if (s.IsReadOnly)
            {
                top.Children.Add(new Border
                {
                    Margin = new Thickness(6, 0, 0, 0),
                    Padding = new Thickness(6, 2, 6, 2),
                    CornerRadius = new CornerRadius(5),
                    Background = (System.Windows.Media.Brush)FindResource("Brush.Track"),
                    Child = new TextBlock { Text = "Read-only", FontSize = 10.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") }
                });
            }

            info.Children.Add(top);
            info.Children.Add(new TextBlock { Text = $"{s.Location}  •  {s.Command}", FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });

            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!s.IsReadOnly)
            {
                var toggle = new System.Windows.Controls.Button
                {
                    Content = s.Enabled ? "Disable" : "Enable",
                    Height = 28,
                    Style = (Style)FindResource(s.Enabled ? "SecondaryButton" : "PrimaryButton"),
                    FontSize = 11.5
                };
                toggle.Click += (_, _) =>
                {
                    if (StartupManager.SetEnabled(s, !s.Enabled))
                    {
                        var fresh = StartupManager.Scan();
                        _db.SaveStartupEntries(fresh);
                        Refresh();
                    }
                    else
                    {
                        System.Windows.MessageBox.Show("MYN could not change this startup entry. It may require administrator permissions.", "MYN");
                    }
                };
                btns.Children.Add(toggle);
            }

            var loc = new System.Windows.Controls.Button { Content = "Location", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("SecondaryButton"), FontSize = 11.5 };
            loc.Click += (_, _) =>
            {
                var clean = s.Command.Trim('"').Split(new[] { " /", " -" }, StringSplitOptions.None)[0].Trim('"');
                Launcher.RevealInExplorer(clean);
            };
            btns.Children.Add(loc);

            Grid.SetColumn(btns, 1);
            g.Children.Add(info);
            g.Children.Add(btns);
            card.Child = g;
            ListHost.Children.Add(card);
        }
        return items.Count;
    }

    // ─── Analytics ───────────────────────────────────────────────────────────────
    private void RefreshAnalytics()
    {
        var today = DateTime.Today;
        var sessions = _db.GetUsageSessions(today.AddDays(-29), today.AddDays(1), 5000);
        var todaySessions = sessions.Where(s => s.StartTime.Date == today).ToList();
        var totalToday = todaySessions.Sum(s => s.DurationSeconds);
        var appsToday = todaySessions.GroupBy(s => s.AppName).OrderByDescending(g => g.Sum(x => x.DurationSeconds)).ToList();

        StatGrid.Children.Clear();
        AddStatCard("ACTIVE TODAY", FormatDuration(totalToday), "Brush.Accent");
        AddStatCard("APPS USED TODAY", appsToday.Count.ToString(), "Brush.Text");
        AddStatCard("TOP APP", appsToday.FirstOrDefault()?.Key ?? "None", "Brush.Text");
        var avg = sessions.Count > 0 ? (int)Math.Round(sessions.Sum(s => s.DurationSeconds) / 30.0) : 0;
        AddStatCard("30-DAY DAILY AVG", FormatDuration(avg), "Brush.Text");

        // 7-day vertical bar chart
        BarChartGrid.ColumnDefinitions.Clear();
        BarChartGrid.Children.Clear();
        var days = Enumerable.Range(0, 7).Select(i => today.AddDays(-(6 - i))).ToList();
        var dayTotals = days.Select(d => sessions.Where(s => s.StartTime.Date == d).Sum(s => s.DurationSeconds)).ToList();
        var maxSec = Math.Max(60, dayTotals.Max());

        for (int i = 0; i < 7; i++)
        {
            BarChartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var col = new Grid { Margin = new Thickness(4, 0, 4, 0) };
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var pct = dayTotals[i] / (double)maxSec;
            var barHeight = Math.Max(4, pct * 112);

            var barStack = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
            barStack.Children.Add(new TextBlock
            {
                Text = dayTotals[i] > 0 ? FormatShortDuration(dayTotals[i]) : "0m",
                FontSize = 10,
                Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            });
            barStack.Children.Add(new Border
            {
                Width = 28,
                Height = barHeight,
                CornerRadius = new CornerRadius(5, 5, 2, 2),
                Background = (System.Windows.Media.Brush)FindResource(i == 6 ? "Brush.Accent" : "Brush.AccentSoft")
            });
            col.Children.Add(barStack);

            var label = new TextBlock
            {
                Text = days[i].ToString("ddd"),
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource(i == 6 ? "Brush.Text" : "Brush.Muted"),
                FontWeight = i == 6 ? FontWeights.SemiBold : FontWeights.Normal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            };
            Grid.SetRow(label, 1);
            col.Children.Add(label);

            Grid.SetColumn(col, i);
            BarChartGrid.Children.Add(col);
        }

        // Category breakdown
        CategoryBreakdownPanel.Children.Clear();
        var byCat = sessions.GroupBy(s => s.Category).Select(g => new { Cat = g.Key, Sec = g.Sum(x => x.DurationSeconds) }).OrderByDescending(x => x.Sec).Take(6).ToList();
        var totalAll = Math.Max(1, byCat.Sum(x => x.Sec));
        if (byCat.Count == 0)
        {
            CategoryBreakdownPanel.Children.Add(new TextBlock { Text = "No tracking data recorded yet. Keep MYN running in the background to collect real usage stats.", Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), FontSize = 12, TextWrapping = TextWrapping.Wrap });
        }
        foreach (var item in byCat)
        {
            AddProgressRow(CategoryBreakdownPanel, item.Cat, FormatDuration(item.Sec), item.Sec * 100.0 / totalAll);
        }

        // Top Apps
        TopAppsPanel.Children.Clear();
        var maxApp = Math.Max(1, appsToday.FirstOrDefault()?.Sum(x => x.DurationSeconds) ?? 1);
        if (appsToday.Count == 0)
        {
            TopAppsPanel.Children.Add(new TextBlock { Text = "No applications tracked today yet.", Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), FontSize = 12 });
        }
        foreach (var grp in appsToday.Take(8))
        {
            var sec = grp.Sum(x => x.DurationSeconds);
            AddProgressRow(TopAppsPanel, grp.Key, FormatDuration(sec), sec * 100.0 / maxApp);
        }
    }

    private void AddStatCard(string label, string value, string valueBrushKey)
    {
        var b = new Border
        {
            Margin = new Thickness(0, 0, 10, 0),
            Padding = new Thickness(16, 14, 16, 14),
            CornerRadius = new CornerRadius(11),
            Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
            BorderThickness = new Thickness(1)
        };
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
        p.Children.Add(new TextBlock { Text = value, FontSize = 19, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 5, 0, 0), Foreground = (System.Windows.Media.Brush)FindResource(valueBrushKey), TextTrimming = TextTrimming.CharacterEllipsis });
        b.Child = p;
        StatGrid.Children.Add(b);
    }

    private void AddProgressRow(StackPanel host, string left, string right, double pct)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        g.Children.Add(new TextBlock { Text = left, FontSize = 12.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
        g.Children.Add(new TextBlock { Text = right, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
        host.Children.Add(g);
        host.Children.Add(new System.Windows.Controls.ProgressBar { Style = (Style)FindResource("ModernProgressBar"), Maximum = 100, Value = Math.Clamp(pct, 0, 100), Margin = new Thickness(0, 0, 0, 10) });
    }

    // ─── System Monitor ──────────────────────────────────────────────────────────
    private async void RefreshSystemAsync()
    {
        if (_loadingSystem) return;
        _loadingSystem = true;
        try
        {
            var s = await Task.Run(() => App.CurrentApp.SystemMonitor.GetSnapshot());
            SystemContent.Children.Clear();

            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var cpuCard = BuildMetricCard("CPU", $"{s.CpuPercent:0.0}%", s.CpuName, $"{s.Logical} logical processors", s.CpuPercent);
            var usedRam = s.TotalRam - s.AvailableRam;
            var ramCard = BuildMetricCard("Memory", $"{s.RamPercent:0.0}%",
                $"{FormatBytes(usedRam)} used of {FormatBytes(s.TotalRam)}",
                $"{FormatBytes(s.AvailableRam)} available", s.RamPercent);

            Grid.SetColumn(cpuCard, 0);
            Grid.SetColumn(ramCard, 2);
            topGrid.Children.Add(cpuCard);
            topGrid.Children.Add(ramCard);
            SystemContent.Children.Add(topGrid);

            // Storage Card
            var storageCard = new Border
            {
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(18),
                CornerRadius = new CornerRadius(11),
                Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
                BorderThickness = new Thickness(1)
            };
            var storageStack = new StackPanel();
            storageStack.Children.Add(new TextBlock { Text = "Storage Drives", Style = (Style)FindResource("CardTitle"), Margin = new Thickness(0, 0, 0, 12) });
            foreach (var d in s.Drives)
            {
                AddProgressRow(storageStack, $"{d.Name}  ({d.Label})",
                    $"{FormatBytes(d.FreeBytes)} free / {FormatBytes(d.TotalBytes)}  ({d.UsedPercent:0.0}%)",
                    d.UsedPercent);
            }
            storageCard.Child = storageStack;
            SystemContent.Children.Add(storageCard);

            // GPU & System Info
            var infoCard = new Border
            {
                Padding = new Thickness(18),
                CornerRadius = new CornerRadius(11),
                Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
                BorderThickness = new Thickness(1)
            };
            var infoStack = new StackPanel();
            infoStack.Children.Add(new TextBlock { Text = "System & GPU", Style = (Style)FindResource("CardTitle"), Margin = new Thickness(0, 0, 0, 10) });
            AddKeyVal(infoStack, "Graphics (GPU)", s.GpuName);
            AddKeyVal(infoStack, "Operating System", s.WindowsVersion);
            AddKeyVal(infoStack, "Computer Name", s.ComputerName);
            AddKeyVal(infoStack, "System Uptime", $"{s.Uptime.Days}d {s.Uptime.Hours}h {s.Uptime.Minutes}m");
            infoCard.Child = infoStack;
            SystemContent.Children.Add(infoCard);
        }
        catch { }
        finally { _loadingSystem = false; }
    }

    private Border BuildMetricCard(string title, string bigValue, string sub1, string sub2, double pct)
    {
        var b = new Border
        {
            Padding = new Thickness(18),
            CornerRadius = new CornerRadius(11),
            Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
            BorderThickness = new Thickness(1)
        };
        var s = new StackPanel();
        var head = new Grid();
        head.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("CardTitle") });
        head.Children.Add(new TextBlock { Text = bigValue, FontSize = 22, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Accent") });
        s.Children.Add(head);
        s.Children.Add(new System.Windows.Controls.ProgressBar { Style = (Style)FindResource("ModernProgressBar"), Maximum = 100, Value = Math.Clamp(pct, 0, 100), Margin = new Thickness(0, 10, 0, 10) });
        s.Children.Add(new TextBlock { Text = sub1, FontSize = 12, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"), TextTrimming = TextTrimming.CharacterEllipsis });
        s.Children.Add(new TextBlock { Text = sub2, FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), Margin = new Thickness(0, 2, 0, 0) });
        b.Child = s;
        return b;
    }

    private void AddKeyVal(StackPanel host, string k, string v)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(new TextBlock { Text = k, FontSize = 12.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
        var val = new TextBlock { Text = v, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"), TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(val, 1);
        g.Children.Add(val);
        host.Children.Add(g);
    }

    // ─── Actions ─────────────────────────────────────────────────────────────────
    private void PrimaryAction(object sender, RoutedEventArgs e)
    {
        switch (_page)
        {
            case "Clipboard":
                var enabled = _db.GetSetting("ClipboardEnabled", "false") == "true";
                var next = !enabled;
                _db.SetSetting("ClipboardEnabled", next ? "true" : "false");
                App.CurrentApp.ClipboardMonitor.SetPaused(!next);
                PrimaryButton.Content = next ? "Pause" : "Enable";
                Refresh();
                break;
            case "Downloads":
                App.CurrentApp.DownloadsMonitor.RefreshExisting();
                Refresh();
                break;
            case "Startup":
                _db.SaveStartupEntries(StartupManager.Scan());
                Refresh();
                break;
            case "Analytics":
                RefreshAnalytics();
                break;
            case "System":
                RefreshSystemAsync();
                break;
        }
    }

    private void SecondaryAction(object sender, RoutedEventArgs e)
    {
        if (_page == "Clipboard")
        {
            if (System.Windows.MessageBox.Show("Clear all unpinned clipboard history?", "MYN", System.Windows.MessageBoxButton.YesNo) == System.Windows.MessageBoxResult.Yes)
            {
                _db.ClearClipboard();
                Refresh();
            }
        }
        else if (_page == "Downloads")
        {
            using var fbd = new System.Windows.Forms.FolderBrowserDialog { Description = "Select Downloads folder to monitor" };
            if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && Directory.Exists(fbd.SelectedPath))
            {
                App.CurrentApp.DownloadsMonitor.ChangeFolder(fbd.SelectedPath);
                SubtitleText.Text = $"Monitoring: {App.CurrentApp.DownloadsMonitor.FolderPath}";
                Refresh();
            }
        }
    }

    private void CycleSort(object sender, RoutedEventArgs e)
    {
        var modes = new[] { "Date", "Name", "Size" };
        _sortMode = modes[(Array.IndexOf(modes, _sortMode) + 1) % modes.Length];
        SortButton.Content = $"Sort: {_sortMode}";
        Refresh();
    }

    private void SearchChanged(object sender, TextChangedEventArgs e) => Refresh();

    private Border CreateRowCard() => new()
    {
        Margin = new Thickness(0, 0, 0, 6),
        Padding = new Thickness(14, 10, 14, 10),
        CornerRadius = new CornerRadius(10),
        Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
        BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
        BorderThickness = new Thickness(1)
    };

    private Border CreateAsyncIcon(string path, int size)
    {
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(7), Background = (System.Windows.Media.Brush)FindResource("Brush.AccentSoft") };
        Task.Run(() => IconHelper.GetIcon(path)).ContinueWith(t =>
        {
            if (t.Status == TaskStatus.RanToCompletion && t.Result != null)
            {
                Dispatcher.InvokeAsync(() =>
                {
                    b.Background = System.Windows.Media.Brushes.Transparent;
                    b.Child = new System.Windows.Controls.Image { Source = t.Result, Width = size - 2, Height = size - 2, Stretch = Stretch.Uniform };
                });
            }
        });
        return b;
    }

    private static string FormatDuration(int seconds)
    {
        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes}m" : $"{span.Minutes}m {span.Seconds}s";
    }

    private static string FormatShortDuration(int seconds)
    {
        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}h" : $"{span.Minutes}m";
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1048576) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1073741824) return $"{bytes / 1048576.0:F1} MB";
        return $"{bytes / 1073741824.0:F2} GB";
    }

    private static string FormatBytes(ulong bytes) => $"{bytes / 1024d / 1024d / 1024d:F1} GB";

    public void Dispose()
    {
        _systemTimer.Stop();
        _analyticsTimer.Stop();
        if (_page == "Downloads")
            App.CurrentApp.DownloadsMonitor.DownloadsChanged -= OnDownloadsChanged;
    }
}
