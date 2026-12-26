using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

/// The other animal: Desktop Goose, when a copy of it lies in a folder "Goose" beside this program. It runs by itself; a small mod inside it (goose/CatBridge) lets the two see each other.
sealed class Goose : IDisposable
{
    public static readonly string Folder = Path.Combine(Path.GetDirectoryName(Program.Exe), "Goose");
    static string File_ => Path.Combine(Folder, "GooseDesktop.exe");
    public static bool Here => File.Exists(File_) && File.Exists(Path.Combine(Folder, @"Assets\Mods\CatBridge\CatBridge.dll"));

    readonly Link link = Link.Create(); Process bird; bool silent, steals, leaving; int beat, lastBeat, honks; double unseen = 9, away, held, going, rest, peace, keying, sinceKey = 9, plot = 15, look;
    public bool Present => unseen < 1; public int Id => bird?.Id ?? -1;
    public P2 At; public Doing Doing; public bool Honked;      // screen pixels, y down

    /// True once the goose was closed by somebody else, for example by holding Esc.
    public bool Step(double dt, bool wanted, bool mute, bool thief, bool hidden, bool typing, bool button, bool taken, bool wild = false, bool deaf = false)
    {
        link.CatBeat = ++beat; rest -= dt; away = hidden ? away + dt : 0; held = button ? held + dt : 0; peace -= dt;
        link.Wild = wild; link.HandsOff = hidden || (wild ? deaf : peace > 0 || taken || held > 0.5);      // not while something is being dragged, or when the cat has it
        // The best moment to steal a mouse: somebody is busy typing.
        sinceKey = typing ? 0 : sinceKey + dt; keying = sinceKey < 1.2 ? keying + dt : 0; plot -= dt;
        if (thief && !wild && keying > 4 && plot <= 0 && Present && (Doing == Doing.wander || Doing == Doing.sit || Doing == Doing.follow) && !link.HandsOff) { plot = M.random(45, 110); link.Send(Ask.steal); }
        int b = link.GooseBeat; if (b != lastBeat) { lastBeat = b; unseen = 0; } else unseen += dt;
        Honked = Present && link.Honks != honks; honks = link.Honks; At = new P2(link.GooseX, link.GooseY); Doing = link.Doing;

        if (bird != null && !Present && (look -= dt) <= 0) { look = 0.2; Vouch(); }
        bool stay = wanted && away < 3;
        if (bird != null && bird.HasExited)
        {
            bool own = leaving; bird.Dispose(); bird = null; leaving = false; unseen = 9; rest = 1;
            if (!own && !wild) return true;      // in destructive mode it just comes back
        }
        if (bird != null) { if (!leaving && (!stay || mute != silent || thief != steals)) { leaving = true; going = 0; link.GoHome = true; } else if (leaving && (going += dt) > 6) { going = 0; Shoo(); } }
        else if (stay && rest <= 0) { rest = 5; silent = mute; steals = thief; Start(); }
        return false;
    }
    /// Esc: it lets go this very moment, and stays away from the mouse for a while.
    public void Release() { link.Wild = false; if (Present) link.Send(Ask.letGo); peace = 20; plot = Math.Max(plot, 60); }
    void Start()
    {
        link.GoHome = false; leaving = false;
        var all = Process.GetProcessesByName("GooseDesktop"); bird = all.FirstOrDefault(Ours);       // still there from last time
        if (all.Length > 0) return;       // or somebody else's: one goose is enough, so wait until that one is gone
        try
        {
            string ini = Path.Combine(Folder, "config.ini"), old = File.ReadAllText(ini), s = old;
            void Put(string key, bool on) => s = Regex.Replace(s, "(?m)^" + key + "=\\w*", key + "=" + on);
            Put("EnableMods", true); Put("SilenceSounds", silent); Put("AttackRandomly", steals); if (s != old) File.WriteAllText(ini, s);
            bird = Process.Start(new ProcessStartInfo(File_) { WorkingDirectory = Folder, UseShellExecute = false });
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is Win32Exception) { rest = 60; }
    }
    /// The only mod is our own.
    public static bool Alone(string mods) { try { return Directory.GetFileSystemEntries(mods, "*", SearchOption.AllDirectories).All(f => f.Length > mods.Length + 1 && (f.Substring(mods.Length + 1) == "CatBridge" || f.Substring(mods.Length + 1) == @"CatBridge\CatBridge.dll")); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; } }
    /// It asks at every start whether mods are allowed. For our own mod the answer is yes. With any other mod in the folder, the person has to answer.
    void Vouch()
    {
        for (var h = IntPtr.Zero; (h = Native.FindWindowEx(IntPtr.Zero, h, "#32770", "Mod Enabler Warning")) != IntPtr.Zero;)
        {
            Native.GetWindowThreadProcessId(h, out int p); if (p == bird.Id && Alone(Path.Combine(Folder, @"Assets\Mods"))) { Native.PostMessage(h, 0x111, (IntPtr)6, IntPtr.Zero); return; }
        }
    }
    /// Until the answer is yes it cannot hear us, so it is closed the hard way.
    void Shoo() { try { bird?.Kill(); } catch (Exception e) when (e is Win32Exception || e is InvalidOperationException) { } }
    static bool Ours(Process p) { try { return string.Equals(p.MainModule.FileName, File_, StringComparison.OrdinalIgnoreCase); } catch (Exception e) when (e is Win32Exception || e is InvalidOperationException) { return false; } }
    public void Cat(double x, double y, double roomX, double roomY) { link.CatX = (float)x; link.CatY = (float)y; link.RoomX = (float)roomX; link.RoomY = (float)roomY; }
    public void Hold(bool on, double x, double y) { link.HeldX = (float)x; link.HeldY = (float)y; link.Held = on; }
    /// It was clicked, and that it does not forgive.
    public void Provoke() { if (Present && peace <= 0) { link.HandsOff = false; link.Send(Ask.steal); } }
    public void Send(Ask what) { if (Present && what != Ask.nothing) link.Send(what); }
    /// It reads this and walks out by itself. If this program is killed, it misses the cat after five seconds and leaves too.
    public void Dispose() { link.GoHome = true; if (!Present) Shoo(); bird?.Dispose(); link.Dispose(); }
}
