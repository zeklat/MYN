using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MYN.Services;

namespace MYN.Views;

public partial class SettingsPage : Page
{
    private readonly Database _db;
    private readonly MainWindow _main;

    private static readonly string[] Accents =
    {
        "#6C7BFF", // Indigo
        "#38BDF8", // Sky
        "#34D399", // Emerald
        "#A78BFA", // Violet
        "#FB7185", // Rose
        "#FBBF24"  // Amber
    };

    public SettingsPage(MainWindow main)
    {
        InitializeComponent();
        _main = main;
        _db = App.CurrentApp.Database;

        TrackingToggle.IsChecked = _db.GetSetting("ActivityTrackingEnabled", "true") == "true";
        ClipboardToggle.IsChecked = _db.GetSetting("ClipboardEnabled", "false") == "true";
        NotificationsToggle.IsChecked = _db.GetSetting("NotificationsEnabled", "true") == "true";
        TrayToggle.IsChecked = _db.GetSetting("MinimizeToTray", "true") == "true";
        StartupToggle.IsChecked = StartupManager.IsMynStartupEnabled();
        DatabasePath.Text = _db.DatabasePath;

        UpdateThemeButtons(_db.GetSetting("Theme", "Dark"));
        BuildAccentSwatches();
    }

    private void BuildAccentSwatches()
    {
        AccentSwatches.Children.Clear();
        var current = _db.GetSetting("AccentColor", "#6C7BFF");
        foreach (var hex in Accents)
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            var isSelected = string.Equals(current, hex, StringComparison.OrdinalIgnoreCase);
            var btn = new System.Windows.Controls.Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = hex,
                Template = BuildSwatchTemplate(color, isSelected)
            };
            btn.Click += (_, _) =>
            {
                _db.SetSetting("AccentColor", hex);
                App.CurrentApp.ApplyAccent(hex);
                BuildAccentSwatches();
            };
            AccentSwatches.Children.Add(btn);
        }
    }

    private static ControlTemplate BuildSwatchTemplate(System.Windows.Media.Color color, bool selected)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
        border.SetValue(Border.BackgroundProperty, new SolidColorBrush(color));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(selected ? 2.5 : 0));
        border.SetValue(Border.BorderBrushProperty, System.Windows.Media.Brushes.White);
        return new ControlTemplate(typeof(System.Windows.Controls.Button)) { VisualTree = border };
    }

    private void UpdateThemeButtons(string theme)
    {
        var active = (Style)FindResource("PrimaryButton");
        var normal = (Style)FindResource("SecondaryButton");
        ThemeDarkBtn.Style = theme == "Dark" ? active : normal;
        ThemeLightBtn.Style = theme == "Light" ? active : normal;
        ThemeSystemBtn.Style = theme == "System" ? active : normal;
    }

    private void TrackingChanged(object s, RoutedEventArgs e)
    {
        var on = TrackingToggle.IsChecked == true;
        _db.SetSetting("ActivityTrackingEnabled", on ? "true" : "false");
        App.CurrentApp.ActivityTracker.IsPaused = !on;
        _main.UpdateStatusIndicator();
    }

    private void ClipboardChanged(object s, RoutedEventArgs e)
    {
        var on = ClipboardToggle.IsChecked == true;
        _db.SetSetting("ClipboardEnabled", on ? "true" : "false");
        App.CurrentApp.ClipboardMonitor.SetPaused(!on);
    }

    private void NotificationsChanged(object s, RoutedEventArgs e)
        => _db.SetSetting("NotificationsEnabled", NotificationsToggle.IsChecked == true ? "true" : "false");

    private void TrayChanged(object s, RoutedEventArgs e)
    {
        _db.SetSetting("MinimizeToTray", TrayToggle.IsChecked == true ? "true" : "false");
        App.CurrentApp.UpdateTrayVisibility();
    }

    private void StartupChanged(object s, RoutedEventArgs e)
        => StartupManager.SetMynStartupEnabled(StartupToggle.IsChecked == true);

    private void LightTheme(object s, RoutedEventArgs e) => SetTheme("Light");
    private void DarkTheme(object s, RoutedEventArgs e) => SetTheme("Dark");
    private void SystemTheme(object s, RoutedEventArgs e) => SetTheme("System");

    private void SetTheme(string theme)
    {
        _db.SetSetting("Theme", theme);
        App.CurrentApp.ApplyTheme(theme);
        UpdateThemeButtons(theme);
    }

    private void OpenDatabaseFolder(object s, RoutedEventArgs e)
        => Launcher.RevealInExplorer(_db.DatabasePath);

    private void BackupDatabase(object s, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "SQLite Database (*.db)|*.db",
            FileName = $"myn-backup-{DateTime.Now:yyyyMMdd}.db"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                _db.BackupTo(dlg.FileName);
                System.Windows.MessageBox.Show("Backup saved successfully.", "MYN");
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Backup failed:\n{ex.Message}", "MYN");
            }
        }
    }

    private void RestoreDatabase(object s, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "SQLite Database (*.db)|*.db" };
        if (dlg.ShowDialog() == true)
        {
            if (System.Windows.MessageBox.Show("Restore this backup? Current local data will be replaced.", "MYN",
                System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) == System.Windows.MessageBoxResult.Yes)
            {
                try
                {
                    _db.RestoreFrom(dlg.FileName);
                    System.Windows.MessageBox.Show("Database restored! Please restart MYN to refresh all views.", "MYN");
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Restore failed:\n{ex.Message}", "MYN");
                }
            }
        }
    }
}
