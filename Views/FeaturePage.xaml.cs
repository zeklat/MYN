using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MYN.Models;
using MYN.Services;

namespace MYN.Views;

public partial class FeaturePage : Page
{
    private readonly Database _db = new();
    private readonly string _feature;
    private List<object> _objects = new();

    public FeaturePage(string feature)
    {
        InitializeComponent();
        _feature = feature;
        TitleText.Text = feature;
        PrimaryButton.Content = feature switch { "Apps"=>"Add app","Games"=>"Add game","Projects"=>"New project","Tasks"=>"New task","Notes"=>"New note","Collections"=>"New collection","Files"=>"Add folder","Settings"=>($"Tracking: {(_db.GetSetting("ActivityTrackingEnabled","true")=="true"?"On":"Off")}"), _=>"Add" };
        SecondaryButton.Content = feature=="Settings" ? ($"Tray: {(_db.GetSetting("MinimizeToTray","true")=="true"?"On":"Off")}") : "Delete selected";
        Refresh();
    }

    private void Refresh()
    {
        _objects.Clear();
        if (_feature == "Apps" && _db.GetApps().Count == 0)
        {
            foreach (var app in AppDiscovery.Scan().Take(40)) _db.SaveApp(app);
        }
        IEnumerable<object> source = _feature switch
        {
            "Apps" => _db.GetApps().Cast<object>(),
            "Games" => _db.GetGames().Cast<object>(),
            "Projects" => _db.GetProjects().Cast<object>(),
            "Tasks" => _db.GetTasks().Cast<object>(),
            "Notes" => _db.GetNotes().Cast<object>(),
            "Collections" => _db.GetCollections().Cast<object>(),
            "Files" => _db.GetFolders().Cast<object>(),
            _ => Array.Empty<object>()
        };
        var filter = SearchBox?.Text?.Trim() ?? "";
        foreach(var item in source)
        {
            var text = item switch
            {
                AppItem a=>$"{a.Name}  •  {a.Category}" +(a.IsFavorite?"  •  Favorite":""),
                GameItem g=>$"{g.Name}  •  {g.Category}",
                ProjectItem p=>$"{p.Name}  •  {p.Status}  •  {p.Category}",
                TaskItem t=>$"{(t.IsCompleted?"✓":"○")}  {t.Title}  •  {t.Priority}"+(t.DueDate.HasValue?"  •  "+t.DueDate.Value.ToString("MMM d"):""),
                NoteItem n=>$"{(n.IsPinned?"★  ":"")}{n.Title}  •  {n.ModifiedAt:g}",
                CollectionItem c=>$"{c.Name}  •  {c.Description}",
                FolderShortcut f=>$"{f.Name}  •  {f.Path}",
                _=>item.ToString()??""
            };
            if(string.IsNullOrWhiteSpace(filter)||text.Contains(filter,StringComparison.OrdinalIgnoreCase)) _objects.Add(item);
        }
        ItemsList.ItemsSource = _objects.Select(item=>item switch
        {
            AppItem a=>$"{a.Name}  •  {a.Category}" +(a.IsFavorite?"  •  Favorite":""),
            GameItem g=>$"{g.Name}  •  {g.Category}",
            ProjectItem p=>$"{p.Name}  •  {p.Status}  •  {p.Category}",
            TaskItem t=>$"{(t.IsCompleted?"✓":"○")}  {t.Title}  •  {t.Priority}"+(t.DueDate.HasValue?"  •  "+t.DueDate.Value.ToString("MMM d"):""),
            NoteItem n=>$"{(n.IsPinned?"★  ":"")}{n.Title}  •  {n.ModifiedAt:g}",
            CollectionItem c=>$"{c.Name}  •  {c.Description}",
            FolderShortcut f=>$"{f.Name}  •  {f.Path}",
            _=>item.ToString()??""
        }).ToList();
    }

    private PromptWindow Prompt(string text,string value="") { var w=new PromptWindow(text,value){Owner=Window.GetWindow(this)}; return w; }

