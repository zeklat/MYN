using System;
using System.Diagnostics;
using System.IO;

namespace MYN.Services;

public static class Launcher
{
    public static void Open(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not open {path}.\n{ex.Message}", "MYN", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
    }

    public static void OpenFolder(string path)
    {
        if (!Directory.Exists(path)) { System.Windows.MessageBox.Show("Folder not found.", "MYN"); return; }
        Open(path);
    }
}
