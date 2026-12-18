using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MYN.Models;
using MYN.Services;

namespace MYN.Views;

public partial class FeaturePage : Page
{
    private readonly Database _db;
    private readonly string _feature;
    private string _activeFilter = "All";
    private string _sortMode = "Name";
    private bool _gridMode = true;
    private bool _isScanning;

    private NoteItem? _selectedNote;
    private CollectionItem? _selectedCollection;

    public FeaturePage(string feature)
    {
        InitializeComponent();
        _db = App.CurrentApp.Database;
        _feature = feature;
        ConfigureHeader();
        _ = InitialLoadAsync();
    }

    private void ConfigureHeader()
    {
        TitleText.Text = _feature == "Search" ? "Search MYN" : _feature;
        SubtitleText.Text = _feature switch
        {
            "Apps" => "Installed Windows applications and custom shortcuts",
            "Games" => "Your personal PC games library",
            "Projects" => "Development, design, and personal project workspaces",
            "Tasks" => "Fast personal task manager with priorities",
            "Notes" => "Private local notes with instant editing",
            "Collections" => "Group apps, games, projects, and folders together",
            "Files" => "Quick access to your important folders",
            "Search" => "Search across apps, games, projects, tasks, notes, and folders",
            _ => "Manage your MYN workspace"
        };

        PrimaryButton.Content = _feature switch
        {
            "Apps" => "+ Add App",
            "Games" => "+ Add Game",
            "Projects" => "+ New Project",
            "Tasks" => "+ New Task",
            "Notes" => "+ New Note",
            "Collections" => "+ New Collection",
            "Files" => "+ Add Folder",
            "Search" => "Clear",
            _ => "Add"
        };

        if (_feature == "Apps")
        {
            ExtraButton.Content = "Rescan PC";
            ExtraButton.Visibility = Visibility.Visible;
            SortButton.Visibility = Visibility.Visible;
            SortButton.Content = "Sort: Name";
            ViewToggleButton.Visibility = Visibility.Visible;
            ViewToggleButton.Content = "List view";
            BuildFilterChips(AppDiscovery.Categories);
        }
        else if (_feature == "Games")
        {
            ExtraButton.Content = "Scan games";
            ExtraButton.Visibility = Visibility.Visible;
            BuildFilterChips(new[] { "All", "Favorites", "PC", "Steam", "FPS", "RPG", "Action", "Battle Royale", "Survival", "Strategy", "Racing", "Sports", "Indie", "Launcher" });
        }
        else if (_feature == "Files")
        {
            ExtraButton.Content = "Detect folders";
            ExtraButton.Visibility = Visibility.Visible;
        }
        else if (_feature == "Projects")
        {
            BuildFilterChips(new[] { "All", "Active", "Paused", "Completed", "Archived" });
        }
        else if (_feature == "Tasks")
        {
            BuildFilterChips(new[] { "All", "Pending", "Completed", "High", "Medium", "Low" });
        }
        else if (_feature is "Notes" or "Collections")
        {
            StandardContainer.Visibility = Visibility.Collapsed;
            SplitContainer.Visibility = Visibility.Visible;
        }
    }

