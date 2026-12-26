using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

/// Ctrl + Alt + Caps Lock + Q + T, all held at once: destructive mode on, and the same again: off.
sealed class Chord
{
    static readonly int[] Keys = { 0x11, 0x12, 0x14, 'Q', 'T' }; bool used;
    /// True once for every time it is pressed.
    public bool Step(Func<int, bool> down)
    {
        if (Array.TrueForAll(Keys, k => down(k))) { bool first = !used; used = true; return first; }
        if (!down('Q') && !down('T')) used = false;
        return false;
    }
}

/// While this is on, nothing the hand does with the mouse arrives anywhere. The goose moves the pointer without asking the mouse, so it can still drag it around.
sealed class Clamp : IDisposable
{
    Thread thread; uint id; volatile int beat; int held;
    public bool On => thread != null;
    /// Call this all the time: if the calls stop, the mouse is free again after two seconds.
    public void Step(bool want) { beat = Environment.TickCount; if (want && thread == null) Close(); else if (!want && thread != null) Open(); }

    /// A button that was already down may still come up, or it would be stuck.
    public static bool Eats(int message, ref int held) { bool up = message == 0x202 || message == 0x205 || message == 0x208 || message == 0x20C; if (up && held > 0) { held--; return false; } return true; }
    void Close()
    {
        held = 0; foreach (int b in new[] { 1, 2, 4, 5, 6 }) if ((Native.GetAsyncKeyState(b) & 0x8000) != 0) held++;
        // Its own thread, so that the pointer never waits for the cat to be drawn.
        var ready = new ManualResetEvent(false);
        thread = new Thread(() =>
        {
            Native.HOOK rule = (code, w, l) => code >= 0 && Environment.TickCount - beat < 2000 && Eats((int)w, ref held) ? (IntPtr)1 : Native.CallNextHookEx(IntPtr.Zero, code, w, l);
            id = Native.GetCurrentThreadId(); Native.PeekMessage(out _, IntPtr.Zero, 0, 0, 0); var hook = Native.SetWindowsHookEx(14, rule, Native.GetModuleHandle(null), 0); ready.Set();
            while (Native.GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) Native.DispatchMessage(ref m);
            Native.UnhookWindowsHookEx(hook); GC.KeepAlive(rule);
        }) { IsBackground = true, Name = "clamp" };
        thread.Start(); ready.WaitOne(1000);
    }
    void Open() { Native.PostThreadMessage(id, 0x12, IntPtr.Zero, IntPtr.Zero); thread.Join(1000); thread = null; }
    public void Dispose() { if (thread != null) Open(); }
}

/// Finds the windows that were opened after the mode began, and asks them to close. It only ever asks, as the X does: a program with unsaved work can still say no.
sealed class Bouncer
{
    sealed class Guest { public IntPtr window; public int asked; public double wait; }
    readonly HashSet<IntPtr> known = new HashSet<IntPtr>(); readonly List<Guest> guests = new List<Guest>(); double look; Guest now;
    static readonly int me = System.Diagnostics.Process.GetCurrentProcess().Id;
    /// Self-test only: the one program it may touch.
    public int only;

    /// The windows of Windows itself (desktop, taskbar, Start, Alt+Tab), menus, and the stand-in for a program that hangs: that one was open before.
    static readonly HashSet<string> Furniture = new HashSet<string> { "Progman", "WorkerW", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "#32768", "tooltips_class32", "Ghost" };
    public static bool Counts(string kind, int style, int extra, bool owned, int w, int h)
        => !Furniture.Contains(kind) && !kind.StartsWith("Shell_") && (extra & 0x08000080) == 0 && w > 40 && h > 40 && (!owned || (style & 0xC00000) == 0xC00000 || (extra & 0x40000) != 0);

    static List<IntPtr> Visible() { var l = new List<IntPtr>(); Native.EnumWindows((h, x) => { if (Native.IsWindowVisible(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
    /// Everything that is open now stays.
    public void Begin() { known.Clear(); guests.Clear(); now = null; look = 0; foreach (var h in Visible()) known.Add(h); }

    public void Step(double dt, int goose)
    {
        foreach (var g in guests) g.wait -= dt;
        if ((look -= dt) > 0) return; look = 0.2;
        known.RemoveWhere(h => !Native.IsWindow(h)); guests.RemoveAll(g => !Native.IsWindowVisible(g.window)); if (now != null && !guests.Contains(now)) now = null;
        foreach (var h in Visible())
        {
            if (known.Contains(h) || guests.Exists(g => g.window == h)) continue;
            Native.GetWindowThreadProcessId(h, out int p); if (p == me && only != me || p == goose || only != 0 && p != only) continue;
            if (Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) continue;       // on another desktop, or not ready yet
            var kind = new StringBuilder(128); Native.GetClassName(h, kind, 128); Native.GetWindowRect(h, out var r);
            if (Counts(kind.ToString(), Native.GetWindowLong(h, -16), Native.GetWindowLong(h, -20), Native.GetWindow(h, 4) != IntPtr.Zero, r.r - r.l, r.b - r.t)) guests.Add(new Guest { window = h });
        }
        if (now == null) now = guests.FindLast(g => g.wait <= 0 && g.asked < 3);      // the newest first: it may be a question that belongs to an older one
    }
    /// Where the X of the next window is, in screen pixels.
    public P2? Corner { get { if (now == null || !Native.GetWindowRect(now.window, out var r)) return null; return new P2(r.r - 24, r.t + 16); } }
    public void Strike() { if (now == null) return; now.asked++; now.wait = 2.5; if (!Native.PostMessage(now.window, 0x10, IntPtr.Zero, IntPtr.Zero)) now.asked = 3; now = null; }
}
