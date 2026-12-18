using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;
using MYN.Models;

namespace MYN.Services;

public class PopularAppEntry
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Other";
    public List<string> Keywords { get; set; } = new();
    public List<string> Paths { get; set; } = new();
}

public static class AppDiscovery
{
    public static readonly string[] Categories =
    {
        "All", "Development", "Design & Editing", "AI Tools", "Browsers", "Productivity", "Utilities", "Media", "Other"
    };

    private static List<PopularAppEntry> LoadCatalog()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Data", "popular_apps.json");
            if (!File.Exists(path)) return new();
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<PopularAppEntry>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch { return new(); }
    }

    public static List<AppItem> Scan()
    {
        var catalog = LoadCatalog();
        var results = new Dictionary<string, AppItem>(StringComparer.OrdinalIgnoreCase);

        // 1. Direct check for known popular app install paths
        foreach (var entry in catalog)
        {
            foreach (var rawPath in entry.Paths)
            {
                try
                {
                    var expanded = Environment.ExpandEnvironmentVariables(rawPath);
                    if (File.Exists(expanded) && !results.ContainsKey(entry.Name))
                    {
                        results[entry.Name] = new AppItem
                        {
                            Name = entry.Name,
                            ExecutablePath = expanded,
                            Category = entry.Category,
                            IsManual = false
                        };
                        break;
                    }
                }
                catch { }
            }
        }

        // 2. Scan Start Menu shortcuts & match against catalog
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
        };

        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)))
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories); }
            catch { continue; }

            foreach (var file in files)
            {
                try
                {
                    var name = Path.GetFileNameWithoutExtension(file).Trim();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var lower = name.ToLowerInvariant();
                    if (lower.Contains("uninstall") || lower.Contains("readme") || lower.Contains("help") || lower.Contains("license") || lower.Contains("website") || lower.Contains("documentation"))
                        continue;

                    var matched = MatchCatalog(catalog, name, file);
                    var finalName = matched?.Name ?? name;
                    var finalCat = matched?.Category ?? Classify(name);

                    if (!results.ContainsKey(finalName))
                        results[finalName] = new AppItem { Name = finalName, ExecutablePath = file, Category = finalCat, IsManual = false };
                }
                catch { }
            }
        }

        // 3. Scan Registry Uninstall keys & match against catalog
        var regRoots = new[]
        {
            Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall")
        };

        foreach (var root in regRoots)
        {
            if (root == null) continue;
            using (root)
            {
                foreach (var subName in root.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = root.OpenSubKey(subName);
                        var display = sub?.GetValue("DisplayName")?.ToString()?.Trim();
                        if (string.IsNullOrWhiteSpace(display)) continue;
                        var lower = display.ToLowerInvariant();
                        if (lower.Contains("update") || lower.Contains("redistributable") || lower.Contains("sdk") || lower.Contains("runtime") || lower.Contains("driver"))
                            continue;
                        var icon = sub?.GetValue("DisplayIcon")?.ToString()?.Split(',')[0].Trim().Trim('"');
                        if (!string.IsNullOrWhiteSpace(icon) && icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(icon))
                        {
                            var matched = MatchCatalog(catalog, display, icon);
                            var finalName = matched?.Name ?? display;
                            var finalCat = matched?.Category ?? Classify(display);
                            if (!results.ContainsKey(finalName))
                                results[finalName] = new AppItem { Name = finalName, ExecutablePath = icon, Category = finalCat, IsManual = false };
                        }
                    }
                    catch { }
                }
            }
        }

        return results.Values.OrderBy(a => a.Name).ToList();
    }

    private static PopularAppEntry? MatchCatalog(List<PopularAppEntry> catalog, string name, string path)
    {
        var n = name.ToLowerInvariant();
        var p = path.ToLowerInvariant();
        foreach (var entry in catalog)
        {
            foreach (var kw in entry.Keywords)
            {
                var k = kw.ToLowerInvariant();
                if (n.Contains(k) || p.Contains(k))
                    return entry;
            }
        }
        return null;
    }

    public static string Classify(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("code") || n.Contains("visual studio") || n.Contains("terminal") || n.Contains("powershell") || n.Contains("git") || n.Contains("python") || n.Contains("unity") || n.Contains("docker") || n.Contains("node") || n.Contains("android studio") || n.Contains("rider") || n.Contains("pycharm") || n.Contains("intellij") || n.Contains("postman") || n.Contains("sublime") || n.Contains("notepad++") || n.Contains("antigravity"))
            return "Development";
        if (n.Contains("photoshop") || n.Contains("premiere") || n.Contains("illustrator") || n.Contains("after effects") || n.Contains("blender") || n.Contains("figma") || n.Contains("gimp") || n.Contains("canva") || n.Contains("davinci") || n.Contains("lightroom") || n.Contains("capcut") || n.Contains("affinity"))
            return "Design & Editing";
        if (n.Contains("chatgpt") || n.Contains("copilot") || n.Contains("gemini") || n.Contains("claude") || n.Contains("ollama") || n.Contains("lm studio") || n.Contains("perplexity") || n.Contains("ai "))
            return "AI Tools";
        if (n.Contains("chrome") || n.Contains("edge") || n.Contains("firefox") || n.Contains("brave") || n.Contains("opera") || n.Contains("vivaldi") || n.Contains("arc"))
            return "Browsers";
        if (n.Contains("word") || n.Contains("excel") || n.Contains("powerpoint") || n.Contains("outlook") || n.Contains("onenote") || n.Contains("teams") || n.Contains("notion") || n.Contains("obsidian") || n.Contains("slack") || n.Contains("discord") || n.Contains("zoom") || n.Contains("acrobat") || n.Contains("office"))
            return "Productivity";
        if (n.Contains("vlc") || n.Contains("spotify") || n.Contains("media") || n.Contains("music") || n.Contains("video") || n.Contains("obs") || n.Contains("audacity") || n.Contains("itunes") || n.Contains("mpv"))
            return "Media";
        if (n.Contains("7-zip") || n.Contains("winrar") || n.Contains("steam") || n.Contains("epic") || n.Contains("powertoys") || n.Contains("everything") || n.Contains("nvidia") || n.Contains("amd") || n.Contains("calc") || n.Contains("task manager") || n.Contains("explorer"))
            return "Utilities";
        return "Other";
    }
}
