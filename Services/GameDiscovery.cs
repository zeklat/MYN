using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;
using MYN.Models;

namespace MYN.Services;

public class PopularGameEntry
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "PC";
    public List<string> Keywords { get; set; } = new();
}

public static class GameDiscovery
{
    private static List<PopularGameEntry> LoadCatalog()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Data", "popular_games.json");
            if (!File.Exists(path)) return new();
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<PopularGameEntry>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch { return new(); }
    }

    public static List<GameItem> Scan()
    {
        var catalog = LoadCatalog();
        var games = new Dictionary<string, GameItem>(StringComparer.OrdinalIgnoreCase);

        // 1. Scan Start Menu & Desktop shortcuts against popular_games.json
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        };

        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)))
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".url", StringComparison.OrdinalIgnoreCase)); }
            catch { continue; }

            foreach (var file in files)
            {
                try
                {
                    var name = Path.GetFileNameWithoutExtension(file).Trim();
                    var lower = name.ToLowerInvariant();
                    if (lower.Contains("uninstall")) continue;

                    var matched = MatchCatalog(catalog, name);
                    if (matched != null && !games.ContainsKey(matched.Name))
                    {
                        games[matched.Name] = new GameItem
                        {
                            Name = matched.Name,
                            ExecutablePath = file,
                            Category = matched.Category,
                            Description = "Detected from Windows shortcuts"
                        };
                    }
                }
                catch { }
            }
        }

        // 2. Scan Steam library folders
        try
        {
            using var steam = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
            var steamPath = steam?.GetValue("SteamPath")?.ToString();
            if (!string.IsNullOrWhiteSpace(steamPath))
            {
                var library = Path.Combine(steamPath, "steamapps", "common");
                if (Directory.Exists(library))
                {
                    foreach (var dir in Directory.EnumerateDirectories(library))
                    {
                        var dirName = Path.GetFileName(dir);
                        var matched = MatchCatalog(catalog, dirName);
                        var finalName = matched?.Name ?? dirName;
                        if (!games.ContainsKey(finalName))
                        {
                            games[finalName] = new GameItem
                            {
                                Name = finalName,
                                ExecutablePath = dir,
                                Category = matched?.Category ?? "Steam",
                                Description = "Installed in Steam library"
                            };
                        }
                    }
                }
            }
        }
        catch { }

        // 3. Scan common game folders (C:\Games, C:\Riot Games, Epic Games)
        var commonDirs = new[]
        {
            @"C:\Games",
            @"C:\Riot Games",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Epic Games"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Epic Games")
        };

        foreach (var parent in commonDirs.Where(Directory.Exists))
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(parent))
                {
                    var dirName = Path.GetFileName(dir);
                    var matched = MatchCatalog(catalog, dirName);
                    if (matched != null && !games.ContainsKey(matched.Name))
                    {
                        games[matched.Name] = new GameItem
                        {
                            Name = matched.Name,
                            ExecutablePath = dir,
                            Category = matched.Category,
                            Description = $"Found in {parent}"
                        };
                    }
                }
            }
            catch { }
        }

        return games.Values.OrderBy(g => g.Name).ToList();
    }

    private static PopularGameEntry? MatchCatalog(List<PopularGameEntry> catalog, string name)
    {
        var n = name.ToLowerInvariant();
        foreach (var entry in catalog)
        {
            foreach (var kw in entry.Keywords)
            {
                if (n.Contains(kw.ToLowerInvariant()))
                    return entry;
            }
        }
        return null;
    }
}
