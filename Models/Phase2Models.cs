using System;

namespace MYN.Models;

public class UsageSession
{
    public int Id { get; set; }
    public string AppName { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
    public string Category { get; set; } = "Other";
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int DurationSeconds { get; set; }
}

public class ClipboardEntry
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public DateTime CopiedAt { get; set; }
    public bool IsPinned { get; set; }
}

public class DownloadRecord
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime DateChanged { get; set; }
}

public class StartupEntry
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Command { get; set; } = "";
    public string Location { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool IsReadOnly { get; set; }
}
