using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;
using MYN.Models;

namespace MYN.Services;

public class Database
{
    public readonly string DatabasePath;
    private readonly string _connectionString;

    public Database()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYN");
        Directory.CreateDirectory(root);
        DatabasePath = Path.Combine(root, "myn.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = DatabasePath }.ToString();
        Initialize();
    }

    private SqliteConnection Open() => new(_connectionString);
    private void Initialize()
    {
        using var db = Open(); db.Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS Apps(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,ExecutablePath TEXT,IconPath TEXT,Category TEXT,IsFavorite INTEGER,IsHidden INTEGER,IsManual INTEGER,LastOpened TEXT);
CREATE TABLE IF NOT EXISTS Games(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,ExecutablePath TEXT,IconPath TEXT,Category TEXT,Description TEXT,IsFavorite INTEGER,LastOpened TEXT);
CREATE TABLE IF NOT EXISTS Projects(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Description TEXT,Category TEXT,FolderPath TEXT,IconPath TEXT,Status TEXT,IsPinned INTEGER,CreatedAt TEXT,LastOpened TEXT);
CREATE TABLE IF NOT EXISTS Tasks(Id INTEGER PRIMARY KEY AUTOINCREMENT,Title TEXT NOT NULL,Description TEXT,IsCompleted INTEGER,Priority TEXT,Category TEXT,CreatedAt TEXT,DueDate TEXT);
CREATE TABLE IF NOT EXISTS Notes(Id INTEGER PRIMARY KEY AUTOINCREMENT,Title TEXT NOT NULL,Content TEXT,IsPinned INTEGER,CreatedAt TEXT,ModifiedAt TEXT);
CREATE TABLE IF NOT EXISTS Collections(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Description TEXT,IsPinned INTEGER);
CREATE TABLE IF NOT EXISTS FolderShortcuts(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Path TEXT,IsDefault INTEGER);
CREATE TABLE IF NOT EXISTS Settings(Key TEXT PRIMARY KEY,Value TEXT);
CREATE TABLE IF NOT EXISTS UsageSessions(Id INTEGER PRIMARY KEY AUTOINCREMENT,AppName TEXT NOT NULL,ExecutablePath TEXT,Category TEXT,StartTime TEXT NOT NULL,EndTime TEXT NOT NULL,DurationSeconds INTEGER NOT NULL);
CREATE INDEX IF NOT EXISTS IX_UsageSessions_StartTime ON UsageSessions(StartTime);
CREATE TABLE IF NOT EXISTS ClipboardEntries(Id INTEGER PRIMARY KEY AUTOINCREMENT,Text TEXT NOT NULL,CopiedAt TEXT NOT NULL,IsPinned INTEGER NOT NULL DEFAULT 0);
CREATE INDEX IF NOT EXISTS IX_ClipboardEntries_CopiedAt ON ClipboardEntries(CopiedAt);
CREATE TABLE IF NOT EXISTS DownloadRecords(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Path TEXT NOT NULL,SizeBytes INTEGER NOT NULL,DateChanged TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS IX_DownloadRecords_DateChanged ON DownloadRecords(DateChanged);
CREATE TABLE IF NOT EXISTS StartupEntries(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Command TEXT,Location TEXT,Enabled INTEGER NOT NULL DEFAULT 1,IsReadOnly INTEGER NOT NULL DEFAULT 0);";
        cmd.ExecuteNonQuery();
    }

    public List<T> Query<T>(string sql, Func<SqliteDataReader,T> map)
    { var result = new List<T>(); using var db=Open(); db.Open(); using var cmd=db.CreateCommand(); cmd.CommandText=sql; using var r=cmd.ExecuteReader(); while(r.Read()) result.Add(map(r)); return result; }
    public void Execute(string sql, Action<SqliteParameterCollection>? parameters=null)
    { using var db=Open(); db.Open(); using var cmd=db.CreateCommand(); cmd.CommandText=sql; parameters?.Invoke(cmd.Parameters); cmd.ExecuteNonQuery(); }

    public List<TaskItem> GetTasks() => Query("SELECT * FROM Tasks ORDER BY IsCompleted, DueDate, CreatedAt DESC", r => new TaskItem { Id=r.GetInt32(0),Title=r.GetString(1),Description=r.IsDBNull(2)?"":r.GetString(2),IsCompleted=r.GetInt32(3)==1,Priority=r.GetString(4),Category=r.GetString(5),CreatedAt=r.GetString(6)==null?DateTime.Now:DateTime.Parse(r.GetString(6)),DueDate=r.IsDBNull(7)||string.IsNullOrEmpty(r.GetString(7))?null:DateTime.Parse(r.GetString(7)) });
    public void SaveTask(TaskItem t) { Execute(@"INSERT INTO Tasks(Title,Description,IsCompleted,Priority,Category,CreatedAt,DueDate) VALUES($title,$desc,$done,$priority,$category,$created,$due);", p => { p.AddWithValue("$title",t.Title);p.AddWithValue("$desc",t.Description);p.AddWithValue("$done",t.IsCompleted?1:0);p.AddWithValue("$priority",t.Priority);p.AddWithValue("$category",t.Category);p.AddWithValue("$created",t.CreatedAt.ToString("o"));p.AddWithValue("$due",t.DueDate?.ToString("o") ?? "");}); }
    public void DeleteTask(int id) => Execute("DELETE FROM Tasks WHERE Id=$id", p => p.AddWithValue("$id",id));

    public List<NoteItem> GetNotes() => Query("SELECT * FROM Notes ORDER BY ModifiedAt DESC", r => new NoteItem { Id=r.GetInt32(0),Title=r.GetString(1),Content=r.IsDBNull(2)?"":r.GetString(2),IsPinned=r.GetInt32(3)==1,CreatedAt=DateTime.Parse(r.GetString(4)),ModifiedAt=DateTime.Parse(r.GetString(5)) });
    public void SaveNote(NoteItem n) { Execute(@"INSERT INTO Notes(Title,Content,IsPinned,CreatedAt,ModifiedAt) VALUES($title,$content,$pin,$created,$modified);", p => { p.AddWithValue("$title",n.Title);p.AddWithValue("$content",n.Content);p.AddWithValue("$pin",n.IsPinned?1:0);p.AddWithValue("$created",n.CreatedAt.ToString("o"));p.AddWithValue("$modified",n.ModifiedAt.ToString("o"));}); }
    public void DeleteNote(int id) => Execute("DELETE FROM Notes WHERE Id=$id", p => p.AddWithValue("$id",id));

    public List<ProjectItem> GetProjects() => Query("SELECT * FROM Projects ORDER BY IsPinned DESC, Name", r => new ProjectItem { Id=r.GetInt32(0),Name=r.GetString(1),Description=r.IsDBNull(2)?"":r.GetString(2),Category=r.GetString(3),FolderPath=r.IsDBNull(4)?"":r.GetString(4),IconPath=r.IsDBNull(5)?"":r.GetString(5),Status=r.GetString(6),IsPinned=r.GetInt32(7)==1,CreatedAt=DateTime.Parse(r.GetString(8)),LastOpened=r.IsDBNull(9)?null:DateTime.Parse(r.GetString(9)) });
    public void SaveProject(ProjectItem pitem) => Execute(@"INSERT INTO Projects(Name,Description,Category,FolderPath,IconPath,Status,IsPinned,CreatedAt,LastOpened) VALUES($name,$desc,$category,$folder,$icon,$status,$pin,$created,$opened);", p=>{p.AddWithValue("$name",pitem.Name);p.AddWithValue("$desc",pitem.Description);p.AddWithValue("$category",pitem.Category);p.AddWithValue("$folder",pitem.FolderPath);p.AddWithValue("$icon",pitem.IconPath);p.AddWithValue("$status",pitem.Status);p.AddWithValue("$pin",pitem.IsPinned?1:0);p.AddWithValue("$created",pitem.CreatedAt.ToString("o"));p.AddWithValue("$opened",pitem.LastOpened?.ToString("o") ?? "");});
    public void DeleteProject(int id) => Execute("DELETE FROM Projects WHERE Id=$id", p=>p.AddWithValue("$id",id));

    public List<AppItem> GetApps() => Query("SELECT * FROM Apps WHERE IsHidden=0 ORDER BY Name", r=>new AppItem{Id=r.GetInt32(0),Name=r.GetString(1),ExecutablePath=r.IsDBNull(2)?"":r.GetString(2),IconPath=r.IsDBNull(3)?"":r.GetString(3),Category=r.IsDBNull(4)?"Other":r.GetString(4),IsFavorite=r.GetInt32(5)==1,IsHidden=r.GetInt32(6)==1,IsManual=r.GetInt32(7)==1,LastOpened=r.IsDBNull(8)?null:DateTime.Parse(r.GetString(8))});
    public void SaveApp(AppItem a)=>Execute(@"INSERT OR IGNORE INTO Apps(Name,ExecutablePath,IconPath,Category,IsFavorite,IsHidden,IsManual,LastOpened) VALUES($name,$exe,$icon,$cat,$fav,$hidden,$manual,$opened);",p=>{p.AddWithValue("$name",a.Name);p.AddWithValue("$exe",a.ExecutablePath);p.AddWithValue("$icon",a.IconPath);p.AddWithValue("$cat",a.Category);p.AddWithValue("$fav",a.IsFavorite?1:0);p.AddWithValue("$hidden",a.IsHidden?1:0);p.AddWithValue("$manual",a.IsManual?1:0);p.AddWithValue("$opened",a.LastOpened?.ToString("o") ?? "");});

    public List<GameItem> GetGames() => Query("SELECT * FROM Games ORDER BY Name",r=>new GameItem{Id=r.GetInt32(0),Name=r.GetString(1),ExecutablePath=r.IsDBNull(2)?"":r.GetString(2),IconPath=r.IsDBNull(3)?"":r.GetString(3),Category=r.IsDBNull(4)?"Other":r.GetString(4),Description=r.IsDBNull(5)?"":r.GetString(5),IsFavorite=r.GetInt32(6)==1,LastOpened=r.IsDBNull(7)?null:DateTime.Parse(r.GetString(7))});
    public void SaveGame(GameItem g)=>Execute(@"INSERT INTO Games(Name,ExecutablePath,IconPath,Category,Description,IsFavorite,LastOpened) VALUES($name,$exe,$icon,$cat,$desc,$fav,$opened);",p=>{p.AddWithValue("$name",g.Name);p.AddWithValue("$exe",g.ExecutablePath);p.AddWithValue("$icon",g.IconPath);p.AddWithValue("$cat",g.Category);p.AddWithValue("$desc",g.Description);p.AddWithValue("$fav",g.IsFavorite?1:0);p.AddWithValue("$opened",g.LastOpened?.ToString("o") ?? "");});

    public List<CollectionItem> GetCollections()=>Query("SELECT * FROM Collections ORDER BY Name",r=>new CollectionItem{Id=r.GetInt32(0),Name=r.GetString(1),Description=r.IsDBNull(2)?"":r.GetString(2),IsPinned=r.GetInt32(3)==1});
    public void SaveCollection(CollectionItem c)=>Execute("INSERT INTO Collections(Name,Description,IsPinned) VALUES($name,$desc,$pin);",p=>{p.AddWithValue("$name",c.Name);p.AddWithValue("$desc",c.Description);p.AddWithValue("$pin",c.IsPinned?1:0);});

    public List<FolderShortcut> GetFolders()=>Query("SELECT * FROM FolderShortcuts ORDER BY IsDefault DESC, Name",r=>new FolderShortcut{Id=r.GetInt32(0),Name=r.GetString(1),Path=r.IsDBNull(2)?"":r.GetString(2),IsDefault=r.GetInt32(3)==1});
    public void SaveFolder(FolderShortcut f)=>Execute("INSERT OR IGNORE INTO FolderShortcuts(Name,Path,IsDefault) VALUES($name,$path,$default);",p=>{p.AddWithValue("$name",f.Name);p.AddWithValue("$path",f.Path);p.AddWithValue("$default",f.IsDefault?1:0);});

    public string GetSetting(string key,string defaultValue="")
    { using var db=Open();db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT Value FROM Settings WHERE Key=$key LIMIT 1";cmd.Parameters.AddWithValue("$key",key);var value=cmd.ExecuteScalar();return value?.ToString()??defaultValue; }
    public void SetSetting(string key,string value)=>Execute("INSERT INTO Settings(Key,Value) VALUES($key,$value) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value",p=>{p.AddWithValue("$key",key);p.AddWithValue("$value",value);});

    public void SaveUsageSession(UsageSession s)=>Execute("INSERT INTO UsageSessions(AppName,ExecutablePath,Category,StartTime,EndTime,DurationSeconds) VALUES($app,$path,$cat,$start,$end,$duration)",p=>{p.AddWithValue("$app",s.AppName);p.AddWithValue("$path",s.ExecutablePath);p.AddWithValue("$cat",s.Category);p.AddWithValue("$start",s.StartTime.ToString("o"));p.AddWithValue("$end",s.EndTime.ToString("o"));p.AddWithValue("$duration",s.DurationSeconds);});
    public List<UsageSession> GetUsageSessions(DateTime from,DateTime to)
    { var result=new List<UsageSession>();using var db=Open();db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT Id,AppName,ExecutablePath,Category,StartTime,EndTime,DurationSeconds FROM UsageSessions WHERE StartTime>= $from AND StartTime<$to ORDER BY StartTime DESC LIMIT 500";cmd.Parameters.AddWithValue("$from",from.ToString("o"));cmd.Parameters.AddWithValue("$to",to.ToString("o"));using var r=cmd.ExecuteReader();while(r.Read())result.Add(new UsageSession{Id=r.GetInt32(0),AppName=r.GetString(1),ExecutablePath=r.IsDBNull(2)?"":r.GetString(2),Category=r.IsDBNull(3)?"Other":r.GetString(3),StartTime=DateTime.Parse(r.GetString(4)),EndTime=DateTime.Parse(r.GetString(5)),DurationSeconds=r.GetInt32(6)});return result; }

    public void SaveClipboardEntry(ClipboardEntry e)=>Execute("INSERT INTO ClipboardEntries(Text,CopiedAt,IsPinned) VALUES($text,$copied,$pin)",p=>{p.AddWithValue("$text",e.Text);p.AddWithValue("$copied",e.CopiedAt.ToString("o"));p.AddWithValue("$pin",e.IsPinned?1:0);});
    public List<ClipboardEntry> GetClipboardEntries(int limit=200)=>Query($"SELECT Id,Text,CopiedAt,IsPinned FROM ClipboardEntries ORDER BY IsPinned DESC,CopiedAt DESC LIMIT {Math.Clamp(limit,1,1000)}",r=>new ClipboardEntry{Id=r.GetInt32(0),Text=r.GetString(1),CopiedAt=DateTime.Parse(r.GetString(2)),IsPinned=r.GetInt32(3)==1});
    public void DeleteClipboardEntry(int id)=>Execute("DELETE FROM ClipboardEntries WHERE Id=$id",p=>p.AddWithValue("$id",id));
    public void ClearClipboard()=>Execute("DELETE FROM ClipboardEntries WHERE IsPinned=0");
    public void SetClipboardPinned(int id,bool pinned)=>Execute("UPDATE ClipboardEntries SET IsPinned=$pin WHERE Id=$id",p=>{p.AddWithValue("$pin",pinned?1:0);p.AddWithValue("$id",id);});

    public void SaveDownload(DownloadRecord d)=>Execute("INSERT INTO DownloadRecords(Name,Path,SizeBytes,DateChanged) VALUES($name,$path,$size,$date)",p=>{p.AddWithValue("$name",d.Name);p.AddWithValue("$path",d.Path);p.AddWithValue("$size",d.SizeBytes);p.AddWithValue("$date",d.DateChanged.ToString("o"));});
    public List<DownloadRecord> GetDownloads()=>Query("SELECT Id,Name,Path,SizeBytes,DateChanged FROM DownloadRecords ORDER BY DateChanged DESC LIMIT 500",r=>new DownloadRecord{Id=r.GetInt32(0),Name=r.GetString(1),Path=r.GetString(2),SizeBytes=r.GetInt64(3),DateChanged=DateTime.Parse(r.GetString(4))});
    
    public void SaveStartupEntries(List<StartupEntry> entries)
    { Execute("DELETE FROM StartupEntries"); foreach(var s in entries)Execute("INSERT INTO StartupEntries(Name,Command,Location,Enabled,IsReadOnly) VALUES($name,$command,$location,$enabled,$readonly)",p=>{p.AddWithValue("$name",s.Name);p.AddWithValue("$command",s.Command);p.AddWithValue("$location",s.Location);p.AddWithValue("$enabled",s.Enabled?1:0);p.AddWithValue("$readonly",s.IsReadOnly?1:0);}); }
    public List<StartupEntry> GetStartupEntries()=>Query("SELECT Id,Name,Command,Location,Enabled,IsReadOnly FROM StartupEntries ORDER BY Name",r=>new StartupEntry{Id=r.GetInt32(0),Name=r.GetString(1),Command=r.IsDBNull(2)?"":r.GetString(2),Location=r.IsDBNull(3)?"":r.GetString(3),Enabled=r.GetInt32(4)==1,IsReadOnly=r.GetInt32(5)==1});
}
