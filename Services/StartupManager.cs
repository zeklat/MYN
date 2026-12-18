using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using MYN.Models;

namespace MYN.Services;

public static class StartupManager
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string DisabledKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run.MYN.Disabled";

    public static List<StartupEntry> Scan()
    {
        var result = new List<StartupEntry>();
        AddFolder(result, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Startup folder • Current user", true);
        AddFolder(result, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Startup folder • All users", false);
        AddRegistry(result, Registry.CurrentUser, RunKeyPath, "Registry • Current user", true, true);
        AddRegistry(result, Registry.CurrentUser, DisabledKeyPath, "Registry • Current user", true, false);
        try { AddRegistry(result, Registry.LocalMachine, RunKeyPath, "Registry • Local machine", false, true); } catch { }
        return result;
    }

    private static void AddFolder(List<StartupEntry> result, string folder, string location, bool managed)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return;
        try
        {
            foreach (var path in Directory.EnumerateFiles(folder))
            {
                if (Path.GetFileName(path).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                var disabled = Path.GetExtension(path).Equals(".myn-disabled", StringComparison.OrdinalIgnoreCase);
                var original = disabled ? path[..^".myn-disabled".Length] : path;
                result.Add(new StartupEntry
                {
                    Name = Path.GetFileNameWithoutExtension(original),
                    Command = original,
                    Location = location,
                    Enabled = !disabled,
                    IsReadOnly = !managed
                });
            }
        }
        catch { }
    }

    private static void AddRegistry(List<StartupEntry> result, RegistryKey root, string keyName, string location, bool managed, bool enabled)
    {
        try
        {
            using var key = root.OpenSubKey(keyName, false);
            if (key == null) return;
            foreach (var name in key.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                result.Add(new StartupEntry
                {
                    Name = name,
                    Command = key.GetValue(name)?.ToString() ?? "",
                    Location = location,
                    Enabled = enabled,
                    IsReadOnly = !managed
                });
            }
        }
        catch { }
    }

    public static bool SetEnabled(StartupEntry entry, bool enabled)
    {
        if (entry.IsReadOnly) return false;
        try
        {
            if (entry.Location.StartsWith("Startup folder", StringComparison.Ordinal))
            {
                var disabledPath = entry.Command + ".myn-disabled";
                if (enabled)
                {
                    if (File.Exists(disabledPath)) File.Move(disabledPath, entry.Command, true);
                }
                else
                {
                    if (File.Exists(entry.Command)) File.Move(entry.Command, disabledPath, true);
                }
                entry.Enabled = enabled;
                return true;
            }
            if (entry.Location.Contains("Registry • Current user", StringComparison.Ordinal))
            {
                using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
                using var disKey = Registry.CurrentUser.CreateSubKey(DisabledKeyPath, true);
                if (runKey == null || disKey == null) return false;

                if (enabled)
                {
                    var val = disKey.GetValue(entry.Name) ?? entry.Command;
                    runKey.SetValue(entry.Name, val);
                    disKey.DeleteValue(entry.Name, false);
                }
                else
                {
                    var val = runKey.GetValue(entry.Name) ?? entry.Command;
                    disKey.SetValue(entry.Name, val);
                    runKey.DeleteValue(entry.Name, false);
                }
                entry.Enabled = enabled;
                return true;
            }
        }
        catch { }
        return false;
    }

    public static bool IsMynStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return key?.GetValue("MYN") != null;
        }
        catch { return false; }
    }

    public static void SetMynStartupEnabled(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (key == null) return;
            if (enable)
            {
                var exe = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exe))
                    key.SetValue("MYN", $"\"{exe}\"");
            }
            else
            {
                key.DeleteValue("MYN", false);
            }
        }
        catch { }
    }
}
