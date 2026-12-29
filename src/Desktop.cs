using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Windows.Media.Control;

namespace Distractor;

static class Desktop
{
    delegate bool Visitor(nint window, nint unused);
    [DllImport("user32")] static extern bool EnumWindows(Visitor callback, nint unused);
    [DllImport("user32")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32")] static extern bool IsIconic(nint window);
    [DllImport("user32")] static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern int GetWindowThreadProcessId(nint window, out int pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetWindowText(nint window, StringBuilder text, int count);
    [DllImport("user32")] static extern int GetWindowLongW(nint window, int index);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint window, int attr, out int value, int size);
    static Target? Inspect(nint hwnd)
    {
        if (hwnd == 0 || !IsWindowVisible(hwnd) || (GetWindowLongW(hwnd, -20) & 0x80) != 0) return null;
        if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0
            && !(cloaked == 1 && IsIconic(hwnd))) return null;
        StringBuilder title = new(512);
        if (GetWindowText(hwnd, title, title.Capacity) == 0) return null;
        GetWindowThreadProcessId(hwnd, out int pid);
        try
        {
            using var p = Process.GetProcessById(pid);
            return new(hwnd, pid, p.ProcessName, title.ToString());
        }
        catch { return null; }
    }

    public static bool IsCodex(Target? w) => w?.App.ToLowerInvariant() is "codex" or "chatgpt";
    public static List<Target> Windows()
    {
        List<Target> result = [];
        EnumWindows((hwnd, _) => {
            var window = Inspect(hwnd);
            if (window != null && window.App != "Distractor" && window.Title != "Program Manager") result.Add(window);
            return true;
        }, 0);
        return result;
    }
    public static long Origin()
    {
        var active = Inspect(GetForegroundWindow());
        return IsCodex(active) ? active!.Handle : 0;
    }

    public static Target? Match(Target saved, IEnumerable<Target> windows)
    {
        var candidates = windows.Where(w => w.App.Equals(saved.App, StringComparison.OrdinalIgnoreCase)).ToList();
        var live = candidates.Find(w => w.Handle == saved.Handle && w.Pid == saved.Pid);
        if (live != null) return live;
        var byTitle = candidates.Where(w => w.Title == saved.Title).ToArray();
        return byTitle.Length == 1 ? byTitle[0] : candidates.Count == 1 ? candidates[0] : null;
    }

    static bool Focus(long handle)
    {
        nint h = (nint)handle;
        if (IsIconic(h))
        {
            ShowWindowAsync(h, 9);
            for (int i = 0; i < 25 && IsIconic(h); i++) Thread.Sleep(15);
        }
        if (GetForegroundWindow() == h) return true;
        if (!SetForegroundWindow(h)) return false;
        for (int i = 0; i < 10 && GetForegroundWindow() != h; i++) Thread.Sleep(15);
        return GetForegroundWindow() == h;
    }

    public static Target? Away(long origin, Target saved, bool clicked = false)
    {
        var target = Match(saved, Windows());
        if (target == null || IsCodex(target) || origin == 0 || (!clicked && Origin() != origin)) return null;
        return Focus(target.Handle) ? target : null;
    }

    public static bool Return(long origin)
    {
        if (origin != 0 && IsCodex(Inspect((nint)origin))) return Focus(origin);
        var fallback = Windows().FirstOrDefault(IsCodex);
        return fallback != null && Focus(fallback.Handle);
    }

    // Only pause a playing, uniquely identified media session of the selected application.
    public static async Task PauseAsync(Target target)
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var matches = manager.GetSessions().Where(session => MatchesApp(session.SourceAppUserModelId, target.App)
                && session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                && session.GetPlaybackInfo().Controls.IsPauseEnabled).ToArray();
            if (matches.Length == 1) await matches[0].TryPauseAsync();
        }
        catch { /* Windows can deny access to media controls. */ }
    }

    internal static bool MatchesApp(string id, string app)
    {
        string[] parts = id.Split(['.', '!', '_', '-', '\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Contains(app, StringComparer.OrdinalIgnoreCase)
            || (app.Equals("brave", StringComparison.OrdinalIgnoreCase) && parts.Contains("BraveBrowser", StringComparer.OrdinalIgnoreCase));
    }
}
