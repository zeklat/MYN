using System;
using System.Runtime.InteropServices;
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
        _db = db;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _timer.Tick += (_, _) => Capture();
        _paused = _db.GetSetting("ClipboardEnabled", "false") != "true";
        _sequence = GetClipboardSequenceNumber();
        _timer.Start();
    }

    public void SetPaused(bool paused)
    {
        _paused = paused;
        _sequence = GetClipboardSequenceNumber();
    }

    private void Capture()
    {
        if (_paused) return;
        var sequence = GetClipboardSequenceNumber();
        if (sequence == _sequence) return;
        _sequence = sequence;
        try
        {
            if (!System.Windows.Clipboard.ContainsText()) return;
            var text = System.Windows.Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText)?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            if (_db.GetLatestClipboardText() == text) return;
            _db.SaveClipboardEntry(new Models.ClipboardEntry { Text = text, CopiedAt = DateTime.Now });

            var max = int.TryParse(_db.GetSetting("ClipboardMaxSize", "200"), out var v) ? Math.Clamp(v, 10, 2000) : 200;
            var all = _db.GetClipboardEntries(max + 20);
            var unpinned = all.FindAll(x => !x.IsPinned);
            var pinnedCount = all.Count - unpinned.Count;
            var allowedUnpinned = Math.Max(0, max - pinnedCount);
            if (unpinned.Count > allowedUnpinned)
            {
                for (int i = allowedUnpinned; i < unpinned.Count; i++)
                    _db.DeleteClipboardEntry(unpinned[i].Id);
            }
        }
        catch { }
    }

    public void Dispose() => _timer.Stop();
}
