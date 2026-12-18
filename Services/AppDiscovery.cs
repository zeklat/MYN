using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MYN.Models;

namespace MYN.Services;

public static class AppDiscovery
{
    public static List<AppItem> Scan()
    {
        var results = new Dictionary<string, AppItem>(StringComparer.OrdinalIgnoreCase);
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
        };
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
            {
                try
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (!results.ContainsKey(name)) results[name] = new AppItem { Name=name, ExecutablePath=file, IconPath="", Category="Other", IsManual=false };
                }
                catch { }
            }
        }
        return results.Values.OrderBy(x => x.Name).ToList();
    }
}