    private void PrimaryAction(object sender,RoutedEventArgs e)
    {
        switch(_feature)
        {
            case "Apps":
                var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Applications (*.exe)|*.exe|Shortcuts (*.lnk)|*.lnk|All files (*.*)|*.*"};
                if(dlg.ShowDialog()==true) _db.SaveApp(new AppItem{Name=Path.GetFileNameWithoutExtension(dlg.FileName),ExecutablePath=dlg.FileName,Category="Other",IsManual=true});
                break;
            case "Games":
                var gn=Prompt("Game name"); if(gn.ShowDialog()==true) _db.SaveGame(new GameItem{Name=gn.Response,Category="Other"});
                break;
            case "Projects":
                var pn=Prompt("Project name"); if(pn.ShowDialog()==true) _db.SaveProject(new ProjectItem{Name=pn.Response,Category="Development",FolderPath=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Status="Active"});
                break;
            case "Tasks":
                var tn=Prompt("Task title"); if(tn.ShowDialog()==true) _db.SaveTask(new TaskItem{Title=tn.Response,Priority="Medium",Category="Personal"});
                break;
            case "Notes":
                var nn=Prompt("Note title"); if(nn.ShowDialog()==true) _db.SaveNote(new NoteItem{Title=nn.Response,Content=""});
                break;
            case "Collections":
                var cn=Prompt("Collection name"); if(cn.ShowDialog()==true) _db.SaveCollection(new CollectionItem{Name=cn.Response,Description="Personal collection"});
                break;
            case "Files":
                var fp=Prompt("Folder path"); if(fp.ShowDialog()==true && Directory.Exists(fp.Response)) _db.SaveFolder(new FolderShortcut{Name=Path.GetFileName(fp.Response.TrimEnd('\\','/')),Path=fp.Response});
                break;
            case "Settings":
                var enabled=_db.GetSetting("ActivityTrackingEnabled","true")=="true";
                _db.SetSetting("ActivityTrackingEnabled",enabled?"false":"true");
                if(System.Windows.Application.Current is App trackingApp)trackingApp.ActivityTracker.IsPaused=enabled;
                break;
        }
        Refresh();
    }

    private void SecondaryAction(object sender,RoutedEventArgs e)
    {
        if(_feature=="Settings")
        {var tray=_db.GetSetting("MinimizeToTray","true")=="true";_db.SetSetting("MinimizeToTray",tray?"false":"true");Refresh();return;}
        if(ItemsList.SelectedIndex<0||ItemsList.SelectedIndex>=_objects.Count)return;
        var item=_objects[ItemsList.SelectedIndex];
        switch(item)
        { case AppItem a: if(a.IsManual)_db.Execute("DELETE FROM Apps WHERE Id=$id",p=>p.AddWithValue("$id",a.Id)); break; case GameItem g:_db.Execute("DELETE FROM Games WHERE Id=$id",p=>p.AddWithValue("$id",g.Id));break; case ProjectItem p:_db.DeleteProject(p.Id);break; case TaskItem t:_db.DeleteTask(t.Id);break; case NoteItem n:_db.DeleteNote(n.Id);break; case CollectionItem c:_db.Execute("DELETE FROM Collections WHERE Id=$id",p=>p.AddWithValue("$id",c.Id));break; case FolderShortcut f: if(!f.IsDefault)_db.Execute("DELETE FROM FolderShortcuts WHERE Id=$id",p=>p.AddWithValue("$id",f.Id));break; }
        Refresh();
    }

    private void SearchChanged(object sender,TextChangedEventArgs e)=>Refresh();
    private void ItemsListDoubleClick(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(ItemsList.SelectedIndex<0||ItemsList.SelectedIndex>=_objects.Count)return;
        switch(_objects[ItemsList.SelectedIndex])
        {
            case AppItem a: Launcher.Open(a.ExecutablePath); break;
            case GameItem g: Launcher.Open(g.ExecutablePath); break;
            case ProjectItem p: Launcher.OpenFolder(p.FolderPath); break;
            case FolderShortcut f: Launcher.OpenFolder(f.Path); break;
            case TaskItem t:
                t.IsCompleted=!t.IsCompleted;
                _db.Execute("UPDATE Tasks SET IsCompleted=$done WHERE Id=$id",p=>{p.AddWithValue("$done",t.IsCompleted?1:0);p.AddWithValue("$id",t.Id);}); Refresh(); break;
        }
    }
}
