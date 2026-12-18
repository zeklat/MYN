using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using MYN.Models;

namespace MYN.Services;

public static class AppDiscovery
{
    public static List<AppItem> Scan()
    {
        var results = new Dictionary<string, AppItem>(StringComparer.OrdinalIgnoreCase);
        var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) };
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
            {
                try
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!results.ContainsKey(name)) results[name] = new AppItem { Name=name, ExecutablePath=file, Category=Classify(name), IsManual=false };
                }
                catch { }
            }
        }

        foreach(var root in new[]{Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall")})
        {
            if(root==null)continue;
            foreach(var subName in root.GetSubKeyNames())
            {
                try
                {
                    using var sub=root.OpenSubKey(subName);
                    var display=sub?.GetValue("DisplayName")?.ToString()?.Trim();
                    if(string.IsNullOrWhiteSpace(display))continue;
                    var icon=sub?.GetValue("DisplayIcon")?.ToString()?.Split(',')[0].Trim().Trim('"');
                    if(!string.IsNullOrWhiteSpace(icon)&&File.Exists(icon)&&!results.ContainsKey(display))
                        results[display]=new AppItem{Name=display,ExecutablePath=icon,Category=Classify(display),IsManual=false};
                }catch{}
            }
            root.Dispose();
        }
        return results.Values.Where(a=>!string.IsNullOrWhiteSpace(a.Name)).OrderBy(a=>a.Name).ToList();
    }

    public static string Classify(string name)
    {
        var n=name.ToLowerInvariant();
        if(n.Contains("code")||n.Contains("visual studio")||n.Contains("terminal")||n.Contains("git")||n.Contains("python")||n.Contains("unity")||n.Contains("docker"))return "Development";
        if(n.Contains("photoshop")||n.Contains("premiere")||n.Contains("illustrator")||n.Contains("blender")||n.Contains("figma")||n.Contains("gimp")||n.Contains("canva"))return "Design & Editing";
        if(n.Contains("chatgpt")||n.Contains("copilot")||n.Contains("gemini")||n.Contains("ai "))return "AI Tools";
        if(n.Contains("chrome")||n.Contains("edge")||n.Contains("firefox")||n.Contains("brave")||n.Contains("opera"))return "Browsers";
        if(n.Contains("word")||n.Contains("excel")||n.Contains("outlook")||n.Contains("onenote")||n.Contains("teams")||n.Contains("notion"))return "Productivity";
        if(n.Contains("vlc")||n.Contains("spotify")||n.Contains("media")||n.Contains("music")||n.Contains("video")||n.Contains("powerdvd"))return "Media";
        if(n.Contains("steam")||n.Contains("epic")||n.Contains("game"))return "Utilities";
        return "Other";
    }
}
