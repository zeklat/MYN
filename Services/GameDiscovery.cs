using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    private static readonly string[] IgnoredFolderNames =
    {
        "steam controller configs", "steamworks shared", "steamworks common redistributables",
        "directx", "redist", "_commonredist", "vcredist"
    };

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

        // 1. Scan ALL Steam library folders via libraryfolders.vdf + appmanifest_*.acf
        ScanSteamLibraries(catalog, games);

        // 2. Scan Start Menu & Desktop shortcuts (dynamic user paths — works on any PC)
        var shortcutRoots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        };

        var enumOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        foreach (var root in shortcutRoots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)))
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.*", enumOptions)
                    .Where(f => f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".url", StringComparison.OrdinalIgnoreCase));
            }
            catch { continue; }

            foreach (var file in files)
            {
                try
                {
                    var name = Path.GetFileNameWithoutExtension(file).Trim();
                    var lower = name.ToLowerInvariant();
                    if (lower.Contains("uninstall") || lower.Contains("readme") || lower.Contains("support")) continue;

                    var matched = MatchCatalog(catalog, name);
                    if (matched != null && !games.ContainsKey(matched.Name))
                    {
                        games[matched.Name] = new GameItem
                        {
                            Name = matched.Name,
                            ExecutablePath = file,
                            Category = matched.Category,
                            Description = "Detected from shortcut"
                        };
                    }
                }
                catch { }
            }
        }

        // 3. Scan ALL ready drives for common game folders (Games, Riot Games, Epic Games, XboxGames, SteamLibrary)
        var gameFolderNames = new[] { "Games", "Riot Games", "Epic Games", "XboxGames", "SteamLibrary\\steamapps\\common" };
        var parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
        {
            foreach (var sub in gameFolderNames)
            {
                var candidate = Path.Combine(drive.RootDirectory.FullName, sub);
                if (Directory.Exists(candidate)) parents.Add(candidate);
            }
        }

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        foreach (var p in new[] { Path.Combine(pf, "Epic Games"), Path.Combine(pf86, "Epic Games"), Path.Combine(pf, "Riot Games") })
        {
            if (Directory.Exists(p)) parents.Add(p);
        }

        foreach (var parent in parents)
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(parent))
                {
                    var dirName = Path.GetFileName(dir);
                    if (string.IsNullOrWhiteSpace(dirName) || IsIgnored(dirName)) continue;

                    var matched = MatchCatalog(catalog, dirName);
                    var finalName = matched?.Name ?? CleanFolderName(dirName);
                    if (games.ContainsKey(finalName)) continue;

                    var exe = FindGameExecutable(dir, dirName);
                    games[finalName] = new GameItem
                    {
                        Name = finalName,
                        ExecutablePath = exe ?? dir,
                        Category = matched?.Category ?? "PC",
                        Description = $"Found in {parent}"
                    };
                }
            }
            catch { }
        }

        return games.Values.OrderBy(g => g.Name).ToList();
    }

    private static void ScanSteamLibraries(List<PopularGameEntry> catalog, Dictionary<string, GameItem> games)
    {
        var steamLibraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var steam = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
            var steamPath = steam?.GetValue("SteamPath")?.ToString();
            if (!string.IsNullOrWhiteSpace(steamPath))
            {
                steamPath = steamPath.Replace('/', Path.DirectorySeparatorChar);
                steamLibraries.Add(steamPath);

                var vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdfPath))
                {
                    var content = File.ReadAllText(vdfPath);
                    foreach (Match m in Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        var libPath = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (Directory.Exists(libPath)) steamLibraries.Add(libPath);
                    }
                }
            }
        }
        catch { }

        foreach (var lib in steamLibraries)
        {
            var steamApps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(steamApps)) continue;

            // Parse appmanifest_*.acf for exact game names + installdir
            try
            {
                foreach (var acf in Directory.EnumerateFiles(steamApps, "appmanifest_*.acf"))
                {
                    try
                    {
                        var text = File.ReadAllText(acf);
                        var nameMatch = Regex.Match(text, "\"name\"\\s+\"([^\"]+)\"");
                        var dirMatch = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"");
                        if (!nameMatch.Success) continue;

                        var appName = nameMatch.Groups[1].Value.Trim();
                        if (IsIgnored(appName)) continue;

                        var installDir = dirMatch.Success
                            ? Path.Combine(steamApps, "common", dirMatch.Groups[1].Value.Trim())
                            : "";
                        var exe = !string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir)
                            ? FindGameExecutable(installDir, appName)
                            : null;

                        var matched = MatchCatalog(catalog, appName);
                        var finalName = matched?.Name ?? appName;
                        if (!games.ContainsKey(finalName))
                        {
                            games[finalName] = new GameItem
                            {
                                Name = finalName,
                                ExecutablePath = exe ?? (Directory.Exists(installDir) ? installDir : steamApps),
                                Category = matched?.Category ?? "Steam",
                                Description = "Installed Steam game"
                            };
                        }
                    }
                    catch { }
                }
            }
            catch { }

            // Fallback: also check steamapps\common folders directly
            var common = Path.Combine(steamApps, "common");
            if (Directory.Exists(common))
            {
                try
                {
                    foreach (var dir in Directory.EnumerateDirectories(common))
                    {
                        var dirName = Path.GetFileName(dir);
                        if (IsIgnored(dirName)) continue;
                        var matched = MatchCatalog(catalog, dirName);
                        var finalName = matched?.Name ?? dirName;
                        if (games.ContainsKey(finalName)) continue;
                        var exe = FindGameExecutable(dir, dirName);
                        games[finalName] = new GameItem
                        {
                            Name = finalName,
                            ExecutablePath = exe ?? dir,
                            Category = matched?.Category ?? "Steam",
                            Description = "Installed in Steam library"
                        };
                    }
                }
                catch { }
            }
        }
    }

    private static bool IsIgnored(string name)
    {
        var n = name.ToLowerInvariant();
        return IgnoredFolderNames.Any(ig => n.Contains(ig)) || n.Contains("redistributable");
    }

    private static string CleanFolderName(string raw)
    {
        return raw.Replace('_', ' ').Trim();
    }

    private static string? FindGameExecutable(string folder, string hintName)
    {
        try
        {
            var exes = Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                })
                .Where(f =>
                {
                    var n = Path.GetFileName(f).ToLowerInvariant();
                    return !n.Contains("unins") && !n.Contains("crash") && !n.Contains("unitycrashhandler") &&
                           !n.Contains("dxsetup") && !n.Contains("vcredist") && !n.Contains("setup") &&
                           !n.Contains("prereq") && !n.Contains("updater");
                })
                .Take(30)
                .ToList();
            if (exes.Count == 0) return null;

            var cleanHint = hintName.Replace(" ", "").ToLowerInvariant();
            var match = exes.FirstOrDefault(e => Path.GetFileNameWithoutExtension(e).Replace(" ", "").ToLowerInvariant().Contains(cleanHint));
            if (match != null) return match;

            // Prefer top-level exe if present
            var top = exes.FirstOrDefault(e => string.Equals(Path.GetDirectoryName(e), folder, StringComparison.OrdinalIgnoreCase));
            return top ?? exes[0];
        }
        catch { return null; }
    }

    private static PopularGameEntry? MatchCatalog(List<PopularGameEntry> catalog, string name)
    {
        var n = name.ToLowerInvariant();
        foreach (var entry in catalog)
        {
            foreach (var kw in entry.Keywords)
            {
                var k = kw.ToLowerInvariant();
                if (k.Length <= 3)
                {
                    if (n == k || n.StartsWith(k + " ") || n.EndsWith(" " + k) || n.Contains(" " + k + " "))
                        return entry;
                }
                else if (n.Contains(k))
                {
                    return entry;
                }
            }
        }
        return null;
    }
}
