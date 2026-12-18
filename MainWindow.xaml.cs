using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MYN.Views;

namespace MYN;

public partial class MainWindow : Window
{
    private bool _collapsed;
    private string _activePage = "Home";

    public MainWindow()
    {
        InitializeComponent();
        DateText.Text = DateTime.Now.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);
        UpdateStatusIndicator();
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        NavigateTo("Home");
    }

    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            NavigateTo("Search");
            e.Handled = true;
        }
    }

    public void UpdateStatusIndicator()
    {
        var paused = App.CurrentApp.ActivityTracker.IsPaused;
        StatusDot.Fill = (System.Windows.Media.Brush)FindResource(paused ? "Brush.Warning" : "Brush.Success");
        StatusText.Text = paused ? "Tracking paused" : "Tracking active";
    }

    public void NavigateTo(string name)
    {
        if (MainFrame.Content is IDisposable disposable)
        {
            try { disposable.Dispose(); } catch { }
        }

        _activePage = name;
        UpdateActiveNavButton(name);
        UpdateStatusIndicator();

        Page page = name switch
        {
            "Home" => new HomePage(this),
            "Apps" => new FeaturePage("Apps"),
            "Games" => new FeaturePage("Games"),
            "Projects" => new FeaturePage("Projects"),
            "Tasks" => new FeaturePage("Tasks"),
            "Notes" => new FeaturePage("Notes"),
            "Collections" => new FeaturePage("Collections"),
            "Files" => new FeaturePage("Files"),
            "Search" => new FeaturePage("Search"),
            "Analytics" => new Phase2Page("Analytics"),
            "Clipboard" => new Phase2Page("Clipboard"),
            "Downloads" => new Phase2Page("Downloads"),
            "Startup" => new Phase2Page("Startup"),
            "System" => new Phase2Page("System"),
            "Settings" => new SettingsPage(this),
            _ => new HomePage(this)
        };

        page.Opacity = 0;
        MainFrame.Navigate(page);
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        page.BeginAnimation(OpacityProperty, fade);
    }

    private void UpdateActiveNavButton(string activeTag)
    {
        var normal = (Style)FindResource("NavButton");
        var active = (Style)FindResource("NavButtonActive");

        foreach (var child in NavStack.Children)
        {
            if (child is System.Windows.Controls.Button b)
                b.Style = (b.Tag?.ToString() == activeTag) ? active : normal;
        }
        SettingsNavBtn.Style = (activeTag == "Settings") ? active : normal;
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button b && b.Tag is string tag)
            NavigateTo(tag);
    }

    private void OpenSearch(object sender, RoutedEventArgs e) => NavigateTo("Search");

    private void ToggleSidebar(object sender, RoutedEventArgs e)
    {
        _collapsed = !_collapsed;
        SidebarColumn.Width = _collapsed ? new GridLength(68) : new GridLength(228);
        BrandPanel.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        SearchLabel.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        GroupWorkspace.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        GroupSystem.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        SettingsLabel.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        FooterMeta.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        CollapseButton.Content = _collapsed ? "›" : "‹";

        foreach (var child in NavStack.Children)
        {
            if (child is System.Windows.Controls.Button b && b.Content is StackPanel sp && sp.Children.Count > 1)
                sp.Children[1].Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.CurrentApp.IsExplicitExit && App.CurrentApp.Database.GetSetting("MinimizeToTray", "true") == "true")
        {
            e.Cancel = true;
            Hide();
            return;
        }
        if (MainFrame.Content is IDisposable d)
        {
            try { d.Dispose(); } catch { }
        }
        base.OnClosing(e);
    }
}
