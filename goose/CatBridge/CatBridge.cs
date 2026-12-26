using System;
using System.Drawing;
using System.Windows.Forms;
using GooseShared;
using SamEngine;

/// Loaded by the goose. Tells the cat where the goose is, and does what the cat asks. Without a cat it does nothing.
public sealed class CatBridge : IMod
{
    internal static Link link; internal static float scaleX = 1, scaleY = 1, offX, offY;
    static int beat, asked; static float unseen, nextLook, last; static bool held; static Vector2 stood; static float shown, pushed; static int steal = -1, wander, mud, meme, note, gift, visit, flee, sit, follow, chase;

    void IMod.Init() { InjectionPoints.PreTickEvent += Before; InjectionPoints.PostTickEvent += After; }

    /// The cat's place, in the goose's own measure.
    internal static Vector2 Cat => new Vector2(link.CatX / scaleX - offX, link.CatY / scaleY - offY);
    internal static void Honk() { API.Goose.playHonckSound(); if (link != null) link.Honks++; }

    static void Before(GooseEntity g)
    {
        if (link == null)
        {
            if (Time.time < nextLook) return; nextLook = Time.time + 1;
            link = Link.Find(); if (link == null) return;
            asked = link.AskCount; beat = link.CatBeat; unseen = 0; var all = API.TaskDatabase.getAllLoadedTaskIDs();
            int Task(string id) => Array.IndexOf(all, id) < 0 ? -2 : API.TaskDatabase.getTaskIndexByID(id);       // asking for one it does not have opens a message box
            steal = Task("NabMouse"); wander = Task("Wander"); mud = Task("TrackMud"); meme = Task("CollectMeme"); note = Task("CollectNotepad"); gift = Task("CollectDonateWindow");
            visit = Task(CatVisit.Id); flee = Task(CatFlee.Id); sit = Task(CatSit.Id); follow = Task(CatFollow.Id); chase = Task(CatChase.Id);
        }
        // At most a tenth of a second for each tick, so a computer waking up doesn't look like a cat that left.
        float passed = Math.Min(0.1f, Time.time - last); last = Time.time;
        if (link.CatBeat != beat) { beat = link.CatBeat; unseen = 0; } else unseen += passed;
        if (link.GoHome || unseen > 5) { Cursor.Clip = Rectangle.Empty; Application.Exit(); return; }

        Focus(g.currentTask == steal);
        if (link.HandsOff && g.currentTask == steal && !(link.AskCount != asked && link.Asked == Ask.letGo)) Drop(g);
        if (link.Wild)      // out of control: it hears nothing, and only wants the mouse
        {
            asked = link.AskCount; if (steal >= 0 && !link.HandsOff && g.currentTask != steal && (Free(g) || g.currentTask == flee)) API.Goose.setCurrentTaskByID(g, "NabMouse", true);
            return;
        }
        if (link.AskCount == asked) return; asked = link.AskCount;
        switch (link.Asked)
        {
            case Ask.letGo: if (g.currentTask == steal) { Drop(g); API.Goose.setCurrentTaskByID(g, CatFlee.Id, false); Honk(); } break;
            case Ask.flee: if (Free(g)) { API.Goose.setCurrentTaskByID(g, CatFlee.Id, false); Honk(); } break;
            case Ask.visit: if (g.currentTask == wander) API.Goose.setCurrentTaskByID(g, CatVisit.Id, false); break;
            case Ask.steal: if (Free(g) && !link.HandsOff) API.Goose.setCurrentTaskByID(g, "NabMouse", true); break;
            case Ask.honk: Honk(); break;
            case Ask.sit: if (Free(g)) API.Goose.setCurrentTaskByID(g, CatSit.Id, false); break;
            case Ask.follow: if (Free(g)) API.Goose.setCurrentTaskByID(g, CatFollow.Id, false); break;
            case Ask.chase: if (Free(g) || g.currentTask == flee) { API.Goose.setCurrentTaskByID(g, CatChase.Id, false); Honk(); } break;
            case Ask.done: if (g.currentTask == sit || g.currentTask == follow || g.currentTask == chase) API.Goose.setTaskRoaming(g); break;
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int process);
    static readonly int me = System.Diagnostics.Process.GetCurrentProcess().Id; static IntPtr yours;
    /// The goose comes to the front when it bites the mouse. Whoever is typing gets the keyboard back at once.
    static void Focus(bool stealing)
    {
        var w = GetForegroundWindow(); if (w == IntPtr.Zero) return; GetWindowThreadProcessId(w, out int p);
        if (p != me) yours = w; else if (stealing && yours != IntPtr.Zero) { SetForegroundWindow(yours); yours = IntPtr.Zero; }
    }
    /// A goose with a window in its beak is not disturbed, or the window would be left hanging.
    static bool Free(GooseEntity g) => g.currentTask == wander || g.currentTask == mud || g.currentTask == visit || g.currentTask == sit || g.currentTask == follow || g.currentTask == chase;
    static void Drop(GooseEntity g) { Cursor.Clip = Rectangle.Empty; API.Goose.setTaskRoaming(g); }

    /// How far to the side of the cat there is room for a goose.
    internal static float Room => Math.Max(60, link.RoomX / scaleX);
    /// 1 where the goose just touches the cat.
    internal static float Near(Vector2 at) { var d = at - Cat; float x = d.x / Room, y = d.y / Math.Max(50, link.RoomY / scaleY); return (float)Math.Sqrt(x * x + y * y); }

    /// Two animals can't stand in the same place. The goose is the one that gives way.
    static void Apart(GooseEntity g)
    {
        float n = Near(g.position); if (n >= 1) return;
        var cat = Cat; var d = g.position - cat; if (Math.Abs(d.x) + Math.Abs(d.y) < 1) d = new Vector2(1, 0);
        var edge = cat + d * (1 / Math.Max(n, 0.02f)); var way = edge - g.position; float far = Vector2.Magnitude(way), step = Math.Min(far, 700 * Time.deltaTime); if (far > 0.01f) g.position += way * (step / far);
        // The cat is in the way: go around it, on the side that is nearer.
        var to = g.targetPos - g.position; if (to.x * d.x + to.y * d.y < 0 && Vector2.Magnitude(to) > 60) { var side = Vector2.Normalize(new Vector2(-d.y, d.x)); g.position += side * ((side.x * to.x + side.y * to.y < 0 ? -110 : 110) * Time.deltaTime); }
        pushed = 0.25f;
    }
    /// Whoever is pushed looks where it is going, so it never slides backwards.
    static void Face(GooseEntity g)
    {
        var went = g.position - stood; stood = g.position; pushed -= Time.deltaTime; float fast = Vector2.Magnitude(went) / Time.deltaTime;
        if (pushed <= 0 || fast > 2000) { shown = g.direction; return; }
        float want = fast > 25 ? (float)Math.Atan2(went.y, went.x) * SamMath.Rad2Deg : shown, turn = (want - shown) % 360; if (turn > 180) turn -= 360; if (turn < -180) turn += 360;
        shown += turn * Math.Min(1, 14 * Time.deltaTime); g.direction = shown;
    }
    static void Carry(GooseEntity g)
    {
        if (link.Held) { g.position = new Vector2(link.HeldX / scaleX - offX, link.HeldY / scaleY - offY); g.velocity = Vector2.zero; g.extendingNeck = true; }
        else if (held) Honk();      // how rude
        held = link.Held;
    }

    static void After(GooseEntity g)
    {
        if (link == null) return; Focus(g.currentTask == steal); Carry(g); if (!held && g.currentTask != steal) { Apart(g); if (g.currentTask != meme && g.currentTask != note && g.currentTask != gift) Face(g); }
        var real = Screen.PrimaryScreen.Bounds; var p = Cursor.Position; link.ScreenW = real.Width; link.ScreenH = real.Height;
        offX = p.X - Input.mouseX; offY = p.Y - Input.mouseY; if (Math.Abs(offX) < 60 && real.X == 0) offX = 0; if (Math.Abs(offY) < 60 && real.Y == 0) offY = 0;      // small differences are only the mouse moving
        scaleX = Reach.Wide(real.Width) / (float)real.Width; scaleY = Reach.High(real.Height) / (float)real.Height;
        link.GooseX = (g.position.x + offX) * scaleX; link.GooseY = (g.position.y + offY) * scaleY; int t = g.currentTask;
        link.Doing = t == steal ? Doing.steal : t == wander ? Doing.wander : t == mud ? Doing.mud : t == meme || t == note || t == gift ? Doing.fetch : t == visit ? Doing.visit : t == flee ? Doing.flee : t == sit ? Doing.sit : t == follow ? Doing.follow : t == chase ? Doing.chase : Doing.other;
        link.GooseBeat++;
    }

    /// The screen's true size, whatever Windows tells a program that knows nothing about zoom levels.
    static class Reach
    {
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int what);
        static int w, h;
        static void Ask() { if (w != 0) return; using (var g = Graphics.FromHwnd(IntPtr.Zero)) { var dc = g.GetHdc(); w = GetDeviceCaps(dc, 118); h = GetDeviceCaps(dc, 117); g.ReleaseHdc(dc); } }
        public static int Wide(int or) { Ask(); return w > 0 ? w : or; }
        public static int High(int or) { Ask(); return h > 0 ? h : or; }
    }
}

