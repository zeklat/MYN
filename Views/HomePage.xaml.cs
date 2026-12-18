using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MYN.Services;
using MYN.ViewModels;
namespace MYN.Views;
public partial class HomePage : Page
{
    public HomePage(MainViewModel vm){InitializeComponent();DataContext=vm; LoadSystemInfo();}
    private void LoadSystemInfo(){ try { var ram=GC.GetGCMemoryInfo(); RamText.Text=$"Available RAM: {ram.HighMemoryLoadThresholdBytes/1024/1024/1024:N1} GB"; var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!); DiskText.Text=$"System disk: {drive.AvailableFreeSpace/1024/1024/1024:N1} GB free";} catch { RamText.Text="Memory: Available"; DiskText.Text="Disk: Available"; } }
    private void OpenDownloads(object s,RoutedEventArgs e)=>Launcher.Open(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
    private void OpenDesktop(object s,RoutedEventArgs e)=>Launcher.Open(Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
    private void OpenDocuments(object s,RoutedEventArgs e)=>Launcher.Open(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
    private void OpenExplorer(object s,RoutedEventArgs e)=>Launcher.Open("explorer.exe");
    private void OpenSettings(object s,RoutedEventArgs e)=>Launcher.Open("ms-settings:");
    private void LaunchApp(object s,RoutedEventArgs e){ if(s is System.Windows.Controls.Button b) Launcher.Open(b.Tag?.ToString() ?? ""); }
    private void OpenProject(object s,RoutedEventArgs e){ if(s is System.Windows.Controls.Button b) Launcher.OpenFolder(b.Tag?.ToString() ?? ""); }
}
