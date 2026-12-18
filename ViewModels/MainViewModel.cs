using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using MYN.Models;
using MYN.Services;

namespace MYN.ViewModels;

public class MainViewModel : ViewModelBase
{
    private readonly Database _database = new();
    public string Greeting => DateTime.Now.Hour switch { <12=>"Good morning",<18=>"Good afternoon",_=>"Good evening" };
    public string Today => DateTime.Now.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);
    public string WelcomeMessage { get; set; } = "Your personal Windows control center.";
    public ObservableCollection<AppItem> FavoriteApps { get; } = new();
    public ObservableCollection<TaskItem> PendingTasks { get; } = new();
    public ObservableCollection<ProjectItem> Projects { get; } = new();
    public ObservableCollection<FolderShortcut> FolderShortcuts { get; } = new();

    public MainViewModel()
    {
        Load();
    }

    public void Load()
    {
        FavoriteApps.Clear(); foreach (var app in _database.GetApps()) if(app.IsFavorite) FavoriteApps.Add(app);
        PendingTasks.Clear(); foreach (var task in _database.GetTasks()) if(!task.IsCompleted) PendingTasks.Add(task);
        Projects.Clear(); foreach (var project in _database.GetProjects()) if(project.IsPinned) Projects.Add(project);
        FolderShortcuts.Clear();
        var folders = new[] { "Desktop","Downloads","Documents","Pictures","Videos","Music" };
        foreach(var name in folders)
        {
            var path = name switch
            {
                "Desktop"=>Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "Downloads"=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
                "Documents"=>Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Pictures"=>Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                "Videos"=>Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                "Music"=>Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                _=>""
            };
            FolderShortcuts.Add(new FolderShortcut{Name=name,Path=path,IsDefault=true});
        }
    }
}
