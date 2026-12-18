using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using MYN.Models;

namespace MYN.Services;

public class Database
{
    public readonly string DatabasePath;
    private readonly string _connectionString;
    private readonly object _lock = new();

    public Database()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYN");
        Directory.CreateDirectory(root);
        DatabasePath = Path.Combine(root, "myn.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        Initialize();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private static DateTime ParseDate(string? s, DateTime fallback)
        => !string.IsNullOrWhiteSpace(s) && DateTime.TryParse(s, out var d) ? d : fallback;

    private static DateTime? ParseNullableDate(string? s)
        => !string.IsNullOrWhiteSpace(s) && DateTime.TryParse(s, out var d) ? d : null;

    private void Initialize()
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"
PRAGMA journal_mode=WAL;
PRAGMA busy_timeout=5000;
CREATE TABLE IF NOT EXISTS Apps(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,ExecutablePath TEXT,IconPath TEXT,Category TEXT,IsFavorite INTEGER NOT NULL DEFAULT 0,IsHidden INTEGER NOT NULL DEFAULT 0,IsManual INTEGER NOT NULL DEFAULT 0,LastOpened TEXT);
CREATE TABLE IF NOT EXISTS Games(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,ExecutablePath TEXT,IconPath TEXT,Category TEXT,Description TEXT,IsFavorite INTEGER NOT NULL DEFAULT 0,LastOpened TEXT);
CREATE TABLE IF NOT EXISTS Projects(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Description TEXT,Category TEXT,FolderPath TEXT,IconPath TEXT,Status TEXT,IsPinned INTEGER NOT NULL DEFAULT 0,CreatedAt TEXT,LastOpened TEXT);
CREATE TABLE IF NOT EXISTS Tasks(Id INTEGER PRIMARY KEY AUTOINCREMENT,Title TEXT NOT NULL,Description TEXT,IsCompleted INTEGER NOT NULL DEFAULT 0,Priority TEXT,Category TEXT,CreatedAt TEXT,DueDate TEXT);
CREATE TABLE IF NOT EXISTS Notes(Id INTEGER PRIMARY KEY AUTOINCREMENT,Title TEXT NOT NULL,Content TEXT,IsPinned INTEGER NOT NULL DEFAULT 0,CreatedAt TEXT,ModifiedAt TEXT);
CREATE TABLE IF NOT EXISTS Collections(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Description TEXT,IsPinned INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS CollectionEntries(Id INTEGER PRIMARY KEY AUTOINCREMENT,CollectionId INTEGER NOT NULL,ItemType TEXT NOT NULL,Title TEXT NOT NULL,Path TEXT,RefId INTEGER NOT NULL DEFAULT 0);
CREATE INDEX IF NOT EXISTS IX_CollectionEntries_CollectionId ON CollectionEntries(CollectionId);
CREATE TABLE IF NOT EXISTS FolderShortcuts(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Path TEXT NOT NULL,IsDefault INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS Settings(Key TEXT PRIMARY KEY,Value TEXT);
CREATE TABLE IF NOT EXISTS UsageSessions(Id INTEGER PRIMARY KEY AUTOINCREMENT,AppName TEXT NOT NULL,ExecutablePath TEXT,Category TEXT,StartTime TEXT NOT NULL,EndTime TEXT NOT NULL,DurationSeconds INTEGER NOT NULL);
CREATE INDEX IF NOT EXISTS IX_UsageSessions_StartTime ON UsageSessions(StartTime);
CREATE TABLE IF NOT EXISTS ClipboardEntries(Id INTEGER PRIMARY KEY AUTOINCREMENT,Text TEXT NOT NULL,CopiedAt TEXT NOT NULL,IsPinned INTEGER NOT NULL DEFAULT 0);
CREATE INDEX IF NOT EXISTS IX_ClipboardEntries_CopiedAt ON ClipboardEntries(CopiedAt);
CREATE TABLE IF NOT EXISTS DownloadRecords(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Path TEXT NOT NULL,SizeBytes INTEGER NOT NULL,DateChanged TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS IX_DownloadRecords_DateChanged ON DownloadRecords(DateChanged);
CREATE TABLE IF NOT EXISTS StartupEntries(Id INTEGER PRIMARY KEY AUTOINCREMENT,Name TEXT NOT NULL,Command TEXT,Location TEXT,Enabled INTEGER NOT NULL DEFAULT 1,IsReadOnly INTEGER NOT NULL DEFAULT 0);";
            cmd.ExecuteNonQuery();

            // Seed default folder shortcuts once if empty
            using var countCmd = db.CreateCommand();
            countCmd.CommandText = "SELECT COUNT(*) FROM FolderShortcuts WHERE IsDefault=1";
            var defaultCount = Convert.ToInt32(countCmd.ExecuteScalar());
            if (defaultCount == 0)
            {
                SeedDefaultFolders(db);
            }
        }
    }

    private static void SeedDefaultFolders(SqliteConnection db)
    {
        var defaults = GetDefaultSystemFolders();
        using var tx = db.BeginTransaction();
        foreach (var (name, path) in defaults)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO FolderShortcuts(Name,Path,IsDefault) VALUES($name,$path,1)";
            cmd.Parameters.AddWithValue("$name", name);
            cmd.Parameters.AddWithValue("$path", path);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public int EnsureDefaultSystemFolders()
    {
        int added = 0;
        var defaults = GetDefaultSystemFolders();
        lock (_lock)
        {
            using var db = Open();
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var check = db.CreateCommand())
            {
                check.CommandText = "SELECT Path FROM FolderShortcuts";
                using var r = check.ExecuteReader();
                while (r.Read()) existing.Add(r.GetString(0).TrimEnd('\\', '/'));
            }
            using var tx = db.BeginTransaction();
            foreach (var (name, path) in defaults)
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
                var normalized = path.TrimEnd('\\', '/');
                if (existing.Contains(normalized)) continue;
                existing.Add(normalized);
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO FolderShortcuts(Name,Path,IsDefault) VALUES($name,$path,1)";
                cmd.Parameters.AddWithValue("$name", name);
                cmd.Parameters.AddWithValue("$path", path);
                cmd.ExecuteNonQuery();
                added++;
            }
            tx.Commit();
        }
        return added;
    }

    private static List<(string Name, string Path)> GetDefaultSystemFolders()
    {
        var list = new List<(string Name, string Path)>
        {
            ("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.Desktop)),
            ("Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")),
            ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            ("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
            ("Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)),
            ("Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)),
            ("User Home", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            ("Program Files", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)),
            ("Program Files (x86)", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86))
        };

        try
        {
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
            {
                var label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Disk" : drive.VolumeLabel;
                list.Add(($"{label} ({drive.Name.TrimEnd('\\')})", drive.RootDirectory.FullName));

                var gamesDir = Path.Combine(drive.RootDirectory.FullName, "Games");
                if (Directory.Exists(gamesDir))
                    list.Add(($"Games ({drive.Name.TrimEnd('\\')})", gamesDir));
            }
        }
        catch { }

        try
        {
            using var steam = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
            var steamPath = steam?.GetValue("SteamPath")?.ToString()?.Replace('/', Path.DirectorySeparatorChar);
            if (!string.IsNullOrWhiteSpace(steamPath))
            {
                var common = Path.Combine(steamPath, "steamapps", "common");
                if (Directory.Exists(common))
                    list.Add(("Steam Games", common));
            }
        }
        catch { }

        return list;
    }

    public List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, Action<SqliteParameterCollection>? parameters = null)
    {
        var result = new List<T>();
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = sql;
            parameters?.Invoke(cmd.Parameters);
            using var r = cmd.ExecuteReader();
            while (r.Read()) result.Add(map(r));
        }
        return result;
    }

    public void Execute(string sql, Action<SqliteParameterCollection>? parameters = null)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = sql;
            parameters?.Invoke(cmd.Parameters);
            cmd.ExecuteNonQuery();
        }
    }

    // ─── Apps ────────────────────────────────────────────────────────────────────
    public List<AppItem> GetApps(bool includeHidden = false)
    {
        var sql = includeHidden
            ? "SELECT Id,Name,ExecutablePath,IconPath,Category,IsFavorite,IsHidden,IsManual,LastOpened FROM Apps ORDER BY IsFavorite DESC, Name"
            : "SELECT Id,Name,ExecutablePath,IconPath,Category,IsFavorite,IsHidden,IsManual,LastOpened FROM Apps WHERE IsHidden=0 ORDER BY IsFavorite DESC, Name";
        return Query(sql, r => new AppItem
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            ExecutablePath = r.IsDBNull(2) ? "" : r.GetString(2),
            IconPath = r.IsDBNull(3) ? "" : r.GetString(3),
            Category = r.IsDBNull(4) ? "Other" : r.GetString(4),
            IsFavorite = r.GetInt32(5) == 1,
            IsHidden = r.GetInt32(6) == 1,
            IsManual = r.GetInt32(7) == 1,
            LastOpened = r.IsDBNull(8) ? null : ParseNullableDate(r.GetString(8))
        });
    }

    public void SaveApp(AppItem a) => Execute(
        @"INSERT INTO Apps(Name,ExecutablePath,IconPath,Category,IsFavorite,IsHidden,IsManual,LastOpened)
          VALUES($name,$exe,$icon,$cat,$fav,$hidden,$manual,$opened);",
        p =>
        {
            p.AddWithValue("$name", a.Name);
            p.AddWithValue("$exe", a.ExecutablePath);
            p.AddWithValue("$icon", a.IconPath);
            p.AddWithValue("$cat", a.Category);
            p.AddWithValue("$fav", a.IsFavorite ? 1 : 0);
            p.AddWithValue("$hidden", a.IsHidden ? 1 : 0);
            p.AddWithValue("$manual", a.IsManual ? 1 : 0);
            p.AddWithValue("$opened", a.LastOpened?.ToString("o") ?? "");
        });

    public void SaveAppsBulk(IEnumerable<AppItem> apps)
    {
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var check = db.CreateCommand())
            {
                check.Transaction = tx;
                check.CommandText = "SELECT Name FROM Apps";
                using var r = check.ExecuteReader();
                while (r.Read()) existing.Add(r.GetString(0));
            }
            foreach (var a in apps)
            {
                if (existing.Contains(a.Name)) continue;
                existing.Add(a.Name);
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO Apps(Name,ExecutablePath,IconPath,Category,IsFavorite,IsHidden,IsManual,LastOpened)
                                    VALUES($name,$exe,$icon,$cat,$fav,$hidden,$manual,$opened);";
                cmd.Parameters.AddWithValue("$name", a.Name);
                cmd.Parameters.AddWithValue("$exe", a.ExecutablePath);
                cmd.Parameters.AddWithValue("$icon", a.IconPath);
                cmd.Parameters.AddWithValue("$cat", a.Category);
                cmd.Parameters.AddWithValue("$fav", a.IsFavorite ? 1 : 0);
                cmd.Parameters.AddWithValue("$hidden", a.IsHidden ? 1 : 0);
                cmd.Parameters.AddWithValue("$manual", a.IsManual ? 1 : 0);
                cmd.Parameters.AddWithValue("$opened", a.LastOpened?.ToString("o") ?? "");
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void UpdateApp(AppItem a) => Execute(
        @"UPDATE Apps SET Name=$name,ExecutablePath=$exe,Category=$cat,IsFavorite=$fav,IsHidden=$hidden,LastOpened=$opened WHERE Id=$id",
        p =>
        {
            p.AddWithValue("$id", a.Id);
            p.AddWithValue("$name", a.Name);
            p.AddWithValue("$exe", a.ExecutablePath);
            p.AddWithValue("$cat", a.Category);
            p.AddWithValue("$fav", a.IsFavorite ? 1 : 0);
            p.AddWithValue("$hidden", a.IsHidden ? 1 : 0);
            p.AddWithValue("$opened", a.LastOpened?.ToString("o") ?? "");
        });

    public void MarkAppOpened(int id) => Execute(
        "UPDATE Apps SET LastOpened=$opened WHERE Id=$id",
        p => { p.AddWithValue("$id", id); p.AddWithValue("$opened", DateTime.Now.ToString("o")); });

    public void DeleteApp(int id) => Execute("DELETE FROM Apps WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Games ───────────────────────────────────────────────────────────────────
    public List<GameItem> GetGames() => Query(
        "SELECT Id,Name,ExecutablePath,IconPath,Category,Description,IsFavorite,LastOpened FROM Games ORDER BY IsFavorite DESC, Name",
        r => new GameItem
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            ExecutablePath = r.IsDBNull(2) ? "" : r.GetString(2),
            IconPath = r.IsDBNull(3) ? "" : r.GetString(3),
            Category = r.IsDBNull(4) ? "Other" : r.GetString(4),
            Description = r.IsDBNull(5) ? "" : r.GetString(5),
            IsFavorite = r.GetInt32(6) == 1,
            LastOpened = r.IsDBNull(7) ? null : ParseNullableDate(r.GetString(7))
        });

    public void SaveGame(GameItem g) => Execute(
        @"INSERT INTO Games(Name,ExecutablePath,IconPath,Category,Description,IsFavorite,LastOpened)
          VALUES($name,$exe,$icon,$cat,$desc,$fav,$opened);",
        p =>
        {
            p.AddWithValue("$name", g.Name);
            p.AddWithValue("$exe", g.ExecutablePath);
            p.AddWithValue("$icon", g.IconPath);
            p.AddWithValue("$cat", g.Category);
            p.AddWithValue("$desc", g.Description);
            p.AddWithValue("$fav", g.IsFavorite ? 1 : 0);
            p.AddWithValue("$opened", g.LastOpened?.ToString("o") ?? "");
        });

    public void SaveGamesBulk(IEnumerable<GameItem> games)
    {
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var check = db.CreateCommand())
            {
                check.Transaction = tx;
                check.CommandText = "SELECT Name FROM Games";
                using var r = check.ExecuteReader();
                while (r.Read()) existing.Add(r.GetString(0));
            }
            foreach (var g in games)
            {
                if (existing.Contains(g.Name)) continue;
                existing.Add(g.Name);
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO Games(Name,ExecutablePath,IconPath,Category,Description,IsFavorite,LastOpened)
                                    VALUES($name,$exe,$icon,$cat,$desc,$fav,$opened);";
                cmd.Parameters.AddWithValue("$name", g.Name);
                cmd.Parameters.AddWithValue("$exe", g.ExecutablePath);
                cmd.Parameters.AddWithValue("$icon", g.IconPath);
                cmd.Parameters.AddWithValue("$cat", g.Category);
                cmd.Parameters.AddWithValue("$desc", g.Description);
                cmd.Parameters.AddWithValue("$fav", g.IsFavorite ? 1 : 0);
                cmd.Parameters.AddWithValue("$opened", g.LastOpened?.ToString("o") ?? "");
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void UpdateGame(GameItem g) => Execute(
        @"UPDATE Games SET Name=$name,ExecutablePath=$exe,Category=$cat,Description=$desc,IsFavorite=$fav,LastOpened=$opened WHERE Id=$id",
        p =>
        {
            p.AddWithValue("$id", g.Id);
            p.AddWithValue("$name", g.Name);
            p.AddWithValue("$exe", g.ExecutablePath);
            p.AddWithValue("$cat", g.Category);
            p.AddWithValue("$desc", g.Description);
            p.AddWithValue("$fav", g.IsFavorite ? 1 : 0);
            p.AddWithValue("$opened", g.LastOpened?.ToString("o") ?? "");
        });

    public void MarkGameOpened(int id) => Execute(
        "UPDATE Games SET LastOpened=$opened WHERE Id=$id",
        p => { p.AddWithValue("$id", id); p.AddWithValue("$opened", DateTime.Now.ToString("o")); });

    public void DeleteGame(int id) => Execute("DELETE FROM Games WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Projects ────────────────────────────────────────────────────────────────
    public List<ProjectItem> GetProjects() => Query(
        "SELECT Id,Name,Description,Category,FolderPath,IconPath,Status,IsPinned,CreatedAt,LastOpened FROM Projects ORDER BY IsPinned DESC, Name",
        r => new ProjectItem
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            Description = r.IsDBNull(2) ? "" : r.GetString(2),
            Category = r.IsDBNull(3) ? "Development" : r.GetString(3),
            FolderPath = r.IsDBNull(4) ? "" : r.GetString(4),
            IconPath = r.IsDBNull(5) ? "" : r.GetString(5),
            Status = r.IsDBNull(6) ? "Active" : r.GetString(6),
            IsPinned = r.GetInt32(7) == 1,
            CreatedAt = r.IsDBNull(8) ? DateTime.Now : ParseDate(r.GetString(8), DateTime.Now),
            LastOpened = r.IsDBNull(9) ? null : ParseNullableDate(r.GetString(9))
        });

    public void SaveProject(ProjectItem pitem) => Execute(
        @"INSERT INTO Projects(Name,Description,Category,FolderPath,IconPath,Status,IsPinned,CreatedAt,LastOpened)
          VALUES($name,$desc,$category,$folder,$icon,$status,$pin,$created,$opened);",
        p =>
        {
            p.AddWithValue("$name", pitem.Name);
            p.AddWithValue("$desc", pitem.Description);
            p.AddWithValue("$category", pitem.Category);
            p.AddWithValue("$folder", pitem.FolderPath);
            p.AddWithValue("$icon", pitem.IconPath);
            p.AddWithValue("$status", pitem.Status);
            p.AddWithValue("$pin", pitem.IsPinned ? 1 : 0);
            p.AddWithValue("$created", pitem.CreatedAt.ToString("o"));
            p.AddWithValue("$opened", pitem.LastOpened?.ToString("o") ?? "");
        });

    public void UpdateProject(ProjectItem pitem) => Execute(
        @"UPDATE Projects SET Name=$name,Description=$desc,Category=$category,FolderPath=$folder,Status=$status,IsPinned=$pin,LastOpened=$opened WHERE Id=$id",
        p =>
        {
            p.AddWithValue("$id", pitem.Id);
            p.AddWithValue("$name", pitem.Name);
            p.AddWithValue("$desc", pitem.Description);
            p.AddWithValue("$category", pitem.Category);
            p.AddWithValue("$folder", pitem.FolderPath);
            p.AddWithValue("$status", pitem.Status);
            p.AddWithValue("$pin", pitem.IsPinned ? 1 : 0);
            p.AddWithValue("$opened", pitem.LastOpened?.ToString("o") ?? "");
        });

    public void MarkProjectOpened(int id) => Execute(
        "UPDATE Projects SET LastOpened=$opened WHERE Id=$id",
        p => { p.AddWithValue("$id", id); p.AddWithValue("$opened", DateTime.Now.ToString("o")); });

    public void DeleteProject(int id) => Execute("DELETE FROM Projects WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Tasks ───────────────────────────────────────────────────────────────────
    public List<TaskItem> GetTasks() => Query(
        "SELECT Id,Title,Description,IsCompleted,Priority,Category,CreatedAt,DueDate FROM Tasks ORDER BY IsCompleted, CASE Priority WHEN 'High' THEN 0 WHEN 'Medium' THEN 1 ELSE 2 END, DueDate, CreatedAt DESC",
        r => new TaskItem
        {
            Id = r.GetInt32(0),
            Title = r.GetString(1),
            Description = r.IsDBNull(2) ? "" : r.GetString(2),
            IsCompleted = r.GetInt32(3) == 1,
            Priority = r.IsDBNull(4) ? "Medium" : r.GetString(4),
            Category = r.IsDBNull(5) ? "Personal" : r.GetString(5),
            CreatedAt = r.IsDBNull(6) ? DateTime.Now : ParseDate(r.GetString(6), DateTime.Now),
            DueDate = r.IsDBNull(7) ? null : ParseNullableDate(r.GetString(7))
        });

    public void SaveTask(TaskItem t) => Execute(
        @"INSERT INTO Tasks(Title,Description,IsCompleted,Priority,Category,CreatedAt,DueDate)
          VALUES($title,$desc,$done,$priority,$category,$created,$due);",
        p =>
        {
            p.AddWithValue("$title", t.Title);
            p.AddWithValue("$desc", t.Description);
            p.AddWithValue("$done", t.IsCompleted ? 1 : 0);
            p.AddWithValue("$priority", t.Priority);
            p.AddWithValue("$category", t.Category);
            p.AddWithValue("$created", t.CreatedAt.ToString("o"));
            p.AddWithValue("$due", t.DueDate?.ToString("o") ?? "");
        });

    public void UpdateTask(TaskItem t) => Execute(
        @"UPDATE Tasks SET Title=$title,Description=$desc,IsCompleted=$done,Priority=$priority,Category=$category,DueDate=$due WHERE Id=$id",
        p =>
        {
            p.AddWithValue("$id", t.Id);
            p.AddWithValue("$title", t.Title);
            p.AddWithValue("$desc", t.Description);
            p.AddWithValue("$done", t.IsCompleted ? 1 : 0);
            p.AddWithValue("$priority", t.Priority);
            p.AddWithValue("$category", t.Category);
            p.AddWithValue("$due", t.DueDate?.ToString("o") ?? "");
        });

    public void DeleteTask(int id) => Execute("DELETE FROM Tasks WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Notes ───────────────────────────────────────────────────────────────────
    public List<NoteItem> GetNotes() => Query(
        "SELECT Id,Title,Content,IsPinned,CreatedAt,ModifiedAt FROM Notes ORDER BY IsPinned DESC, ModifiedAt DESC",
        r => new NoteItem
        {
            Id = r.GetInt32(0),
            Title = r.GetString(1),
            Content = r.IsDBNull(2) ? "" : r.GetString(2),
            IsPinned = r.GetInt32(3) == 1,
            CreatedAt = r.IsDBNull(4) ? DateTime.Now : ParseDate(r.GetString(4), DateTime.Now),
            ModifiedAt = r.IsDBNull(5) ? DateTime.Now : ParseDate(r.GetString(5), DateTime.Now)
        });

    public int SaveNote(NoteItem n)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"INSERT INTO Notes(Title,Content,IsPinned,CreatedAt,ModifiedAt)
                                VALUES($title,$content,$pin,$created,$modified);
                                SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$title", n.Title);
            cmd.Parameters.AddWithValue("$content", n.Content);
            cmd.Parameters.AddWithValue("$pin", n.IsPinned ? 1 : 0);
            cmd.Parameters.AddWithValue("$created", n.CreatedAt.ToString("o"));
            cmd.Parameters.AddWithValue("$modified", n.ModifiedAt.ToString("o"));
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }

    public void UpdateNote(NoteItem n) => Execute(
        "UPDATE Notes SET Title=$title,Content=$content,IsPinned=$pin,ModifiedAt=$modified WHERE Id=$id",
        p =>
        {
            p.AddWithValue("$id", n.Id);
            p.AddWithValue("$title", n.Title);
            p.AddWithValue("$content", n.Content);
            p.AddWithValue("$pin", n.IsPinned ? 1 : 0);
            p.AddWithValue("$modified", DateTime.Now.ToString("o"));
        });

    public void DeleteNote(int id) => Execute("DELETE FROM Notes WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Collections ─────────────────────────────────────────────────────────────
    public List<CollectionItem> GetCollections() => Query(
        @"SELECT c.Id, c.Name, c.Description, c.IsPinned,
                 (SELECT COUNT(*) FROM CollectionEntries e WHERE e.CollectionId=c.Id)
          FROM Collections c ORDER BY c.IsPinned DESC, c.Name",
        r => new CollectionItem
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            Description = r.IsDBNull(2) ? "" : r.GetString(2),
            IsPinned = r.GetInt32(3) == 1,
            ItemCount = r.GetInt32(4)
        });

    public void SaveCollection(CollectionItem c) => Execute(
        "INSERT INTO Collections(Name,Description,IsPinned) VALUES($name,$desc,$pin);",
        p => { p.AddWithValue("$name", c.Name); p.AddWithValue("$desc", c.Description); p.AddWithValue("$pin", c.IsPinned ? 1 : 0); });

    public void UpdateCollection(CollectionItem c) => Execute(
        "UPDATE Collections SET Name=$name,Description=$desc,IsPinned=$pin WHERE Id=$id",
        p => { p.AddWithValue("$id", c.Id); p.AddWithValue("$name", c.Name); p.AddWithValue("$desc", c.Description); p.AddWithValue("$pin", c.IsPinned ? 1 : 0); });

    public void DeleteCollection(int id)
    {
        Execute("DELETE FROM CollectionEntries WHERE CollectionId=$id", p => p.AddWithValue("$id", id));
        Execute("DELETE FROM Collections WHERE Id=$id", p => p.AddWithValue("$id", id));
    }

    public List<CollectionEntry> GetCollectionEntries(int collectionId) => Query(
        "SELECT Id,CollectionId,ItemType,Title,Path,RefId FROM CollectionEntries WHERE CollectionId=$cid ORDER BY ItemType, Title",
        r => new CollectionEntry
        {
            Id = r.GetInt32(0),
            CollectionId = r.GetInt32(1),
            ItemType = r.GetString(2),
            Title = r.GetString(3),
            Path = r.IsDBNull(4) ? "" : r.GetString(4),
            RefId = r.GetInt32(5)
        },
        p => p.AddWithValue("$cid", collectionId));

    public void SaveCollectionEntry(CollectionEntry e) => Execute(
        "INSERT INTO CollectionEntries(CollectionId,ItemType,Title,Path,RefId) VALUES($cid,$type,$title,$path,$refId)",
        p =>
        {
            p.AddWithValue("$cid", e.CollectionId);
            p.AddWithValue("$type", e.ItemType);
            p.AddWithValue("$title", e.Title);
            p.AddWithValue("$path", e.Path);
            p.AddWithValue("$refId", e.RefId);
        });

    public void DeleteCollectionEntry(int id) => Execute("DELETE FROM CollectionEntries WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Folder Shortcuts ────────────────────────────────────────────────────────
    public List<FolderShortcut> GetFolders() => Query(
        "SELECT Id,Name,Path,IsDefault FROM FolderShortcuts ORDER BY IsDefault DESC, Name",
        r => new FolderShortcut
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            Path = r.IsDBNull(2) ? "" : r.GetString(2),
            IsDefault = r.GetInt32(3) == 1
        });

    public void SaveFolder(FolderShortcut f) => Execute(
        "INSERT INTO FolderShortcuts(Name,Path,IsDefault) VALUES($name,$path,$default);",
        p => { p.AddWithValue("$name", f.Name); p.AddWithValue("$path", f.Path); p.AddWithValue("$default", f.IsDefault ? 1 : 0); });

    public void UpdateFolder(FolderShortcut f) => Execute(
        "UPDATE FolderShortcuts SET Name=$name,Path=$path WHERE Id=$id",
        p => { p.AddWithValue("$id", f.Id); p.AddWithValue("$name", f.Name); p.AddWithValue("$path", f.Path); });

    public void DeleteFolder(int id) => Execute("DELETE FROM FolderShortcuts WHERE Id=$id", p => p.AddWithValue("$id", id));

    // ─── Settings ────────────────────────────────────────────────────────────────
    public string GetSetting(string key, string defaultValue = "")
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT Value FROM Settings WHERE Key=$key LIMIT 1";
            cmd.Parameters.AddWithValue("$key", key);
            var value = cmd.ExecuteScalar();
            return value?.ToString() ?? defaultValue;
        }
    }

    public void SetSetting(string key, string value) => Execute(
        "INSERT INTO Settings(Key,Value) VALUES($key,$value) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value",
        p => { p.AddWithValue("$key", key); p.AddWithValue("$value", value); });

    // ─── Usage Sessions ──────────────────────────────────────────────────────────
    public void SaveUsageSession(UsageSession s) => Execute(
        "INSERT INTO UsageSessions(AppName,ExecutablePath,Category,StartTime,EndTime,DurationSeconds) VALUES($app,$path,$cat,$start,$end,$duration)",
        p =>
        {
            p.AddWithValue("$app", s.AppName);
            p.AddWithValue("$path", s.ExecutablePath);
            p.AddWithValue("$cat", s.Category);
            p.AddWithValue("$start", s.StartTime.ToString("o"));
            p.AddWithValue("$end", s.EndTime.ToString("o"));
            p.AddWithValue("$duration", s.DurationSeconds);
        });

    public List<UsageSession> GetUsageSessions(DateTime from, DateTime to, int limit = 2000) => Query(
        "SELECT Id,AppName,ExecutablePath,Category,StartTime,EndTime,DurationSeconds FROM UsageSessions WHERE StartTime>=$from AND StartTime<$to ORDER BY StartTime DESC LIMIT $limit",
        r => new UsageSession
        {
            Id = r.GetInt32(0),
            AppName = r.GetString(1),
            ExecutablePath = r.IsDBNull(2) ? "" : r.GetString(2),
            Category = r.IsDBNull(3) ? "Other" : r.GetString(3),
            StartTime = ParseDate(r.GetString(4), DateTime.Now),
            EndTime = ParseDate(r.GetString(5), DateTime.Now),
            DurationSeconds = r.GetInt32(6)
        },
        p =>
        {
            p.AddWithValue("$from", from.ToString("o"));
            p.AddWithValue("$to", to.ToString("o"));
            p.AddWithValue("$limit", limit);
        });

    // ─── Clipboard ───────────────────────────────────────────────────────────────
    public void SaveClipboardEntry(ClipboardEntry e) => Execute(
        "INSERT INTO ClipboardEntries(Text,CopiedAt,IsPinned) VALUES($text,$copied,$pin)",
        p => { p.AddWithValue("$text", e.Text); p.AddWithValue("$copied", e.CopiedAt.ToString("o")); p.AddWithValue("$pin", e.IsPinned ? 1 : 0); });

    public string? GetLatestClipboardText()
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT Text FROM ClipboardEntries ORDER BY CopiedAt DESC LIMIT 1";
            return cmd.ExecuteScalar()?.ToString();
        }
    }

    public List<ClipboardEntry> GetClipboardEntries(int limit = 200) => Query(
        $"SELECT Id,Text,CopiedAt,IsPinned FROM ClipboardEntries ORDER BY IsPinned DESC,CopiedAt DESC LIMIT {Math.Clamp(limit, 1, 2000)}",
        r => new ClipboardEntry
        {
            Id = r.GetInt32(0),
            Text = r.GetString(1),
            CopiedAt = ParseDate(r.GetString(2), DateTime.Now),
            IsPinned = r.GetInt32(3) == 1
        });

    public void DeleteClipboardEntry(int id) => Execute("DELETE FROM ClipboardEntries WHERE Id=$id", p => p.AddWithValue("$id", id));
    public void ClearClipboard() => Execute("DELETE FROM ClipboardEntries WHERE IsPinned=0");
    public void SetClipboardPinned(int id, bool pinned) => Execute(
        "UPDATE ClipboardEntries SET IsPinned=$pin WHERE Id=$id",
        p => { p.AddWithValue("$pin", pinned ? 1 : 0); p.AddWithValue("$id", id); });

    // ─── Downloads ───────────────────────────────────────────────────────────────
    public void UpsertDownload(DownloadRecord d)
    {
        lock (_lock)
        {
            using var db = Open();
            using var update = db.CreateCommand();
            update.CommandText = "UPDATE DownloadRecords SET Name=$name,SizeBytes=$size,DateChanged=$date WHERE Path=$path";
            update.Parameters.AddWithValue("$name", d.Name);
            update.Parameters.AddWithValue("$path", d.Path);
            update.Parameters.AddWithValue("$size", d.SizeBytes);
            update.Parameters.AddWithValue("$date", d.DateChanged.ToString("o"));
            if (update.ExecuteNonQuery() == 0)
            {
                using var insert = db.CreateCommand();
                insert.CommandText = "INSERT INTO DownloadRecords(Name,Path,SizeBytes,DateChanged) VALUES($name,$path,$size,$date)";
                insert.Parameters.AddWithValue("$name", d.Name);
                insert.Parameters.AddWithValue("$path", d.Path);
                insert.Parameters.AddWithValue("$size", d.SizeBytes);
                insert.Parameters.AddWithValue("$date", d.DateChanged.ToString("o"));
                insert.ExecuteNonQuery();
            }
        }
    }

    public void DeleteDownloadByPath(string path) => Execute("DELETE FROM DownloadRecords WHERE Path=$path", p => p.AddWithValue("$path", path));

    public void SyncDownloads(string folderPath)
    {
        if (!Directory.Exists(folderPath)) return;
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            using (var clear = db.CreateCommand())
            {
                clear.Transaction = tx;
                clear.CommandText = "DELETE FROM DownloadRecords";
                clear.ExecuteNonQuery();
            }
            foreach (var file in Directory.EnumerateFiles(folderPath))
            {
                try
                {
                    var info = new FileInfo(file);
                    using var insert = db.CreateCommand();
                    insert.Transaction = tx;
                    insert.CommandText = "INSERT INTO DownloadRecords(Name,Path,SizeBytes,DateChanged) VALUES($name,$path,$size,$date)";
                    insert.Parameters.AddWithValue("$name", info.Name);
                    insert.Parameters.AddWithValue("$path", info.FullName);
                    insert.Parameters.AddWithValue("$size", info.Length);
                    insert.Parameters.AddWithValue("$date", info.LastWriteTime.ToString("o"));
                    insert.ExecuteNonQuery();
                }
                catch { }
            }
            tx.Commit();
        }
    }

    public List<DownloadRecord> GetDownloads(int limit = 500) => Query(
        $"SELECT Id,Name,Path,SizeBytes,DateChanged FROM DownloadRecords ORDER BY DateChanged DESC LIMIT {Math.Clamp(limit, 1, 2000)}",
        r => new DownloadRecord
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            Path = r.GetString(2),
            SizeBytes = r.GetInt64(3),
            DateChanged = ParseDate(r.GetString(4), DateTime.Now)
        });

    // ─── Startup Entries ─────────────────────────────────────────────────────────
    public void SaveStartupEntries(List<StartupEntry> entries)
    {
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            using (var clear = db.CreateCommand())
            {
                clear.Transaction = tx;
                clear.CommandText = "DELETE FROM StartupEntries";
                clear.ExecuteNonQuery();
            }
            foreach (var s in entries)
            {
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO StartupEntries(Name,Command,Location,Enabled,IsReadOnly) VALUES($name,$command,$location,$enabled,$readonly)";
                cmd.Parameters.AddWithValue("$name", s.Name);
                cmd.Parameters.AddWithValue("$command", s.Command);
                cmd.Parameters.AddWithValue("$location", s.Location);
                cmd.Parameters.AddWithValue("$enabled", s.Enabled ? 1 : 0);
                cmd.Parameters.AddWithValue("$readonly", s.IsReadOnly ? 1 : 0);
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public List<StartupEntry> GetStartupEntries() => Query(
        "SELECT Id,Name,Command,Location,Enabled,IsReadOnly FROM StartupEntries ORDER BY Enabled DESC, Name",
        r => new StartupEntry
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            Command = r.IsDBNull(2) ? "" : r.GetString(2),
            Location = r.IsDBNull(3) ? "" : r.GetString(3),
            Enabled = r.GetInt32(4) == 1,
            IsReadOnly = r.GetInt32(5) == 1
        });

    // ─── Backup & Restore ────────────────────────────────────────────────────────
    public void BackupTo(string destPath)
    {
        lock (_lock)
        {
            using var src = Open();
            using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destPath }.ToString());
            dst.Open();
            src.BackupDatabase(dst);
        }
    }

    public void RestoreFrom(string sourcePath)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Backup file not found.", sourcePath);
        lock (_lock)
        {
            using var src = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = sourcePath, Mode = SqliteOpenMode.ReadOnly }.ToString());
            src.Open();
            using var dst = Open();
            src.BackupDatabase(dst);
        }
    }
}