/// Walks up to the cat, stretches its neck and honks at it. Now and then it has this idea by itself.
public sealed class CatVisit : GooseTaskInfo
{
    public const string Id = "CatVisit";
    public CatVisit() { canBePickedRandomly = true; shortName = "Visit the cat"; description = "Walks up to the cat and honks."; taskID = Id; }
    sealed class Data : GooseTaskData { public float start, there = -1, side; }
    public override GooseTaskData GetNewTaskData(GooseEntity g) => new Data { start = Time.time, side = CatBridge.link != null && g.position.x < CatBridge.Cat.x ? -1 : 1 };
    public override void RunTask(GooseEntity g)
    {
        var d = (Data)g.currentTaskData; if (CatBridge.link == null || Time.time - d.start > 25) { API.Goose.setTaskRoaming(g); return; }
        var cat = CatBridge.Cat; var spot = cat + new Vector2(d.side * Math.Max(95, CatBridge.Room + 20), 0);
        if (d.there < 0)
        {
            API.Goose.setSpeed(g, Vector2.Distance(g.position, spot) > 500 ? GooseEntity.SpeedTiers.Charge : GooseEntity.SpeedTiers.Run); g.targetPos = spot;
            if (Vector2.Distance(g.position, spot) < 25) { d.there = Time.time; CatBridge.Honk(); }
        }
        else
        {
            API.Goose.setSpeed(g, GooseEntity.SpeedTiers.Walk); g.targetPos = g.position + new Vector2(-d.side * 2, 0); g.extendingNeck = true;      // face the cat
            if (Time.time - d.there > 2.2f) API.Goose.setTaskRoaming(g);
        }
    }
}

