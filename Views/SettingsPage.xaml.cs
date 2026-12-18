using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MYN.Services;

namespace MYN.Views;

public partial class SettingsPage : Page
{
    private readonly Database _db=new();
    public SettingsPage(){InitializeComponent();TrackingToggle.IsChecked=_db.GetSetting("ActivityTrackingEnabled","true")=="true";ClipboardToggle.IsChecked=_db.GetSetting("ClipboardEnabled","false")=="true";NotificationsToggle.IsChecked=_db.GetSetting("NotificationsEnabled","true")=="true";TrayToggle.IsChecked=_db.GetSetting("MinimizeToTray","true")=="true";DatabasePath.Text=_db.DatabasePath;}
    private void TrackingChanged(object s,RoutedEventArgs e){var on=TrackingToggle.IsChecked==true;_db.SetSetting("ActivityTrackingEnabled",on?"true":"false");if(System.Windows.Application.Current is App app)app.ActivityTracker.IsPaused=!on;}
    private void ClipboardChanged(object s,RoutedEventArgs e){var on=ClipboardToggle.IsChecked==true;_db.SetSetting("ClipboardEnabled",on?"true":"false");if(System.Windows.Application.Current is App app)app.ClipboardMonitor.SetPaused(!on);}
    private void NotificationsChanged(object s,RoutedEventArgs e)=>_db.SetSetting("NotificationsEnabled",NotificationsToggle.IsChecked==true?"true":"false");
    private void TrayChanged(object s,RoutedEventArgs e)=>_db.SetSetting("MinimizeToTray",TrayToggle.IsChecked==true?"true":"false");
    private void LightTheme(object s,RoutedEventArgs e)=>ApplyTheme("Light");
    private void DarkTheme(object s,RoutedEventArgs e)=>ApplyTheme("Dark");
    private void ApplyTheme(string theme){var dicts=System.Windows.Application.Current.Resources.MergedDictionaries;var current=dicts.FirstOrDefault(d=>d.Source?.OriginalString.Contains("Themes/")==true);if(current!=null)dicts.Remove(current);dicts.Insert(0,new ResourceDictionary{Source=new Uri($"Themes/{theme}.xaml",UriKind.Relative)});}
    private void OpenDatabaseFolder(object s,RoutedEventArgs e)=>Launcher.OpenFolder(Path.GetDirectoryName(_db.DatabasePath)??"");
}
