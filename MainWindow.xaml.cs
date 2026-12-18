using System;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using MYN.ViewModels;
using MYN.Views;

namespace MYN;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();
    private bool _collapsed;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        DateText.Text = DateTime.Now.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        NavigateHome();
    }

    private void NavigateHome() => MainFrame.Navigate(new HomePage(_viewModel));

    private void Navigate(object sender,RoutedEventArgs e)
    {
        if(sender is not System.Windows.Controls.Button b) return;
        var name=b.Tag?.ToString() ?? "Home";
        if(name=="Home") NavigateHome();
        else if(name=="Settings") MainFrame.Navigate(new SettingsPage());
        else if(name=="Search") MainFrame.Navigate(new FeaturePage("Search"));
        else if(name is "Analytics" or "Clipboard" or "Downloads" or "Startup" or "System") MainFrame.Navigate(new Phase2Page(name));
        else MainFrame.Navigate(new FeaturePage(name));
    }

    private void OpenSearch(object sender,RoutedEventArgs e) => MainFrame.Navigate(new FeaturePage("Search"));

    private void ToggleSidebar(object sender,RoutedEventArgs e)
    {
        _collapsed=!_collapsed;
        SidebarColumn.Width = _collapsed ? new GridLength(72) : new GridLength(220);
        BrandPanel.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        SearchLabel.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        CollapseButton.Content = _collapsed ? "›" : "‹";
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        var app=(App)System.Windows.Application.Current;
        if(app.Database.GetSetting("MinimizeToTray","true")=="true")
        {e.Cancel=true;Hide();}
        base.OnClosing(e);
    }
}