/// Runs for its life, away from the cat.
public sealed class CatFlee : GooseTaskInfo
{
    public const string Id = "CatFlee";
    public CatFlee() { canBePickedRandomly = false; shortName = "Flee from the cat"; description = "The cat hit it with a paw."; taskID = Id; }
    sealed class Data : GooseTaskData { public float start; public Vector2 to; }
    public override GooseTaskData GetNewTaskData(GooseEntity g)
    {
        var s = Screen.PrimaryScreen.Bounds; var from = CatBridge.link == null ? g.position + new Vector2(1, 0) : CatBridge.Cat; var way = Vector2.Normalize(g.position - from); if (way.x == 0 && way.y == 0) way = new Vector2(1, 0);
        var to = g.position + way * 520; bool out1 = to.x < 80 || to.x > s.Width - 80, out2 = to.y < 80 || to.y > s.Height - 80;
        if (out1) to.x = g.position.x - way.x * 520; if (out2) to.y = g.position.y - way.y * 520;       // a wall: slip past the cat instead
        return new Data { start = Time.time, to = new Vector2(SamMath.Clamp(to.x, 80, s.Width - 80), SamMath.Clamp(to.y, 80, s.Height - 80)) };
    }
    public override void RunTask(GooseEntity g)
    {
        var d = (Data)g.currentTaskData; API.Goose.setSpeed(g, GooseEntity.SpeedTiers.Charge); g.targetPos = d.to; g.extendingNeck = true;
        if (Time.time - d.start > 2.5f || Vector2.Distance(g.position, d.to) < 40) API.Goose.setTaskRoaming(g);
    }
}