    private void BuildFilterChips(string[] chips)
    {
        FilterPanel.Children.Clear();
        FilterPanel.Visibility = Visibility.Visible;
        foreach (var chip in chips)
        {
            var btn = new System.Windows.Controls.Button
            {
                Content = chip,
                Style = (Style)FindResource("ChipButton"),
                Tag = chip
            };
            UpdateChipVisual(btn, chip == _activeFilter);
            btn.Click += (_, _) =>
            {
                _activeFilter = chip;
                foreach (var child in FilterPanel.Children)
                {
                    if (child is System.Windows.Controls.Button b)
                        UpdateChipVisual(b, b.Tag?.ToString() == _activeFilter);
                }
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

    private async Task InitialLoadAsync()
    {
        if (_feature == "Apps" && _db.GetApps(includeHidden: true).Count == 0)
        {
            await RescanAppsAsync();
            return;
        }
        if (_feature == "Games" && _db.GetGames().Count == 0)
        {
            await RescanGamesAsync();
            return;
        }
        Refresh();
    }

    private async Task RescanAppsAsync()
    {
        if (_isScanning) return;
        _isScanning = true;
        ExtraButton.IsEnabled = false;
        ShowLoading("Scanning installed Windows applications...");
        try
        {
            var found = await Task.Run(AppDiscovery.Scan);
            await Task.Run(() => _db.SaveAppsBulk(found));
            SubtitleText.Text = $"Scanned PC — {found.Count} apps detected ({_db.GetApps().Count} in library)";
        }
        catch (Exception ex)
        {
            SubtitleText.Text = $"Scan error: {ex.Message}";
        }
        finally
        {
            _isScanning = false;
            ExtraButton.IsEnabled = true;
            HideLoading();
        }
        Refresh();
    }

    private async Task RescanGamesAsync()
    {
        if (_isScanning) return;
        _isScanning = true;
        ExtraButton.IsEnabled = false;
        ShowLoading("Scanning installed games...");
        try
        {
            var found = await Task.Run(GameDiscovery.Scan);
            await Task.Run(() => _db.SaveGamesBulk(found));
            SubtitleText.Text = $"Scanned PC — {found.Count} games detected ({_db.GetGames().Count} in library)";
        }
        catch (Exception ex)
        {
            SubtitleText.Text = $"Scan error: {ex.Message}";
        }
        finally
        {
            _isScanning = false;
            ExtraButton.IsEnabled = true;
            HideLoading();
        }
        Refresh();
    }

    private void ShowLoading(string message)
    {
        LoadingText.Text = message;
        LoadingPanel.Visibility = Visibility.Visible;
        EmptyPanel.Visibility = Visibility.Collapsed;
        var anim = new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(1))
        {
            RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
        };
        SpinnerRotate.BeginAnimation(RotateTransform.AngleProperty, anim);
    }

    private void HideLoading()
    {
        SpinnerRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        LoadingPanel.Visibility = Visibility.Collapsed;
    }

    private void Refresh()
    {
        if (_feature is "Notes" or "Collections")
        {
            RefreshSplit();
            return;
        }

        ListHost.Children.Clear();
        GridHost.Children.Clear();
        var filter = SearchBox?.Text?.Trim() ?? "";
        int count = 0;

        switch (_feature)
        {
            case "Apps":
                count = RenderApps(filter);
                break;
            case "Games":
                count = RenderGames(filter);
                break;
            case "Projects":
                count = RenderProjects(filter);
                break;
            case "Tasks":
                count = RenderTasks(filter);
                break;
            case "Files":
                count = RenderFiles(filter);
                break;
            case "Search":
                count = RenderSearch(filter);
                break;
        }

        EmptyPanel.Visibility = count == 0 && !_isScanning ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _feature == "Search" && string.IsNullOrWhiteSpace(filter)
            ? "Type to search MYN"
            : $"No {_feature.ToLowerInvariant()} found";
        EmptySubText.Text = _feature == "Search" && string.IsNullOrWhiteSpace(filter)
            ? "Find any app, game, project, task, note, or folder shortcut"
            : "Try adjusting your search or filter";
    }

    // ─── Apps ────────────────────────────────────────────────────────────────────
    private int RenderApps(string filter)
    {
        var apps = _db.GetApps().AsEnumerable();
        if (_activeFilter != "All")
            apps = apps.Where(a => a.Category.Equals(_activeFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter))
            apps = apps.Where(a => a.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || a.Category.Contains(filter, StringComparison.OrdinalIgnoreCase));

        apps = _sortMode switch
        {
            "Category" => apps.OrderBy(a => a.Category).ThenBy(a => a.Name),
            "Recent" => apps.OrderByDescending(a => a.LastOpened ?? DateTime.MinValue).ThenBy(a => a.Name),
            _ => apps.OrderByDescending(a => a.IsFavorite).ThenBy(a => a.Name)
        };

        var list = apps.ToList();
        ListHost.Visibility = _gridMode ? Visibility.Collapsed : Visibility.Visible;
        GridHost.Visibility = _gridMode ? Visibility.Visible : Visibility.Collapsed;

        foreach (var app in list)
        {
            if (_gridMode) GridHost.Children.Add(BuildAppGridCard(app));
            else ListHost.Children.Add(BuildAppListRow(app));
        }
        return list.Count;
    }

    private Border BuildAppGridCard(AppItem app)
    {
        var card = new Border
        {
            Width = 212,
            Margin = new Thickness(0, 0, 10, 10),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(11),
            Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
            BorderThickness = new Thickness(1)
        };

        var stack = new StackPanel();
        var top = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = CreateAsyncIcon(app.ExecutablePath, app.Name, 36);
        var info = new StackPanel { Margin = new Thickness(10, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock
        {
            Text = app.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        info.Children.Add(new TextBlock
        {
            Text = app.Category,
            FontSize = 11,
            Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted")
        });
        Grid.SetColumn(info, 1);

        var starBtn = new System.Windows.Controls.Button
        {
            Content = app.IsFavorite ? "★" : "☆",
            FontSize = 15,
            Width = 28,
            Height = 28,
            Style = (Style)FindResource("IconButton"),
            Foreground = (System.Windows.Media.Brush)FindResource(app.IsFavorite ? "Brush.Warning" : "Brush.Muted"),
            ToolTip = app.IsFavorite ? "Remove from Favorites" : "Pin to Favorites"
        };
        starBtn.Click += (_, _) =>
        {
            app.IsFavorite = !app.IsFavorite;
            _db.UpdateApp(app);
            Refresh();
        };
        Grid.SetColumn(starBtn, 2);

        top.Children.Add(icon);
        top.Children.Add(info);
        top.Children.Add(starBtn);

        var actions = new Grid();
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var launchBtn = new System.Windows.Controls.Button
        {
            Content = "Launch",
            Height = 28,
            Style = (Style)FindResource("PrimaryButton"),
            FontSize = 11.5
        };
        launchBtn.Click += (_, _) => { _db.MarkAppOpened(app.Id); Launcher.Open(app.ExecutablePath); };

        var locBtn = new System.Windows.Controls.Button
        {
            Content = "Folder",
            Height = 28,
            Margin = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(7, 0, 7, 0),
            Style = (Style)FindResource("SecondaryButton"),
            FontSize = 11,
            ToolTip = "Open file location in Explorer"
        };
        locBtn.Click += (_, _) => Launcher.RevealInExplorer(app.ExecutablePath);
        Grid.SetColumn(locBtn, 1);

        var hideBtn = new System.Windows.Controls.Button
        {
            Content = app.IsManual ? "✕" : "—",
            Width = 28,
            Height = 28,
            Margin = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(0),
            Style = (Style)FindResource("SecondaryButton"),
            FontSize = 11,
            ToolTip = app.IsManual ? "Delete manual app" : "Hide app from list"
        };
        hideBtn.Click += (_, _) =>
        {
            if (app.IsManual) _db.DeleteApp(app.Id);
            else { app.IsHidden = true; _db.UpdateApp(app); }
            Refresh();
        };
        Grid.SetColumn(hideBtn, 2);

        actions.Children.Add(launchBtn);
        actions.Children.Add(locBtn);
        actions.Children.Add(hideBtn);

        stack.Children.Add(top);
        stack.Children.Add(actions);
        card.Child = stack;
        return card;
    }

    private Border BuildAppListRow(AppItem app)
    {
        var row = CreateRowCard();
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = CreateAsyncIcon(app.ExecutablePath, app.Name, 32);
        var info = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(new TextBlock { Text = app.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
        var sub = app.LastOpened.HasValue ? $"{app.Category}  •  Last opened {app.LastOpened:MMM d, h:mm tt}" : app.Category;
        info.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
        Grid.SetColumn(info, 1);

        var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var star = new System.Windows.Controls.Button
        {
            Content = app.IsFavorite ? "★" : "☆",
            Width = 30,
            Height = 30,
            Style = (Style)FindResource("IconButton"),
            Foreground = (System.Windows.Media.Brush)FindResource(app.IsFavorite ? "Brush.Warning" : "Brush.Muted")
        };
        star.Click += (_, _) => { app.IsFavorite = !app.IsFavorite; _db.UpdateApp(app); Refresh(); };

        var loc = new System.Windows.Controls.Button
        {
            Content = "Open location",
            Height = 30,
            Margin = new Thickness(6, 0, 0, 0),
            Style = (Style)FindResource("SecondaryButton"),
            FontSize = 11.5
        };
        loc.Click += (_, _) => Launcher.RevealInExplorer(app.ExecutablePath);

        var launch = new System.Windows.Controls.Button
        {
            Content = "Launch",
            Height = 30,
            Margin = new Thickness(6, 0, 0, 0),
            Style = (Style)FindResource("PrimaryButton"),
            FontSize = 12
        };
        launch.Click += (_, _) => { _db.MarkAppOpened(app.Id); Launcher.Open(app.ExecutablePath); };

        btns.Children.Add(star);
        btns.Children.Add(loc);
        btns.Children.Add(launch);
        Grid.SetColumn(btns, 2);

        g.Children.Add(icon);
        g.Children.Add(info);
        g.Children.Add(btns);
        row.Child = g;
        return row;
    }

    private void CycleAppCategory(AppItem app)
    {
        var cats = AppDiscovery.Categories.Skip(1).ToArray();
        var idx = Array.IndexOf(cats, app.Category);
        app.Category = cats[(idx + 1) % cats.Length];
        _db.UpdateApp(app);
        Refresh();
    }

    // ─── Games ───────────────────────────────────────────────────────────────────
    private int RenderGames(string filter)
    {
        ListHost.Visibility = Visibility.Visible;
        GridHost.Visibility = Visibility.Collapsed;
        var games = _db.GetGames().AsEnumerable();
        if (_activeFilter == "Favorites") games = games.Where(g => g.IsFavorite);
        else if (_activeFilter != "All") games = games.Where(g => g.Category.Equals(_activeFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter))
            games = games.Where(g => g.Name.Contains(filter, StringComparison.OrdinalIgnoreCase));

        var list = games.ToList();
        foreach (var game in list)
        {
            var row = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = CreateAsyncIcon(game.ExecutablePath, game.Name, 36);
            var info = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = game.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            var desc = string.IsNullOrWhiteSpace(game.Description) ? game.Category : $"{game.Category}  •  {game.Description}";
            info.Children.Add(new TextBlock { Text = desc, FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
            Grid.SetColumn(info, 1);

            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var fav = new System.Windows.Controls.Button { Content = game.IsFavorite ? "★" : "☆", Width = 30, Height = 30, Style = (Style)FindResource("IconButton"), Foreground = (System.Windows.Media.Brush)FindResource(game.IsFavorite ? "Brush.Warning" : "Brush.Muted") };
            fav.Click += (_, _) => { game.IsFavorite = !game.IsFavorite; _db.UpdateGame(game); Refresh(); };

            var loc = new System.Windows.Controls.Button { Content = "Open location", Height = 30, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("SecondaryButton"), FontSize = 11.5 };
            loc.Click += (_, _) => Launcher.RevealInExplorer(game.ExecutablePath);

            var play = new System.Windows.Controls.Button { Content = "Play", Height = 30, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("PrimaryButton"), FontSize = 12 };
            play.Click += (_, _) => { _db.MarkGameOpened(game.Id); Launcher.Open(game.ExecutablePath); };

            var del = new System.Windows.Controls.Button { Content = "Delete", Height = 30, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("DangerButton"), FontSize = 12 };
            del.Click += (_, _) => { _db.DeleteGame(game.Id); Refresh(); };

            btns.Children.Add(fav);
            btns.Children.Add(loc);
            btns.Children.Add(play);
            btns.Children.Add(del);
            Grid.SetColumn(btns, 2);

            g.Children.Add(icon);
            g.Children.Add(info);
            g.Children.Add(btns);
            row.Child = g;
            ListHost.Children.Add(row);
        }
        return list.Count;
    }

    // ─── Projects ────────────────────────────────────────────────────────────────
    private int RenderProjects(string filter)
    {
        ListHost.Visibility = Visibility.Visible;
        GridHost.Visibility = Visibility.Collapsed;
        var projects = _db.GetProjects().AsEnumerable();
        if (_activeFilter != "All") projects = projects.Where(p => p.Status.Equals(_activeFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter))
            projects = projects.Where(p => p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || p.Category.Contains(filter, StringComparison.OrdinalIgnoreCase));

        var list = projects.ToList();
        foreach (var p in list)
        {
            var row = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            var titleRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock { Text = p.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            var statusBadge = new Border
            {
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(7, 2, 7, 2),
                CornerRadius = new CornerRadius(5),
                Background = (System.Windows.Media.Brush)FindResource(p.Status == "Active" ? "Brush.SuccessSoft" : "Brush.AccentSoft")
            };
            statusBadge.Child = new TextBlock
            {
                Text = p.Status,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (System.Windows.Media.Brush)FindResource(p.Status == "Active" ? "Brush.Success" : "Brush.Accent")
            };
            titleRow.Children.Add(statusBadge);
            info.Children.Add(titleRow);
            info.Children.Add(new TextBlock { Text = $"{p.Category}  •  {p.FolderPath}", FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });

            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var pin = new System.Windows.Controls.Button { Content = p.IsPinned ? "★" : "☆", Width = 30, Height = 30, Style = (Style)FindResource("IconButton"), Foreground = (System.Windows.Media.Brush)FindResource(p.IsPinned ? "Brush.Warning" : "Brush.Muted"), ToolTip = "Pin to Home" };
            pin.Click += (_, _) => { p.IsPinned = !p.IsPinned; _db.UpdateProject(p); Refresh(); };

            var open = new System.Windows.Controls.Button { Content = "Open folder", Height = 30, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("PrimaryButton"), FontSize = 12 };
            open.Click += (_, _) => { _db.MarkProjectOpened(p.Id); Launcher.OpenFolder(p.FolderPath); };

            var statusBtn = new System.Windows.Controls.Button { Content = "Status", Height = 30, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("SecondaryButton"), FontSize = 12 };
            statusBtn.Click += (_, _) =>
            {
                var statuses = new[] { "Active", "Paused", "Completed", "Archived" };
                p.Status = statuses[(Array.IndexOf(statuses, p.Status) + 1) % statuses.Length];
                _db.UpdateProject(p);
                Refresh();
            };

            var del = new System.Windows.Controls.Button { Content = "Delete", Height = 30, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("DangerButton"), FontSize = 12 };
            del.Click += (_, _) => { _db.DeleteProject(p.Id); Refresh(); };

            btns.Children.Add(pin);
            btns.Children.Add(open);
            btns.Children.Add(statusBtn);
            btns.Children.Add(del);
            Grid.SetColumn(btns, 1);

            g.Children.Add(info);
            g.Children.Add(btns);
            row.Child = g;
            ListHost.Children.Add(row);
        }
        return list.Count;
    }

    // ─── Tasks ───────────────────────────────────────────────────────────────────
    private int RenderTasks(string filter)
    {
        ListHost.Visibility = Visibility.Visible;
        GridHost.Visibility = Visibility.Collapsed;
        var tasks = _db.GetTasks().AsEnumerable();
        tasks = _activeFilter switch
        {
            "Pending" => tasks.Where(t => !t.IsCompleted),
            "Completed" => tasks.Where(t => t.IsCompleted),
            "High" or "Medium" or "Low" => tasks.Where(t => t.Priority.Equals(_activeFilter, StringComparison.OrdinalIgnoreCase)),
            _ => tasks
        };
        if (!string.IsNullOrWhiteSpace(filter))
            tasks = tasks.Where(t => t.Title.Contains(filter, StringComparison.OrdinalIgnoreCase));

        var list = tasks.ToList();
        foreach (var t in list)
        {
            var row = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cb = new System.Windows.Controls.CheckBox
            {
                IsChecked = t.IsCompleted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            cb.Click += (_, _) => { t.IsCompleted = cb.IsChecked == true; _db.UpdateTask(t); Refresh(); };

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = t.Title,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                TextDecorations = t.IsCompleted ? TextDecorations.Strikethrough : null,
                Foreground = (System.Windows.Media.Brush)FindResource(t.IsCompleted ? "Brush.Muted" : "Brush.Text")
            });
            var meta = t.DueDate.HasValue ? $"{t.Category}  •  Due {t.DueDate:MMM d}" : t.Category;
            info.Children.Add(new TextBlock { Text = meta, FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
            Grid.SetColumn(info, 1);

            var right = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var (bgKey, fgKey) = t.Priority switch
            {
                "High" => ("Brush.DangerSoft", "Brush.Danger"),
                "Medium" => ("Brush.WarningSoft", "Brush.Warning"),
                _ => ("Brush.SuccessSoft", "Brush.Success")
            };
            var prioBtn = new System.Windows.Controls.Button
            {
                Content = t.Priority,
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                Style = (Style)FindResource("SecondaryButton"),
                Background = (System.Windows.Media.Brush)FindResource(bgKey),
                Foreground = (System.Windows.Media.Brush)FindResource(fgKey),
                BorderBrush = System.Windows.Media.Brushes.Transparent,
                FontSize = 11,
                ToolTip = "Click to cycle priority"
            };
            prioBtn.Click += (_, _) =>
            {
                var p = new[] { "Low", "Medium", "High" };
                t.Priority = p[(Array.IndexOf(p, t.Priority) + 1) % p.Length];
                _db.UpdateTask(t);
                Refresh();
            };

            var edit = new System.Windows.Controls.Button { Content = "Edit", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("SecondaryButton"), FontSize = 11.5 };
            edit.Click += (_, _) =>
            {
                var pw = new PromptWindow("Edit task title", t.Title) { Owner = Window.GetWindow(this) };
                if (pw.ShowDialog() == true && !string.IsNullOrWhiteSpace(pw.Response))
                {
                    t.Title = pw.Response.Trim();
                    _db.UpdateTask(t);
                    Refresh();
                }
            };

            var del = new System.Windows.Controls.Button { Content = "Delete", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("DangerButton"), FontSize = 11.5 };
            del.Click += (_, _) => { _db.DeleteTask(t.Id); Refresh(); };

            right.Children.Add(prioBtn);
            right.Children.Add(edit);
            right.Children.Add(del);
            Grid.SetColumn(right, 2);

            g.Children.Add(cb);
            g.Children.Add(info);
            g.Children.Add(right);
            row.Child = g;
            ListHost.Children.Add(row);
        }
        return list.Count;
    }

    // ─── Files ───────────────────────────────────────────────────────────────────
    private int RenderFiles(string filter)
    {
        ListHost.Visibility = Visibility.Collapsed;
        GridHost.Visibility = Visibility.Visible;
        var folders = _db.GetFolders().AsEnumerable();
        if (!string.IsNullOrWhiteSpace(filter))
            folders = folders.Where(f => f.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || f.Path.Contains(filter, StringComparison.OrdinalIgnoreCase));

        var list = folders.ToList();
        foreach (var f in list)
        {
            var card = new Border
            {
                Width = 240,
                Margin = new Thickness(0, 0, 10, 10),
                Padding = new Thickness(14),
                CornerRadius = new CornerRadius(11),
                Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
                BorderThickness = new Thickness(1)
            };
            var stack = new StackPanel();
            var top = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var glyph = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(9),
                Background = (System.Windows.Media.Brush)FindResource("Brush.AccentSoft"),
                Child = new TextBlock
                {
                    Text = "\uE8B7",
                    FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
                    FontSize = 18,
                    Foreground = (System.Windows.Media.Brush)FindResource("Brush.Accent"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            var text = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = f.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            text.Children.Add(new TextBlock { Text = f.Path, FontSize = 10.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 158 });
            top.Children.Add(glyph);
            top.Children.Add(text);

            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var open = new System.Windows.Controls.Button { Content = "Open Folder", Height = 28, Style = (Style)FindResource("PrimaryButton"), FontSize = 11.5 };
            open.Click += (_, _) => Launcher.OpenFolder(f.Path);
            btns.Children.Add(open);

            if (!f.IsDefault)
            {
                var rename = new System.Windows.Controls.Button { Content = "Rename", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("SecondaryButton"), FontSize = 11 };
                rename.Click += (_, _) =>
                {
                    var pw = new PromptWindow("Rename folder shortcut", f.Name) { Owner = Window.GetWindow(this) };
                    if (pw.ShowDialog() == true && !string.IsNullOrWhiteSpace(pw.Response))
                    { f.Name = pw.Response.Trim(); _db.UpdateFolder(f); Refresh(); }
                };
                var del = new System.Windows.Controls.Button { Content = "Remove", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("DangerButton"), FontSize = 11 };
                del.Click += (_, _) => { _db.DeleteFolder(f.Id); Refresh(); };
                btns.Children.Add(rename);
                btns.Children.Add(del);
            }

            stack.Children.Add(top);
            stack.Children.Add(btns);
            card.Child = stack;
            GridHost.Children.Add(card);
        }
        return list.Count;
    }

    // ─── Search ──────────────────────────────────────────────────────────────────
    private int RenderSearch(string filter)
    {
        ListHost.Visibility = Visibility.Visible;
        GridHost.Visibility = Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(filter)) return 0;

        int total = 0;
        void AddResult(string kind, string title, string sub, Action onOpen)
        {
            total++;
            var row = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            info.Children.Add(new TextBlock { Text = $"{kind}  •  {sub}", FontSize = 11.5, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted") });
            var open = new System.Windows.Controls.Button { Content = "Open", Height = 28, Style = (Style)FindResource("PrimaryButton"), FontSize = 11.5 };
            open.Click += (_, _) => onOpen();
            Grid.SetColumn(open, 1);
            g.Children.Add(info);
            g.Children.Add(open);
            row.Child = g;
            ListHost.Children.Add(row);
        }

        foreach (var a in _db.GetApps().Where(x => x.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(15))
            AddResult("App", a.Name, a.Category, () => { _db.MarkAppOpened(a.Id); Launcher.Open(a.ExecutablePath); });
        foreach (var gm in _db.GetGames().Where(x => x.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(10))
            AddResult("Game", gm.Name, gm.Category, () => { _db.MarkGameOpened(gm.Id); Launcher.Open(gm.ExecutablePath); });
        foreach (var p in _db.GetProjects().Where(x => x.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(10))
            AddResult("Project", p.Name, p.Status, () => Launcher.OpenFolder(p.FolderPath));
        foreach (var f in _db.GetFolders().Where(x => x.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(10))
            AddResult("Folder", f.Name, f.Path, () => Launcher.OpenFolder(f.Path));
        foreach (var t in _db.GetTasks().Where(x => x.Title.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(10))
            AddResult("Task", t.Title, t.IsCompleted ? "Completed" : $"{t.Priority} priority", () => { });
        foreach (var n in _db.GetNotes().Where(x => x.Title.Contains(filter, StringComparison.OrdinalIgnoreCase) || x.Content.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(10))
            AddResult("Note", n.Title, n.ModifiedAt.ToString("MMM d"), () => { });

        return total;
    }

    // ─── Notes & Collections Split View ──────────────────────────────────────────
    private void RefreshSplit()
    {
        MasterListPanel.Children.Clear();
        var filter = SearchBox?.Text?.Trim() ?? "";

        if (_feature == "Notes")
        {
            var notes = _db.GetNotes().Where(n => string.IsNullOrWhiteSpace(filter) || n.Title.Contains(filter, StringComparison.OrdinalIgnoreCase) || n.Content.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var n in notes)
            {
                var isSelected = _selectedNote?.Id == n.Id;
                var btn = BuildMasterItem(
                    (n.IsPinned ? "★ " : "") + n.Title,
                    n.ModifiedAt.ToString("MMM d, h:mm tt"),
                    isSelected);
                btn.Click += (_, _) => SelectNote(n);
                MasterListPanel.Children.Add(btn);
            }
            if (_selectedNote == null && notes.Count > 0) SelectNote(notes[0]);
            else if (notes.Count == 0) { NoteEditorPanel.Visibility = Visibility.Collapsed; DetailPlaceholder.Visibility = Visibility.Visible; DetailPlaceholder.Text = "Click '+ New Note' to write your first note."; }
        }
        else if (_feature == "Collections")
        {
            var cols = _db.GetCollections().Where(c => string.IsNullOrWhiteSpace(filter) || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var c in cols)
            {
                var isSelected = _selectedCollection?.Id == c.Id;
                var btn = BuildMasterItem(
                    (c.IsPinned ? "★ " : "") + c.Name,
                    $"{c.ItemCount} items",
                    isSelected);
                btn.Click += (_, _) => SelectCollection(c);
                MasterListPanel.Children.Add(btn);
            }
            if (_selectedCollection == null && cols.Count > 0) SelectCollection(cols[0]);
            else if (cols.Count == 0) { CollectionDetailPanel.Visibility = Visibility.Collapsed; DetailPlaceholder.Visibility = Visibility.Visible; DetailPlaceholder.Text = "Click '+ New Collection' to organize your apps & folders."; }
        }
    }

    private System.Windows.Controls.Button BuildMasterItem(string title, string sub, bool selected)
    {
        var btn = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("TextListButton"),
            Margin = new Thickness(0, 2, 0, 2),
            Padding = new Thickness(12, 10, 12, 10),
            Background = selected ? (System.Windows.Media.Brush)FindResource("Brush.AccentSoft") : System.Windows.Media.Brushes.Transparent
        };
        var s = new StackPanel();
        s.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text"), TextTrimming = TextTrimming.CharacterEllipsis });
        s.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), Margin = new Thickness(0, 2, 0, 0) });
        btn.Content = s;
        return btn;
    }

    private void SelectNote(NoteItem note)
    {
        _selectedNote = note;
        DetailPlaceholder.Visibility = Visibility.Collapsed;
        CollectionDetailPanel.Visibility = Visibility.Collapsed;
        NoteEditorPanel.Visibility = Visibility.Visible;
        NoteTitleBox.Text = note.Title;
        NoteContentBox.Text = note.Content;
        NoteMetaText.Text = $"Last modified {note.ModifiedAt:MMMM d, yyyy 'at' h:mm tt}";
        NotePinBtn.Content = note.IsPinned ? "Unpin" : "Pin";
        NoteSaveStatus.Text = "";
    }

    private void SaveCurrentNote(object sender, RoutedEventArgs e)
    {
        if (_selectedNote == null) return;
        _selectedNote.Title = string.IsNullOrWhiteSpace(NoteTitleBox.Text) ? "Untitled note" : NoteTitleBox.Text.Trim();
        _selectedNote.Content = NoteContentBox.Text;
        _selectedNote.ModifiedAt = DateTime.Now;
        _db.UpdateNote(_selectedNote);
        NoteMetaText.Text = $"Last modified {_selectedNote.ModifiedAt:MMMM d, yyyy 'at' h:mm tt}";
        NoteSaveStatus.Text = "Saved ✓";
        RefreshSplit();
    }

    private void TogglePinNote(object sender, RoutedEventArgs e)
    {
        if (_selectedNote == null) return;
        _selectedNote.IsPinned = !_selectedNote.IsPinned;
        _db.UpdateNote(_selectedNote);
        NotePinBtn.Content = _selectedNote.IsPinned ? "Unpin" : "Pin";
        RefreshSplit();
    }

    private void DeleteCurrentNote(object sender, RoutedEventArgs e)
    {
        if (_selectedNote == null) return;
        _db.DeleteNote(_selectedNote.Id);
        _selectedNote = null;
        NoteEditorPanel.Visibility = Visibility.Collapsed;
        RefreshSplit();
    }

    private void SelectCollection(CollectionItem col)
    {
        _selectedCollection = col;
        DetailPlaceholder.Visibility = Visibility.Collapsed;
        NoteEditorPanel.Visibility = Visibility.Collapsed;
        CollectionDetailPanel.Visibility = Visibility.Visible;
        ColDetailTitle.Text = col.Name;
        ColDetailDesc.Text = string.IsNullOrWhiteSpace(col.Description) ? "Custom collection" : col.Description;

        ColEntriesPanel.Children.Clear();
        var entries = _db.GetCollectionEntries(col.Id);
        if (entries.Count == 0)
        {
            ColEntriesPanel.Children.Add(new TextBlock
            {
                Text = "No items in this collection yet. Use '+ Add App' or '+ Add Folder' above.",
                Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"),
                FontSize = 12.5,
                Margin = new Thickness(0, 12, 0, 0)
            });
            return;
        }
        foreach (var entry in entries)
        {
            var row = CreateRowCard();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = entry.Title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Text") });
            info.Children.Add(new TextBlock { Text = $"{entry.ItemType}  •  {entry.Path}", FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Brush.Muted"), TextTrimming = TextTrimming.CharacterEllipsis });
            var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var open = new System.Windows.Controls.Button { Content = "Open", Height = 28, Style = (Style)FindResource("PrimaryButton"), FontSize = 11.5 };
            open.Click += (_, _) => Launcher.Open(entry.Path);
            var rem = new System.Windows.Controls.Button { Content = "Remove", Height = 28, Margin = new Thickness(6, 0, 0, 0), Style = (Style)FindResource("DangerButton"), FontSize = 11.5 };
            rem.Click += (_, _) => { _db.DeleteCollectionEntry(entry.Id); SelectCollection(col); RefreshSplit(); };
            btns.Children.Add(open);
            btns.Children.Add(rem);
            Grid.SetColumn(btns, 1);
            g.Children.Add(info);
            g.Children.Add(btns);
            row.Child = g;
            ColEntriesPanel.Children.Add(row);
        }
    }

    private void AddAppToCollection(object sender, RoutedEventArgs e)
    {
        if (_selectedCollection == null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Applications (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*" };
        if (dlg.ShowDialog() == true)
        {
            _db.SaveCollectionEntry(new CollectionEntry
            {
                CollectionId = _selectedCollection.Id,
                ItemType = "App",
                Title = Path.GetFileNameWithoutExtension(dlg.FileName),
                Path = dlg.FileName
            });
            SelectCollection(_selectedCollection);
            RefreshSplit();
        }
    }

    private void AddFolderToCollection(object sender, RoutedEventArgs e)
    {
        if (_selectedCollection == null) return;
        using var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose folder to add" };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
        {
            _db.SaveCollectionEntry(new CollectionEntry
            {
                CollectionId = _selectedCollection.Id,
                ItemType = "Folder",
                Title = Path.GetFileName(dlg.SelectedPath.TrimEnd('\\', '/')),
                Path = dlg.SelectedPath
            });
            SelectCollection(_selectedCollection);
            RefreshSplit();
        }
    }

    private void DeleteCurrentCollection(object sender, RoutedEventArgs e)
    {
        if (_selectedCollection == null) return;
        _db.DeleteCollection(_selectedCollection.Id);
        _selectedCollection = null;
        CollectionDetailPanel.Visibility = Visibility.Collapsed;
        RefreshSplit();
    }

    // ─── Primary / Secondary Actions ─────────────────────────────────────────────
    private void PrimaryAction(object sender, RoutedEventArgs e)
    {
        switch (_feature)
        {
            case "Apps":
                var appDlg = new Microsoft.Win32.OpenFileDialog { Filter = "Applications (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*" };
                if (appDlg.ShowDialog() == true)
                {
                    _db.SaveApp(new AppItem
                    {
                        Name = Path.GetFileNameWithoutExtension(appDlg.FileName),
                        ExecutablePath = appDlg.FileName,
                        Category = AppDiscovery.Classify(Path.GetFileNameWithoutExtension(appDlg.FileName)),
                        IsManual = true
                    });
                    Refresh();
                }
                break;

            case "Games":
                var gameDlg = new Microsoft.Win32.OpenFileDialog { Filter = "Game Executable (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*" };
                if (gameDlg.ShowDialog() == true)
                {
                    var name = Path.GetFileNameWithoutExtension(gameDlg.FileName);
                    var pw = new PromptWindow("Game name", name) { Owner = Window.GetWindow(this) };
                    if (pw.ShowDialog() == true && !string.IsNullOrWhiteSpace(pw.Response))
                    {
                        _db.SaveGame(new GameItem { Name = pw.Response.Trim(), ExecutablePath = gameDlg.FileName, Category = "PC", Description = "Added manually" });
                        Refresh();
                    }
                }
                break;

            case "Projects":
                var pn = new PromptWindow("Project name") { Owner = Window.GetWindow(this) };
                if (pn.ShowDialog() == true && !string.IsNullOrWhiteSpace(pn.Response))
                {
                    using var fbd = new System.Windows.Forms.FolderBrowserDialog { Description = "Select project folder" };
                    var folder = fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK
                        ? fbd.SelectedPath
                        : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    _db.SaveProject(new ProjectItem { Name = pn.Response.Trim(), Category = "Development", FolderPath = folder, Status = "Active" });
                    Refresh();
                }
                break;

            case "Tasks":
                var tn = new PromptWindow("Task title") { Owner = Window.GetWindow(this) };
                if (tn.ShowDialog() == true && !string.IsNullOrWhiteSpace(tn.Response))
                {
                    _db.SaveTask(new TaskItem { Title = tn.Response.Trim(), Priority = "Medium", Category = "Personal" });
                    Refresh();
                }
                break;

            case "Notes":
                var nn = new PromptWindow("Note title") { Owner = Window.GetWindow(this) };
                if (nn.ShowDialog() == true && !string.IsNullOrWhiteSpace(nn.Response))
                {
                    var note = new NoteItem { Title = nn.Response.Trim(), Content = "" };
                    note.Id = _db.SaveNote(note);
                    _selectedNote = note;
                    RefreshSplit();
                    SelectNote(note);
                }
                break;

            case "Collections":
                var cn = new PromptWindow("Collection name") { Owner = Window.GetWindow(this) };
                if (cn.ShowDialog() == true && !string.IsNullOrWhiteSpace(cn.Response))
                {
                    _db.SaveCollection(new CollectionItem { Name = cn.Response.Trim(), Description = "Personal collection" });
                    RefreshSplit();
                }
                break;

            case "Files":
                using (var fbd = new System.Windows.Forms.FolderBrowserDialog { Description = "Add folder shortcut" })
                {
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                    {
                        var folderName = Path.GetFileName(fbd.SelectedPath.TrimEnd('\\', '/'));
                        _db.SaveFolder(new FolderShortcut { Name = string.IsNullOrWhiteSpace(folderName) ? fbd.SelectedPath : folderName, Path = fbd.SelectedPath });
                        Refresh();
                    }
                }
                break;

            case "Search":
                SearchBox.Text = "";
                SearchBox.Focus();
                break;
        }
    }

    private async void ExtraAction(object sender, RoutedEventArgs e)
    {
        if (_feature == "Apps") await RescanAppsAsync();
        else if (_feature == "Games") await RescanGamesAsync();
        else if (_feature == "Files")
        {
            var added = _db.EnsureDefaultSystemFolders();
            SubtitleText.Text = added > 0
                ? $"Added {added} detected Windows & drive folders"
                : "All standard Windows, drive, and game folders are already saved";
            Refresh();
        }
    }

    private void CycleSort(object sender, RoutedEventArgs e)
    {
        var modes = new[] { "Name", "Category", "Recent" };
        _sortMode = modes[(Array.IndexOf(modes, _sortMode) + 1) % modes.Length];
        SortButton.Content = $"Sort: {_sortMode}";
        Refresh();
    }

    private void ToggleViewMode(object sender, RoutedEventArgs e)
    {
        _gridMode = !_gridMode;
        ViewToggleButton.Content = _gridMode ? "List view" : "Grid view";
        Refresh();
    }

    private void SearchChanged(object sender, TextChangedEventArgs e) => Refresh();

    // ─── Helpers ─────────────────────────────────────────────────────────────────
    private Border CreateRowCard() => new()
    {
        Margin = new Thickness(0, 0, 0, 6),
        Padding = new Thickness(14, 10, 14, 10),
        CornerRadius = new CornerRadius(10),
        Background = (System.Windows.Media.Brush)FindResource("Brush.CardAlt"),
        BorderBrush = (System.Windows.Media.Brush)FindResource("Brush.Border"),
        BorderThickness = new Thickness(1)
    };

    private Border CreateAsyncIcon(string path, string name, int size)
    {
        var border = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(8),
            Background = (System.Windows.Media.Brush)FindResource("Brush.AccentSoft")
        };
        border.Child = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(name) ? "?" : name.Substring(0, 1).ToUpperInvariant(),
            FontWeight = FontWeights.Bold,
            FontSize = 14,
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
                            Width = size - 2,
                            Height = size - 2,
                            Stretch = Stretch.Uniform
                        };
                    });
                }
            });
        }
        return border;
    }
}
