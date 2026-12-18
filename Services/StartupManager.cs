using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace MYN.Services;

public static class StartupManager
{
    public static List<Models.StartupEntry> Scan()
    {
        var result=new List<Models.StartupEntry>();
        AddFolder(result,Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Startup folder • Current user",true);
        AddFolder(result,Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),"Startup folder • All users",true);
        AddRegistry(result,Registry.CurrentUser,@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run","Registry • Current user",true);
        try{AddRegistry(result,Registry.LocalMachine,@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run","Registry • Local machine",false);}catch{}
        return result;
    }

    private static void AddFolder(List<Models.StartupEntry> result,string folder,string location,bool managed)
    {
        if(!Directory.Exists(folder))return;
        foreach(var path in Directory.EnumerateFiles(folder))
        { var disabled=Path.GetExtension(path).Equals(".myn-disabled",StringComparison.OrdinalIgnoreCase); var name=disabled?Path.GetFileNameWithoutExtension(path):Path.GetFileNameWithoutExtension(path); result.Add(new Models.StartupEntry{Name=name,Command=disabled?path[..^".myn-disabled".Length]:path,Location=location,Enabled=!disabled,IsReadOnly=!managed}); }
    }

    private static void AddRegistry(List<Models.StartupEntry> result,RegistryKey root,string keyName,string location,bool managed)
    { using var key=root.OpenSubKey(keyName,managed);if(key==null)return;foreach(var name in key.GetValueNames())result.Add(new Models.StartupEntry{Name=name,Command=key.GetValue(name)?.ToString()??"",Location=location,Enabled=true,IsReadOnly=!managed}); }

    public static bool SetEnabled(Models.StartupEntry entry,bool enabled)
    {
        try
        {
            if(entry.Location.StartsWith("Startup folder",StringComparison.Ordinal))
            {
                if(enabled){var disabled=entry.Command+".myn-disabled";if(File.Exists(disabled))File.Move(disabled,entry.Command);} 
                else if(File.Exists(entry.Command)){var target=entry.Command+".myn-disabled";if(!File.Exists(target))File.Move(entry.Command,target);}
                entry.Enabled=enabled;return true;
            }
            if(entry.Location.Contains("Registry")&&!entry.IsReadOnly)
            {
                var root=entry.Location.Contains("Local machine")?Registry.LocalMachine:Registry.CurrentUser;
                using var key=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",true);if(key==null)return false;
                if(enabled){var disabledKey=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run.MYN.Disabled",true);var val=disabledKey?.GetValue(entry.Name);if(val==null)return false;key.SetValue(entry.Name,val);disabledKey?.DeleteValue(entry.Name,false);}else{var val=key.GetValue(entry.Name);if(val==null)return false;using var disabledKey=root.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run.MYN.Disabled",true);disabledKey?.SetValue(entry.Name,val);key.DeleteValue(entry.Name,false);}entry.Enabled=enabled;return true;
            }
        } catch { }
        return false;
    }
}