/// Stands still and looks at the cat, which comes to sit or sleep beside it.
public sealed class CatSit : GooseTaskInfo
{
    public const string Id = "CatSit";
    public CatSit() { canBePickedRandomly = false; shortName = "Sit with the cat"; description = "Waits while the cat sits beside it."; taskID = Id; }
    sealed class Data : GooseTaskData { public float start; }
    public override GooseTaskData GetNewTaskData(GooseEntity g) => new Data { start = Time.time };
    public override void RunTask(GooseEntity g)
    {
        var d = (Data)g.currentTaskData; if (CatBridge.link == null || Time.time - d.start > 30) { API.Goose.setTaskRoaming(g); return; }
        var to = CatBridge.Cat - g.position; API.Goose.setSpeed(g, GooseEntity.SpeedTiers.Walk); g.targetPos = g.position + Vector2.Normalize(new Vector2(to.x, to.y * 0.4f)) * 0.5f;      // turns, but hardly moves
    }
}

/// Walks behind the cat like a duckling.
public sealed class CatFollow : GooseTaskInfo
{
    public const string Id = "CatFollow";
    public CatFollow() { canBePickedRandomly = false; shortName = "Follow the cat"; description = "Walks behind the cat."; taskID = Id; }
    sealed class Data : GooseTaskData { public float start; }
    public override GooseTaskData GetNewTaskData(GooseEntity g) => new Data { start = Time.time };
    public override void RunTask(GooseEntity g)
    {
        var d = (Data)g.currentTaskData; if (CatBridge.link == null || Time.time - d.start > 20) { API.Goose.setTaskRoaming(g); return; }
        var cat = CatBridge.Cat; float far = Vector2.Distance(cat, g.position);
        API.Goose.setSpeed(g, far > 170 ? GooseEntity.SpeedTiers.Run : GooseEntity.SpeedTiers.Walk);
        g.targetPos = far > CatBridge.Room + 16 ? cat + Vector2.Normalize(g.position - cat) * (CatBridge.Room + 10) : g.position;
    }
}

/// Its turn in a game of tag.
public sealed class CatChase : GooseTaskInfo
{
    public const string Id = "CatChase";
    public CatChase() { canBePickedRandomly = false; shortName = "Chase the cat"; description = "Runs after the cat until it has it."; taskID = Id; }
    sealed class Data : GooseTaskData { public float start; }
    public override GooseTaskData GetNewTaskData(GooseEntity g) => new Data { start = Time.time };
    public override void RunTask(GooseEntity g)
    {
        var d = (Data)g.currentTaskData; if (CatBridge.link == null) { API.Goose.setTaskRoaming(g); return; }
        float ran = Time.time - d.start; g.targetPos = CatBridge.Cat; g.extendingNeck = true; API.Goose.setSpeed(g, ran > 4 ? GooseEntity.SpeedTiers.Charge : GooseEntity.SpeedTiers.Run);     // it always wins in the end
        if (ran > 1 && CatBridge.Near(g.position) < 1.15f || ran > 7.5f) { CatBridge.Honk(); API.Goose.setTaskRoaming(g); }
    }
}
