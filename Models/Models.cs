using System;

namespace MYN.Models;

public class AppItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
    public string IconPath { get; set; } = "";
    public string Category { get; set; } = "Other";
    public bool IsFavorite { get; set; }
    public bool IsHidden { get; set; }
    public bool IsManual { get; set; }
    public DateTime? LastOpened { get; set; }
}

public class GameItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
    public string IconPath { get; set; } = "";
    public string Category { get; set; } = "Other";
    public string Description { get; set; } = "";
    public bool IsFavorite { get; set; }
    public DateTime? LastOpened { get; set; }
}

public class ProjectItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Development";
    public string FolderPath { get; set; } = "";
    public string IconPath { get; set; } = "";
    public string Status { get; set; } = "Active";
    public bool IsPinned { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastOpened { get; set; }
}

public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsCompleted { get; set; }
    public string Priority { get; set; } = "Medium";
    public string Category { get; set; } = "Personal";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? DueDate { get; set; }
}

public class NoteItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public bool IsPinned { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime ModifiedAt { get; set; } = DateTime.Now;
}

public class CollectionItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsPinned { get; set; }
}

public class FolderShortcut
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool IsDefault { get; set; }
}
