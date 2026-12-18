using System;
using System.IO;
using MYN.Models;

namespace MYN.Services;

public class DownloadsMonitor : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Database _db;

    public string FolderPath { get; }

    public DownloadsMonitor(Database db,string? folder=null)
    {
        _db=db;
        FolderPath=folder??_db.GetSetting("DownloadsFolder",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
        _watcher=new FileSystemWatcher{IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size,EnableRaisingEvents=false};
        if(Directory.Exists(FolderPath))
        {
            _watcher.Path=FolderPath;
            _watcher.Created+=OnChanged;_watcher.Changed+=OnChanged;_watcher.Renamed+=OnRenamed;_watcher.Deleted+=OnDeleted;
            _watcher.EnableRaisingEvents=true;
        }
    }

    private void OnChanged(object sender,FileSystemEventArgs e)=>Record(e.FullPath);
    private void OnRenamed(object sender,RenamedEventArgs e)=>Record(e.FullPath);
    private void OnDeleted(object sender,FileSystemEventArgs e){ }

    public void RefreshExisting()
    {
        if(!Directory.Exists(FolderPath))return;
        foreach(var file in Directory.EnumerateFiles(FolderPath))Record(file);
    }

    private void Record(string path)
    {
        try{if(!File.Exists(path))return;var info=new FileInfo(path);_db.SaveDownload(new DownloadRecord{Name=info.Name,Path=info.FullName,SizeBytes=info.Length,DateChanged=info.LastWriteTime});}catch{}
    }

    public void Dispose()=>_watcher.Dispose();
}
