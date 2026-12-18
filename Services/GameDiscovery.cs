using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using MYN.Models;

namespace MYN.Services;

public static class GameDiscovery
{
    public static List<GameItem> Scan()
    {
        var games=new Dictionary<string,GameItem>(StringComparer.OrdinalIgnoreCase);
        var roots=new[]{Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),Environment.GetFolderPath(Environment.SpecialFolder.Desktop),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)};
        foreach(var root in roots.Where(Directory.Exists))
        {
            foreach(var file in Directory.EnumerateFiles(root,"*.lnk",SearchOption.AllDirectories))
            {
                try
                {
                    var name=Path.GetFileNameWithoutExtension(file).Trim();
                    var n=name.ToLowerInvariant();
                    if(n.Contains("steam")||n.Contains("epic")||n.Contains("roblox")||n.Contains("minecraft")||n.Contains("game")||n.Contains("launcher"))
                        if(!games.ContainsKey(name))games[name]=new GameItem{Name=name,ExecutablePath=file,Category="PC",Description="Discovered Windows shortcut"};
                }catch{}
            }
        }

        try
        {
            using var steam=Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
            var steamPath=steam?.GetValue("SteamPath")?.ToString();
            if(!string.IsNullOrWhiteSpace(steamPath))
            {
                var library=Path.Combine(steamPath,"steamapps","common");
                if(Directory.Exists(library))
                    foreach(var dir in Directory.EnumerateDirectories(library))
                    {var name=Path.GetFileName(dir);if(!games.ContainsKey(name))games[name]=new GameItem{Name=name,ExecutablePath=dir,Category="Steam",Description="Installed Steam game"};}
            }
        }catch{}
        return games.Values.OrderBy(g=>g.Name).ToList();
    }
}
