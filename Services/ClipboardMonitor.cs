using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace MYN.Services;

public class ClipboardMonitor : IDisposable
{
    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    private readonly Database _db;
    private readonly DispatcherTimer _timer;
    private uint _sequence;
    private bool _paused;

    public bool IsPaused => _paused;

    public ClipboardMonitor(Database db)
    {
        _db=db;
        _timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        _timer.Tick+=(s,e)=>Capture();
        _paused=_db.GetSetting("ClipboardEnabled","false")!="true";
        _sequence=GetClipboardSequenceNumber();
        _timer.Start();
    }

    public void SetPaused(bool paused)
    { _paused=paused; _sequence=GetClipboardSequenceNumber(); }

    private void Capture()
    {
        if(_paused)return;
        var sequence=GetClipboardSequenceNumber();
        if(sequence==_sequence)return;
        _sequence=sequence;
        try
        {
            if(!System.Windows.Clipboard.ContainsText())return;
            var text=System.Windows.Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText)?.Trim();
            if(string.IsNullOrEmpty(text))return;
            var entries=_db.GetClipboardEntries(1000);
            if(entries.Count>0&&entries[0].Text==text)return;
            _db.SaveClipboardEntry(new Models.ClipboardEntry{Text=text,CopiedAt=DateTime.Now});
            var max=int.TryParse(_db.GetSetting("ClipboardMaxSize","500"),out var v)?Math.Clamp(v,10,5000):500;
            var all=_db.GetClipboardEntries(max+50);
            var pinned=all.FindAll(x=>x.IsPinned);
            var unpinned=all.FindAll(x=>!x.IsPinned);
            if(pinned.Count+unpinned.Count>max)
            {
                var remove=unpinned.Skip(Math.Max(0,max-pinned.Count));
                foreach(var item in remove)_db.DeleteClipboardEntry(item.Id);
            }
        }
        catch { }
    }

    public void Dispose()=>_timer.Stop();
}
