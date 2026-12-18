using System;
using System.IO;
using MYN.Models;

namespace MYN.Services;

public class DownloadsMonitor : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Database _db;

    public string FolderPath { get; private set; }
    public event Action? DownloadsChanged;

    public DownloadsMonitor(Database db, string? folder = null)
    {
        _db = db;
        var defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var saved = _db.GetSetting("DownloadsFolder", "");
        FolderPath = !string.IsNullOrWhiteSpace(folder) ? folder : (!string.IsNullOrWhiteSpace(saved) && Directory.Exists(saved) ? saved : defaultFolder);

        _watcher = new FileSystemWatcher
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = false
        };
        _watcher.Created += OnChanged;
        _watcher.Changed += OnChanged;
        _watcher.Renamed += OnRenamed;
        _watcher.Deleted += OnDeleted;

        StartWatcher();
    }

    private void StartWatcher()
    {
        try
        {
            _watcher.EnableRaisingEvents = false;
            if (Directory.Exists(FolderPath))
            {
                _watcher.Path = FolderPath;
                _watcher.EnableRaisingEvents = true;
            }
        }
        catch { }
    }

    public void ChangeFolder(string newFolder)
    {
        if (!Directory.Exists(newFolder)) return;
        FolderPath = newFolder;
        _db.SetSetting("DownloadsFolder", newFolder);
        StartWatcher();
        RefreshExisting();
    }

    private void OnChanged(object sender, FileSystemEventArgs e)
    {
        Record(e.FullPath);
        DownloadsChanged?.Invoke();
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        try { _db.DeleteDownloadByPath(e.OldFullPath); } catch { }
        Record(e.FullPath);
        DownloadsChanged?.Invoke();
    }

    private void OnDeleted(object sender, FileSystemEventArgs e)
    {
        try { _db.DeleteDownloadByPath(e.FullPath); } catch { }
        DownloadsChanged?.Invoke();
    }

    public void RefreshExisting()
    {
        try { _db.SyncDownloads(FolderPath); } catch { }
    }

    private void Record(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            var info = new FileInfo(path);
            _db.UpsertDownload(new DownloadRecord
            {
                Name = info.Name,
                Path = info.FullName,
                SizeBytes = info.Length,
                DateChanged = info.LastWriteTime
            });
        }
        catch { }
    }

    public void Dispose() => _watcher.Dispose();
}
