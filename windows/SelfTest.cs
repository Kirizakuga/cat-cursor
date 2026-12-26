using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Threading;

/// The Mac app's checks, plus a few that only make sense on Windows. A scripted mouse is used, so the real pointer never moves.
static class SelfTest
{
    static readonly StringBuilder log = new StringBuilder(); static bool ok = true;
    static void Check(string n, bool b, object note = null) { log.AppendLine((b ? "PASS " : "FAIL ") + n + "  " + note); ok &= b; }
    static MouseSample At(double x, double y) => new MouseSample { p = new P2(x, y) };
    static HashSet<Act> Go(double secs, Follower f, Func<double, int, MouseSample> g) { var s = new HashSet<Act>(); for (int i = 0; i < (int)(secs * 60); i++) { f.step(1 / 60.0, g(i / 60.0, i)); s.Add(f.anim.act); } return s; }
    static Follower Fresh() { var f = new Follower { size = 0.72 }; f.jump(new P2(500, 500)); Go(1.5, f, (t, i) => At(500, 500)); return f; }
    static List<Act> Cues(double secs, Func<double, int, MouseSample> g) { var f = Fresh(); var l = new List<Act>(); for (int i = 0; i < (int)(secs * 60); i++) { f.step(1 / 60.0, g(i / 60.0, i)); if (f.cue is Act a) l.Add(a); } return l; }

    public static bool Logic(string path)
    {
        var f = Fresh(); Check("settles to idle", f.anim.act == Act.idle, f.anim.act);
        var paw = Rig.ProjectGround(M.cos(f.anim.heading) * 33, M.sin(f.anim.heading) * 33);
        Check("paws rest on the pointer", M.hypot(f.pos.x + paw.x * 0.72 - 500, f.pos.y + paw.y * 0.72 - 501) < 2);
        foreach (var (n, x, y) in new[] { ("right", 900.0, 500.0), ("left", 100, 500), ("up", 500, 900), ("down", 500, 100) }) { f = Fresh(); var r = Go(0.6, f, (t, i) => At(x, y)); Check("runs " + n, r.Contains(Act.run)); Check("catches up " + n, M.hypot(f.pos.x - x, f.pos.y - y) < 45, f.gap); }
        foreach (var (n, a) in new[] { ("right", 0f), ("left", M.PI), ("up", M.PI / 2), ("down", -M.PI / 2) }) foreach (var v in new[] { 60.0, 150, 400 })
            { f = Fresh(); Go(1, f, (t, i) => At(500 + Math.Cos(a) * v * t, 500 + Math.Sin(a) * v * t)); Check($"faces {n} when going {n} at {v}", M.abs(M.wrapAngle(f.anim.heading - a)) < 0.3f, f.anim.heading); }
        f = Fresh(); float worst = 0; Go(20, f, (t, i) =>
        {
            var m = At(500 + 380 * Math.Sin(t * 3.1) * Math.Cos(t * 1.7), 500 + 300 * Math.Sin(t * 2.3)); m.leftClicks = i % 47 == 0 ? 1 : 0; m.scroll = i % 200 < 30 ? 6 : 0;
            var p = f.anim.pose; worst = new[] { worst, p.head.Length, p.hip.Length, p.chest.Length, p.fl.Length }.Max(); if (float.IsNaN(worst)) worst = 999; return m;
        }); Check("body holds together", worst < 95, worst);
        f = Fresh(); for (int i = 0; i < 40; i++) { var m = At(900, 500); m.leftClicks = 1; f.step(0.5, m); } Check("survives a slow computer", f.anim.pose.head.Length < 95);
        f = Fresh(); Check("slow move walks", Go(1, f, (t, i) => At(500 + 90 * t, 500)).Contains(Act.walk));
        MouseSample Still500(Action<int, Box> c, int i) { var b = new Box { m = At(500, 500) }; c(i, b); return b.m; }
        bool Does(double secs, Act a, Action<int, Box> c) { f = Fresh(); return Go(secs, f, (t, i) => Still500(c, i)).Contains(a); }
        Check("left click", Does(0.1, Act.leftPaw, (i, b) => b.m.leftClicks = i == 2 ? 1 : 0)); Check("right click", Does(0.1, Act.rightPaw, (i, b) => b.m.rightClicks = i == 2 ? 1 : 0)); Check("middle click", Does(0.1, Act.bothPaws, (i, b) => b.m.otherClicks = i == 2 ? 1 : 0));
        f = Fresh(); Check("drag", Go(0.5, f, (t, i) => { var m = At(500 + 100 * t, 500); m.left = true; m.leftClicks = i == 0 ? 1 : 0; return m; }).Contains(Act.drag));
        Go(1, f, (t, i) => At(550, 500)); Check("drag ends", f.anim.act == Act.idle, f.anim.act);
        Check("scroll rolls", Does(0.4, Act.roll, (i, b) => b.m.scroll = 4)); Go(1, f, (t, i) => At(500, 500)); Check("roll ends", f.anim.act == Act.idle, f.anim.act);
        Check("volume talks", Does(0.1, Act.meow, (i, b) => b.m.volume = i == 1 ? 0.5f : (float?)null)); Check("busy waits", Does(0.2, Act.loading, (i, b) => b.m.busy = true));
        f = Fresh(); var s = Go(1.6, f, (t, i) => At(500 + 35 * Math.Sin(t * 2 * Math.PI * 3), 500)); Check("gentle shake purrs", s.Contains(Act.purr) && !s.Contains(Act.fall));
        f = Fresh(); s = Go(1.6, f, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)); Check("hard shake falls", s.Contains(Act.fall) && !s.Contains(Act.purr));
        foreach (var (n, wide, fast, a) in new[] { ("spinning", 150.0, 4.0, Act.fall), ("purring", 35.0, 3.0, Act.purr) })
        {
            f = Fresh(); for (int i = 0; i < 200 && f.anim.act != a; i++) f.step(1 / 60.0, At(500 + wide * Math.Sin(i / 60.0 * 2 * Math.PI * fast), 500));
            int stalls = 0, busy = 0; double far = 0; for (int i = 0; i < 100; i++) { double q = i / 60.0 * 2.2; var p = f.pos; f.step(1 / 60.0, At(500 + 400 * Math.Sin(q), 900 - 400 * Math.Cos(q))); if (f.anim.act == a) busy++; if (i > 30) { far = Math.Max(far, f.gap); if (M.hypot(f.pos.x - p.x, f.pos.y - p.y) < 2) stalls++; } }
            Check("glides along while " + n, stalls == 0 && busy == 100 && far < 260, $"{stalls} stalls, {busy} frames, {far:0} away");
        }
        f = Fresh(); s = Go(60, f, (t, i) => At(500, 500)); Check("sits, then sleeps", s.Contains(Act.sit) && f.anim.act == Act.sleep); Check("wakes", Go(0.3, f, (t, i) => At(530, 500)).Contains(Act.wake));
        f = Fresh(); f.allowSleep = false; Check("no nap when off", !Go(60, f, (t, i) => At(500, 500)).Contains(Act.sleep));
        f = Fresh(); f.allowSleep = false; s = Go(400, f, (t, i) => At(500, 500)); Check("does every little thing while it waits", Acts.Fidgets.All(s.Contains), string.Join(" ", Acts.Fidgets.Where(a => !s.Contains(a))));
        f = Fresh(); bool yawned = false; for (int i = 0; i < 60 * 60 && f.anim.act != Act.sleep; i++) { f.step(1 / 60.0, At(500, 500)); if (f.anim.act != Act.sleep) yawned = f.anim.act == Act.yawn; } Check("yawns before it sleeps", yawned && f.anim.act == Act.sleep);
        f = Fresh(); s = Go(1.2, f, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)); Check("shakes itself after a fall", s.Contains(Act.fall) && Go(4, f, (t, i) => At(500, 500)).Contains(Act.shake) && f.anim.act == Act.idle, f.anim.act);
        foreach (var a in Acts.Fidgets.Where(x => x.Idles()).Concat(new[] { Act.shake })) foreach (float way in new[] { -2.35f, -0.8f })
            {
                var q = new Animator { heading = way }; q.play(Act.sit); for (int i = 0; i < 60; i++) q.step(1 / 60f); q.play(a); float body = 0; for (int i = 0; i < 60 * 4; i++) { q.step(1 / 60f); body = new[] { body, q.pose.head.Length, q.pose.fl.Length, q.pose.fr.Length, q.pose.hl.Length, q.pose.hr.Length }.Max(); }
                Check($"{a} holds together, seen from {(way < -1.6f ? "left" : "right")}", body < 95 && q.finished, body);
                f = Fresh(); f.anim.play(a, true); Go(0.4, f, (t, i) => At(500, 500)); bool began = f.anim.act == a; Go(0.1, f, (t, i) => At(600, 500)); Check(a + " stops when the mouse moves", began && f.anim.act != a, f.anim.act);
            }
        MouseSample Keys(int i, int every) { var m = At(500, 500); m.typed = i % every == 0; return m; }
        Follower Typist() { var q = Fresh(); q.slams = true; return q; }
        f = Typist(); s = Go(3, f, (t, i) => Keys(i, 9)); Check("pulls out a keyboard when you type", f.anim.act == Act.type && f.anim.keys.show == 1 && f.anim.keys.heat > 0.1f, f.anim.keys.heat); Check("and stays where it is", M.hypot(f.pos.x - 500, f.pos.y - 500) < 45, f.gap);
        Go(1, f, (t, i) => At(500, 500)); Check("stops slamming when you stop", f.anim.act == Act.type && f.anim.keys.since > 0.9f, f.anim.keys.since); Go(1.2, f, (t, i) => At(500, 500)); Check("then puts it away", f.anim.act != Act.type && f.anim.keys.show == 0, f.anim.act);
        f = Typist(); Go(2, f, (t, i) => Keys(i, 9)); Go(0.4, f, (t, i) => At(700, 500)); Check("drops the keyboard when the mouse moves", f.anim.act != Act.type && f.anim.keys.show == 0, f.anim.act);
        f = Typist(); Check("one key is not typing", !Go(3, f, (t, i) => { var m = At(500, 500); m.typed = i == 5 || i == 10; return m; }).Contains(Act.type)); f = Fresh(); Check("no keyboard when off", !Go(3, f, (t, i) => Keys(i, 9)).Contains(Act.type));
        f = Typist(); Check("never sleeps while you type", !Go(120, f, (t, i) => Keys(i, 30)).Contains(Act.sleep));
        f = Typist(); float reach = 0; for (int i = 0; i < 1200; i++) { f.step(1 / 60.0, Keys(i, 4)); reach = new[] { reach, f.anim.pose.head.Length, f.anim.pose.fl.Length, f.anim.pose.fr.Length }.Max(); } Check("slamming holds together", reach < 95, reach);
        // The goose, without a real one: what does the cat answer?
        List<Ask> Meet(Follower q, double sec, double dx, double dy, Doing does, Func<int, MouseSample> mouse = null, int honkAt = -1, Action<int> each = null)
        {
            var said = new List<Ask>(); for (int i = 0; i < sec * 60; i++) { q.goose = new P2(500 + dx, 500 + dy); q.gooseDoes = does; q.honked = i == honkAt; q.step(1 / 60.0, mouse == null ? At(500, 500) : mouse(i)); if (q.ask != Ask.nothing) said.Add(q.ask); each?.Invoke(i); }
            return said;
        }
        var acts = new HashSet<Act>(); f = Fresh(); var asks = Meet(f, 3, 80, 0, Doing.wander, each: i => acts.Add(f.anim.act)); Check("a goose that comes too close gets one paw", asks.SequenceEqual(new[] { Ask.flee }) && acts.Contains(Act.leftPaw), string.Join(" ", asks));
        f = Fresh(); asks = Meet(f, 3, 600, 0, Doing.wander); Check("a goose far away is left alone", asks.Count == 0 && !f.Watching);
        f = Fresh(); Meet(f, 1, 100, 0, Doing.fetch); float east = f.anim.heading; f = Fresh(); Meet(f, 1, -100, 0, Doing.fetch); Check("turns to look at the goose", M.abs(M.wrapAngle(east)) < 0.4f && M.abs(M.wrapAngle(f.anim.heading - M.PI)) < 0.4f, east + " " + f.anim.heading);
        f = Fresh(); asks = Meet(f, 5, 80, 0, Doing.fetch); Check("does not hit a goose that carries something", asks.Count == 0);
        f = Typist(); acts.Clear(); asks = Meet(f, 6, 80, 0, Doing.visit, i => Keys(i, 9), 200, i => { if (i > 60) acts.Add(f.anim.act); }); Check("the goose does not disturb the typing", asks.Count == 0 && acts.SetEquals(new[] { Act.type }), string.Join(" ", acts));
        f = Fresh(); acts.Clear(); Meet(f, 2, 200, 0, Doing.wander, null, 60, i => acts.Add(f.anim.act)); Check("a honk makes it jump", acts.Contains(Act.shake)); f = Fresh(); Go(60, f, (t, i) => At(500, 500)); bool slept = f.anim.act == Act.sleep; Meet(f, 0.2, 200, 0, Doing.wander, null, 5); Check("a honk wakes it", slept && f.anim.act == Act.wake, f.anim.act);
        f = Fresh(); double seenAt = -1; asks = new List<Ask>(); for (int i = 0; i < 180; i++) { var m = At(500 + i * 4, 500); f.goose = new P2(m.p.x + 20, 500); f.gooseDoes = Doing.steal; f.step(1 / 60.0, m); if (f.ask != Ask.nothing) { asks.Add(f.ask); if (seenAt < 0) seenAt = i / 60.0; } } Check("takes the mouse back from the goose", asks.FirstOrDefault() == Ask.letGo && seenAt > 1.4 && seenAt < 1.8, seenAt);
        f = Fresh(); asks = Meet(f, 88, 900, 0, Doing.wander); Check("calls the goose when bored", asks.Contains(Ask.visit) && asks.All(x => x == Ask.visit) && asks.Count < 4, asks.Count); Meet(f, 5, 900, 0, Doing.wander); asks = Meet(f, 120, 900, 0, Doing.wander); Check("but not in an empty room", asks.Count == 0, asks.Count);
        using (var one = Link.Create("CatCursor.Test")) using (var two = Link.Find("CatCursor.Test")) { one.CatX = 12.5f; one.Send(Ask.visit); two.Doing = Doing.mud; two.GooseY = -7; Check("cat and goose read each other", two.CatX == 12.5f && two.AskCount == 1 && two.Asked == Ask.visit && one.Doing == Doing.mud && one.GooseY == -7); } Check("no cat, no link", Link.Find("CatCursor.Test") == null);
        // A cat that lives by itself, with a goose that does as it is told.
        var home = new Roamer.Room { l = 60, r = 1860, b = -1000, t = -120 };
        for (int mode = 0; mode < 2; mode++)
        {
            var plans = new Dictionary<Plan, int>(); var stages = new HashSet<string>(); f = Fresh(); f.slams = true; f.toy = Plaything.yarn; f.jump(new P2(900, -500)); var cat = new Roamer(); var g = new FakeGoose { at = new P2(400, -300) }; var mouse = new P2(900, -500); int outside = 0, frames = 60 * 60 * 40, notes = 0, held = 0, grabs = 0, overlaps = 0; double long1 = 0, since = 0, fast = 0, limb = 0; var before = Plan.rest; bool gripped = false; acts.Clear();
            for (int i = 0; i < frames; i++)
            {
                if (i % 900 == 0) mouse = new P2(M.random(100, 1800), M.random(-950, -150)); if (cat.holds) { mouse = cat.Spot; held++; }
                if (cat.holds && !gripped) grabs++; gripped = cat.holds;
                if (mode == 0) { if (g.does != Doing.steal && M.hypot((g.at.x - f.pos.x) / g.room, (g.at.y - f.pos.y) / Follower.RoomY) < 0.8) overlaps++; g.room = f.RoomX; g.Step(1 / 60.0, f.pos, mouse); f.goose = g.at; f.gooseDoes = g.does; f.honked = g.honk; }
                var m = cat.Step(1 / 60.0, f, At(mouse.x, mouse.y), home, true); var was1 = f.pos; f.step(1 / 60.0, m); g.Hear(f.ask != Ask.nothing ? f.ask : cat.ask); acts.Add(f.anim.act);
                fast = Math.Max(fast, M.hypot(f.pos.x - was1.x, f.pos.y - was1.y) * 60); limb = Math.Max(limb, f.anim.pose.head.Length);
                if (cat.plan != before) { plans.TryGetValue(cat.plan, out int c); plans[cat.plan] = c + 1; before = cat.plan; since = 0; } else since += 1 / 60.0; long1 = Math.Max(long1, since); stages.Add(cat.plan + "" + cat.stage);
                if (cat.dropped) notes++; if (cat.plan != Plan.fetch && cat.plan != Plan.stroll && (f.pos.x < -40 || f.pos.x > 1960 || f.pos.y > 0 || f.pos.y < -1100)) outside++;
            }
            string all = string.Join(" ", plans.OrderBy(x => x.Key).Select(x => x.Key + ":" + x.Value)), who = mode == 0 ? " with a goose" : " alone";
            var want = Enum.GetValues(typeof(Plan)).Cast<Plan>().Where(p => p != Plan.pet && p != Plan.wreck && (mode == 0 || p != Plan.pounce && p != Plan.rescue && !Roamer.Cute.Contains(p))).ToArray();
            Check("does everything" + who, want.All(plans.ContainsKey), all); Check("never gets stuck" + who, long1 < 30, long1); Check("stays on the screen" + who, outside == 0, outside); Check("holds together" + who, limb < 95 && fast < 900, limb + " " + fast);
            Check("brings notes" + who, notes > 3, notes); Check("steals the mouse, but not for long" + who, grabs > 2 && held / 60.0 / grabs < 3.5, grabs + " times, " + held / 60.0 / Math.Max(1, grabs) + " s"); if (mode == 0) Check("cat and goose don't stand in each other", overlaps < frames / 500, overlaps + " of " + frames); if (mode == 0) Check("gets to the end of every game", new[] { "cuddle2", "nap2", "parade1", "tag2", "pounce2", "rescue1" }.All(stages.Contains) && acts.Contains(Act.purr) && acts.Contains(Act.sleep), string.Join(" ", stages.OrderBy(x => x)));
        }
        {
            int Typed(Func<int, (bool input, bool mouse)> w) { var q = new TypingGuess(); int n = 0; for (int i = 0; i < 600; i++) { var (a, b) = w(i); if (q.Step(1 / 60.0, a, b)) n++; } return n; }
            Check("a mouse movement is not typing, even when it arrives late", Typed(i => (i % 5 == 0, i % 5 == 1)) == 0 && Typed(i => (i % 60 == 0, i % 60 == 2)) == 0 && Typed(i => (i % 2 == 0, i % 2 == 1)) == 0); int keysSeen = Typed(i => (i % 9 == 0, false)); Check("keys still count as typing", keysSeen >= 60, keysSeen);
            var cat = new Roamer(); f = Fresh(); f.jump(new P2(500, -500)); P2 mouse = new P2(1000, -500); double hit = -1; for (int i = 0; i < 60 * 9 && hit < 0; i++) { f.goose = i < 180 ? new P2(200 + i * 4, -500) : mouse; f.gooseDoes = Doing.steal; f.step(1 / 60.0, cat.Step(1 / 60.0, f, At(mouse.x, mouse.y), home, false)); if (cat.ask == Ask.letGo) hit = i / 60.0; } Check("roaming, it lets the goose steal first", hit > 4.4 && hit < 8.5, hit);
        }
        {
            // Picking them up: a pointer that comes by itself, then a click, a drag, and an animal that walks under a resting pointer.
            var q = new Grip(); void At2(double x, bool moved, bool down, double cx = 100) => q.Feel(cx, 100, 30, 30, x, 100, moved, down, true, 1);
            At2(0, false, false); At2(95, true, false); bool armed = q.Armed; At2(95, false, true); At2(97, true, true); bool still = q.Pressed && !q.Held; At2(97, false, false); Check("a click on an animal is a click", armed && still && q.Clicked && !q.Pressed);
            q = new Grip(); At2(0, false, false); At2(95, true, false); At2(95, false, true); At2(140, true, true, 100); bool lifted = q.Held; At2(300, true, true, 300); At2(300, false, false, 300); Check("a drag picks it up and puts it down", lifted && !q.Held && !q.Clicked);
            q = new Grip(); At2(95, false, false, 300); At2(95, false, false, 100); At2(95, false, true, 100); Check("an animal under a resting pointer takes no click", !q.Armed && !q.Pressed); q = new Grip(); At2(0, false, true); At2(95, true, true); Check("dragging something over it does nothing", !q.Armed && !q.Held);
            var cat = new Roamer(); f = Fresh(); f.jump(new P2(900, -500)); for (int i = 0; i < 60; i++) f.step(1 / 60.0, cat.Step(1 / 60.0, f, At(900, -480), home, true)); acts.Clear(); double off = 0;
            for (int i = 0; i < 120; i++) { cat.grabbed = true; var m = At(900 - i * 5, -480); m.left = true; f.step(1 / 60.0, cat.Step(1 / 60.0, f, m, home, true)); if (i > 20) { acts.Add(f.anim.act); off = Math.Max(off, Math.Abs(f.pos.x - m.p.x)); } } cat.grabbed = false; bool hung = acts.SetEquals(new[] { Act.held }); acts.Clear();
            for (int i = 0; i < 90; i++) { f.step(1 / 60.0, cat.Step(1 / 60.0, f, At(305, -480), home, true)); acts.Add(f.anim.act); } Check("hangs from the hand, then shakes itself", hung && off < 40 && acts.Contains(Act.shake) && !acts.Contains(Act.held) && f.pos.x < 450, off + " " + f.pos.x + " " + hung + " " + string.Join(" ", acts));
            f = Fresh(); double close = 999; for (int i = 0; i < 90; i++) { f.goose = new P2(515, 500); f.gooseDoes = Doing.steal; f.step(1 / 60.0, At(500, 500)); if (i > 45) close = Math.Min(close, Math.Abs(f.pos.x - 515)); } Check("runs beside a thief, not inside it", close > 45, close);
        }
        {
            string mods = Path.Combine(Store.Folder, "Mods"); if (Directory.Exists(mods)) Directory.Delete(mods, true); Directory.CreateDirectory(Path.Combine(mods, "CatBridge")); File.WriteAllText(Path.Combine(mods, @"CatBridge\CatBridge.dll"), ""); bool alone = Goose.Alone(mods);
            Directory.CreateDirectory(Path.Combine(mods, "Other")); bool folder = Goose.Alone(mods); Directory.Delete(Path.Combine(mods, "Other")); File.WriteAllText(Path.Combine(mods, @"CatBridge\Extra.dll"), ""); Check("vouches for its own mod only", alone && !folder && !Goose.Alone(mods) && !Goose.Alone(mods + "none"));
        }
        // Destructive mode: everything the person cannot do any more, and the one way out.
        {
            var down = new HashSet<int>(); var chord = new Chord(); bool Keys5(params int[] k) { down = new HashSet<int>(k); return chord.Step(down.Contains); }
            bool few = Keys5(0x11, 0x12, 'Q', 'T') || Keys5(0x11, 0x12, 0x14, 'Q') || Keys5(0x14, 'Q', 'T'), one1 = Keys5(0x11, 0x12, 0x14, 'Q', 'T'), hold = Keys5(0x11, 0x12, 0x14, 'Q', 'T'), slip = Keys5(0x11, 0x14, 'Q', 'T') || Keys5(0x11, 0x12, 0x14, 'Q', 'T'); Keys5(); Check("five keys at once, once for each press", !few && one1 && !hold && !slip && Keys5(0x11, 0x12, 0x14, 'Q', 'T'));
            int stuck = 1; Check("the hand does nothing, but no button gets stuck", Clamp.Eats(0x200, ref stuck) && Clamp.Eats(0x201, ref stuck) && !Clamp.Eats(0x202, ref stuck) && Clamp.Eats(0x202, ref stuck) && Clamp.Eats(0x20A, ref stuck));
            Check("knows a window from the furniture", Bouncer.Counts("Notepad", 0xCF0000, 0, false, 800, 600) && Bouncer.Counts("#32770", 0xC80000, 0, true, 300, 200) && !Bouncer.Counts("Shell_TrayWnd", 0, 0, false, 1920, 48) && !Bouncer.Counts("Ghost", 0xCF0000, 0, false, 800, 600) && !Bouncer.Counts("#32768", 0, 0, false, 200, 300) && !Bouncer.Counts("X", 0xCF0000, 0x80, false, 800, 600) && !Bouncer.Counts("X", 0, 0, true, 800, 600));

            var cat = new Roamer(); f = Fresh(); f.slams = true; f.jump(new P2(900, -500)); var g = new FakeGoose { at = new P2(400, -300) }; var mouse = new P2(900, -500); double wait = 5, open = 0, slowest = 0; int hits = 0, near = 0, held1 = 0, asked = 0; P2? x = null; acts.Clear();
            for (int i = 0; i < 60 * 60 * 5; i++)
            {
                cat.wild = true; if (x == null && (wait -= 1 / 60.0) < 0) { x = new P2(M.random(0, 1900), M.random(-900, 0)); open = 0; } cat.prey = x; open += 1 / 60.0;
                g.room = f.RoomX; if (g.does != Doing.steal) g.does = Doing.steal; if (i % 200 == 0) mouse = new P2(M.random(100, 1800), M.random(-950, -150)); g.Step(1 / 60.0, f.pos, mouse); f.goose = g.at; f.gooseDoes = Doing.steal; f.honked = false;
                var m = At(mouse.x, mouse.y); m.typed = i % 9 == 0; m.leftClicks = i % 50 == 0 ? 1 : 0; f.step(1 / 60.0, cat.Step(1 / 60.0, f, m, home, true)); acts.Add(f.anim.act); if (cat.holds) held1++; if (cat.ask != Ask.nothing || f.ask != Ask.nothing) asked++;
                if (cat.struck) { hits++; slowest = Math.Max(slowest, open); x = null; wait = M.random(0, 4); }
                if (M.hypot((g.at.x - f.pos.x) / g.room, (g.at.y - f.pos.y) / Follower.RoomY) < 0.8) near++;
            }
            Check("hits every new window within two seconds", hits > 60 && slowest < 2 && acts.Contains(Act.bothPaws), hits + " " + slowest); Check("out of control, it keeps out of the goose", near < 60, near + " of 18000"); Check("it never frees the mouse or stops to type", held1 == 0 && asked == 0 && !acts.Contains(Act.type), asked);
            cat.wild = false; cat.Step(1 / 60.0, f, At(900, -500), home, true); Check("and calms down when it ends", cat.plan == Plan.rest && !cat.muddy && !f.friends, cat.plan);

            // A real window, but only one of our own.
            int mine = System.Diagnostics.Process.GetCurrentProcess().Id; System.Windows.Forms.Form Win() { var w = new System.Windows.Forms.Form { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Left = 0, Top = 0, Width = 200, Height = 120, Opacity = 0.01 }; w.Show(); System.Windows.Forms.Application.DoEvents(); return w; }
            var early = Win(); var b = new Bouncer { only = mine }; b.Begin(); b.Step(1, -1); bool calm1 = b.Corner == null; var late = Win(); int refused = 0; var stubborn = Win(); stubborn.FormClosing += (o, e) => { if (refused++ >= 0) e.Cancel = true; };
            for (int i = 0; i < 40; i++) { b.Step(0.5, -1); if (b.Corner != null) b.Strike(); System.Windows.Forms.Application.DoEvents(); }
            Check("closes what was opened later, and only that", calm1 && early.Visible && !late.Visible, early.Visible + " " + late.Visible); Check("asks three times, and never by force", stubborn.Visible && refused == 3, refused); early.Dispose(); stubborn.Dispose();
        }
        // The person always wins.
        (Roamer cat, Follower f) Thief() { var q = Fresh(); q.slams = true; q.jump(new P2(900, -500)); var c = new Roamer(); c.Step(1 / 60.0, q, At(900, -500), home, true); c.Begin(Plan.steal); for (int i = 0; i < 600 && !c.holds; i++) q.step(1 / 60.0, c.Step(1 / 60.0, q, At(1200, -500), home, true)); return (c, q); }
        bool Freed(Func<int, P2, MouseSample> hand) { var (c, q) = Thief(); if (!c.holds) return false; for (int i = 0; i < 40 && c.holds; i++) q.step(1 / 60.0, c.Step(1 / 60.0, q, hand(i, c.Spot), home, true)); return !c.holds; }
        Check("holds on when nobody minds", !Freed((i, p) => At(p.x + 0.7, p.y - 0.7))); Check("lets go when you pull", Freed((i, p) => At(p.x + 12, p.y))); Check("lets go when you click", Freed((i, p) => { var m = At(p.x, p.y); m.leftClicks = i == 5 ? 1 : 0; return m; })); Check("lets go when you type", Freed((i, p) => { var m = At(p.x, p.y); m.typed = i == 5; return m; }));
        {
            var cat = new Roamer(); f = Typist(); f.jump(new P2(900, -500)); for (int i = 0; i < 60 * 20; i++) f.step(1 / 60.0, cat.Step(1 / 60.0, f, At(200, -200), home, true)); acts.Clear(); P2 here = default; double off = 0;
            for (int i = 0; i < 60 * 8; i++) { var m = At(200, -200); m.typed = i % 9 == 0; f.step(1 / 60.0, cat.Step(1 / 60.0, f, m, home, true)); if (i == 60) here = f.pos; if (i > 60) { acts.Add(f.anim.act); off = Math.Max(off, M.hypot(f.pos.x - here.x, f.pos.y - here.y)); } }
            Check("roaming, it still stops and slams while you type", acts.SetEquals(new[] { Act.type }) && off < 40, string.Join(" ", acts) + " " + off);
            for (int i = 0; i < 60 * 4; i++) f.step(1 / 60.0, cat.Step(1 / 60.0, f, At(200, -200), home, true)); acts.Clear();
            for (int i = 0; i < 90; i++) { var m = At(f.pos.x, f.pos.y + 20); m.leftClicks = i == 0 ? 1 : 0; f.step(1 / 60.0, cat.Step(1 / 60.0, f, m, home, true)); acts.Add(f.anim.act); } Check("purrs when you click on it", cat.plan == Plan.pet && acts.Contains(Act.purr), cat.plan + " " + string.Join(" ", acts));
            cat.Leave(f); for (int i = 0; i < 60; i++) f.step(1 / 60.0, At(200, -200)); Check("comes back to the mouse", M.hypot(f.pos.x - 200, f.pos.y + 200) < 45 && !f.roams);
        }
        Check("every note has a text", Enumerable.Range(0, Litter.Notes).All(i => Lang.English.texts.ContainsKey("note." + i)));
        using (var b = new Bitmap(900, 300)) { using (var g = Graphics.FromImage(b)) { g.Clear(Color.SlateGray); int i = 0; foreach (var l in new[] { "en", "fr", "ja", "zh-Hans" }) { Lang.Use(l); var st = g.Save(); g.TranslateTransform(10 + i * 222, 10); Litter.Write(g, 210, 130, 1, Lang.L("note." + (i == 1 ? 1 : 0))); g.Restore(st); i++; } Lang.Use("en"); for (i = 0; i < 12; i++) { var st = g.Save(); g.TranslateTransform(20 + i * 60, 190 + (i % 2) * 22); Litter.Paw(g, 32, 0); g.Restore(st); } } b.Save(Path.ChangeExtension(path, null) + "-litter.png", ImageFormat.Png); }
        Follower Left(Plaything toy) { var q = Fresh(); q.toy = toy; return q; }
        f = Left(Plaything.yarn); Check("does not play too soon", !Go(8, f, (t, i) => At(500, 500)).Contains(Act.play)); s = Go(40, f, (t, i) => At(500, 500));
        Check("plays when left alone, with breaks", s.Contains(Act.play) && s.Contains(Act.sit) && !s.Contains(Act.sleep)); Go(40, f, (t, i) => At(500, 500)); Check("sleeps after playing", f.anim.act == Act.sleep);
        f = Left(Plaything.fish); Check("plays nothing while you type", !Go(60, f, (t, i) => { var m = At(500, 500); m.typed = i % 60 == 0; return m; }).Contains(Act.play));
        foreach (var toy in Toys.Real)
        {
            f = Left(toy); Go(18, f, (t, i) => At(500, 500)); Check("plays with " + toy, f.anim.act == Act.play && f.anim.toy == toy && f.anim.toyShow > 0.95f);
            float jump = 0, body = 0; var old = toy.At(0).p; for (int i = 1; i < 3000; i++) { var here = toy.At(i / 120f).p; jump = Math.Max(jump, (here - old).Length); old = here; }
            var a = new Animator { toys = toy }; a.play(Act.play); for (int i = 0; i < 1500; i++) { a.step(1 / 60f); body = new[] { body, a.pose.head.Length, a.pose.fl.Length, a.pose.hl.Length }.Max(); }
            Check(toy + " moves smoothly", jump < 5 && body < 95, jump + " " + body);
            Go(0.1, f, (t, i) => At(560, 500)); Check("drops the " + toy + " when the mouse moves", f.anim.act != Act.play); Go(0.4, f, (t, i) => At(560, 500)); Check("and it is gone", f.anim.toyShow < 0.02f);
        }
        f = Left(Plaything.none); Check("no toy, no play", !Go(39, f, (t, i) => At(500, 500)).Contains(Act.play)); f = Left(Plaything.any); Go(18, f, (t, i) => At(500, 500)); Check("surprise picks a real toy", Toys.Real.Contains(f.anim.toy) && f.anim.act == Act.play);
        Check("one sound per click", Cues(1, (t, i) => Still500((n, b) => b.m.leftClicks = n == 2 ? 1 : 0, i)).SequenceEqual(new[] { Act.leftPaw })); Check("one sound per scroll", Cues(1, (t, i) => Still500((n, b) => b.m.scroll = 4, i)).SequenceEqual(new[] { Act.roll }));
        Check("one sound per volume change", Cues(1, (t, i) => Still500((n, b) => b.m.volume = n == 1 ? 0.5f : (float?)null, i)).SequenceEqual(new[] { Act.meow }));
        Check("hard shake sounds once", Cues(1.6, (t, i) => At(500 + 150 * Math.Sin(t * 2 * Math.PI * 4), 500)).SequenceEqual(new[] { Act.fall })); Check("moving and resting are silent", Cues(60, (t, i) => At(500 + Math.Min(400, 300 * t), 500)).Count == 0);
        var broken = Sounds.Broken(); Check("every sound is there", broken.Length == 0, string.Join(" ", broken));
        f = Fresh(); Go(0.6, f, (t, i) => At(900, 500)); Go(1.5, f, (t, i) => At(900, 500)); Check("turns back to face you", M.abs(M.wrapAngle(f.anim.heading + 0.8f)) < 0.1f, f.anim.heading);
        var js = new System.Web.Script.Serialization.JavaScriptSerializer(); int lost = 0;
        for (int i = 0; i < 200; i++) { var r = Style.Surprise(); if (Style.FromJson(js.Deserialize<Dictionary<string, object>>(js.Serialize(r.ToJson()))).Key != r.Key) lost++; } Check("styles survive saving", lost == 0, lost);
        var mac = Style.FromJson(js.Deserialize<Dictionary<string, object>>("{\"id\":\"X\",\"name\":\"From a Mac\",\"animal\":\"fox\",\"pattern\":2,\"accessory\":\"bow\",\"fluff\":2.4000000953674316,\"nose\":true,\"emoji\":\"\U0001F438\"}")); Check("opens a style made on a Mac", mac.animal == Animal.fox && mac.pattern == Pattern.tuxedo && mac.accessory == Accessory.bow && mac.nose);
        var a1 = new Model(); a1.set.sounds = false; a1.set.soundVolume = 0.3; a1.Select("marmalade"); a1.Edit(x => x.fur = "3366FF"); a1.Edit(x => x.name = "Blue"); Check("editing a built-in makes one copy", a1.custom.Count == 1 && a1.Current.name == "Blue" && Style.Builtins[1].fur == "F08C2E");
        a1.Save(); var b1 = new Model(); Check("settings and styles survive a restart", b1.custom.Count == 1 && b1.Current.Key == a1.Current.Key && !b1.set.sounds && b1.set.soundVolume == 0.3); b1.Remove(b1.Current); Check("delete falls back to Midnight", b1.custom.Count == 0 && b1.Current.id == "midnight"); b1.Save();
        var en = Lang.English.texts; var ids = Lang.All.Where(l => l.file == null).Select(l => l.id).ToArray(); Check("ships five languages", new[] { "en", "zh-Hans", "fr", "ja", "es" }.All(ids.Contains), string.Join(" ", ids));
        foreach (var l in Lang.All.Where(l => l.file == null && l.id != "en")) { var gone = en.Keys.Where(k => Language.Base(k) == k && !l.texts.ContainsKey(k)).ToArray(); Check(l.code + " is complete", gone.Length == 0, string.Join(" ", gone)); }
        var need = Enum.GetNames(typeof(Act)).Select(x => "move." + x).Concat(Enum.GetNames(typeof(Plaything)).Select(x => "toy." + x)).Concat(Enum.GetNames(typeof(Animal)).Select(x => "animal." + x)).Concat(Enum.GetNames(typeof(Pattern)).Select(x => "pattern." + x)).Concat(Enum.GetNames(typeof(Accessory)).Select(x => "wear." + x)).Concat(Style.Builtins.Select(x => "style." + x.id)).Where(k => !en.ContainsKey(k)).ToArray(); Check("every move and style has a text", need.Length == 0, string.Join(" ", need));
        Lang.Use("en"); Check("English stays as it was", Style.Builtins.All(x => x.Title == x.name && x.Says == x.word) && Lang.L("menu.off") == "Turn off" && Lang.L("cursor.login") == "Open when I sign in");
        string Finds(params string[] w) => Lang.Match(w)?.id;
        Check("follows the computer", Finds("fr-CA") == "fr" && Finds("zh-CN") == "zh-Hans" && Finds("es-MX") == "es" && Finds("ja") == "ja" && Finds("xx", "ja-JP") == "ja" && Finds("en-GB", "fr") == "en" && Finds("") == null); Check("Traditional Chinese readers don't get Simplified", Finds("zh-Hant-TW") == null && Finds("zh-HK") == null);
        Lang.Use("fr"); var own = Style.Builtins[8].Copy(); string was = own.Title; own.id = "X"; own.word = "Hello"; Check("built-in styles are translated, own names and words are not", was == "Ours" && own.Title == "Bear" && own.Says == "Hello" && Style.Builtins[8].Says == "GROAR !");
        Check("a copy of a copy keeps its name", Model.CopyName("Ours") == "Ours à moi" && Model.CopyName("Ours à moi") == "Ours à moi"); Check("fills in words", Lang.L("delete.ask", "name", "{name} $1") == "Supprimer « {name} $1 » ?");
        Language Read(string t) { try { return new Language(t, "t", null, en); } catch (Language.Problem) { return null; } }
        var bits = Read("{\"language\":\"Test\",\"code\":\"xx\",\"texts\":{\"tab.style\":\"Look\",\"delete.ask\":\"Gone?\",\"nonsense\":\"x\",\"tab.cursor\":5,\"edit.nose\":\" \"}}"); Check("keeps only the good lines of a file", bits != null && bits.texts.Count == 1 && bits.texts["tab.style"] == "Look");
        Check("refuses broken files", Read("{") == null && Read("[]") == null && Read("{\"texts\":{\"tab.style\":\"x\"}}") == null && Read("{\"language\":\"A\",\"texts\":{}}") == null); Check("the file to translate opens again", Read(Lang.Template())?.texts.Count == en.Count && Lang.Template().Contains("My language"));
        string mineFile = Path.Combine(Store.Folder, "in.txt"); File.WriteAllText(mineFile, "{\"language\":\"Nederlands\",\"code\":\"nl\",\"author\":\"../../An na\",\"texts\":{\"tab.style\":\"Stijl\"}}"); var nl = Lang.Add(mineFile); int had = Lang.All.Count; Lang.Add(mineFile);
        b1.Speak(nl.id); Check("somebody's own language works", Lang.L("tab.style") == "Stijl" && Lang.L("tab.cursor") == "Cursor" && Finds("nl-BE") == nl.id, nl.id); Check("its file stays in its folder", Path.GetFullPath(Path.GetDirectoryName(nl.file)) == Path.GetFullPath(Lang.Folder)); Check("adding it again replaces it", Lang.All.Count == had);
        b1.Save(); Lang.Use("en"); var again = new Model(); Check("the language is remembered", again.set.language == nl.id && Lang.Now.id == nl.id); Lang.Remove(nl); again.Speak(""); Check("a language can be removed", Lang.All.Count == had - 1 && Lang.Now.file == null); again.Speak("en"); again.Save();
        b1.AtLogin = true; bool on = b1.AtLogin; b1.AtLogin = false; Check("opens at sign-in, and can be turned off", on && !b1.AtLogin);
        File.WriteAllText(path, log.ToString()); return ok;
    }
    sealed class Box { public MouseSample m; }
    /// Roughly what goose/CatBridge does, with y up.
    sealed class FakeGoose
    {
        public P2 at; public Doing does = Doing.wander; public bool honk; bool next; double t, nextIdea = 25; P2 to = new P2(700, -600);
        public void Hear(Ask a)
        {
            bool free = does != Doing.fetch && does != Doing.steal;
            if (a == Ask.letGo && does == Doing.steal || a == Ask.flee && free && does != Doing.flee) Do(Doing.flee, true); else if (a == Ask.sit && free) Do(Doing.sit); else if (a == Ask.follow && free) Do(Doing.follow); else if (a == Ask.chase && free) Do(Doing.chase, true); else if (a == Ask.honk) next = true; else if (a == Ask.done && free) Do(Doing.wander);
        }
        void Do(Doing d, bool loud = false) { does = d; t = 0; next |= loud; if (d == Doing.flee || d == Doing.wander) to = new P2(M.random(80, 1840), M.random(-1000, -80)); }
        public double room = 66;
        double Near(P2 cat) => M.hypot((at.x - cat.x) / room, (at.y - cat.y) / Follower.RoomY);
        public void Step(double dt, P2 cat, P2 mouse = default)
        {
            honk = next; next = false; t += dt; double v = 0; var go = to; double far = M.hypot(cat.x - at.x, cat.y - at.y);
            if (does == Doing.wander) { v = 80; if ((nextIdea -= dt) < 0) { nextIdea = M.random(20, 40); double r = M.random(0, 1); Do(r < 0.35 ? Doing.steal : r < 0.7 ? Doing.fetch : Doing.mud); } }
            else if (does == Doing.flee) { v = 400; if (t > 2.5) Do(Doing.wander); } else if (does == Doing.sit) { if (t > 30) Do(Doing.wander); }
            else if (does == Doing.follow) { v = far > room + 16 ? far > 170 ? 200 : 80 : 0; go = cat; if (t > 20) Do(Doing.wander); } else if (does == Doing.chase) { v = t > 4 ? 400 : 200; go = cat; if (t > 1 && Near(cat) < 1.15 || t > 7.5) Do(Doing.wander, true); }
            else if (does == Doing.steal) { v = 400; go = mouse; if (t > 8) Do(Doing.wander); }
            else { v = 200; if (t > 8) Do(Doing.wander); }
            double dx = go.x - at.x, dy = go.y - at.y, d = M.hypot(dx, dy); if (d < 5) to = new P2(M.random(80, 1840), M.random(-1000, -80)); else at = new P2(at.x + dx / d * v * dt, at.y + dy / d * v * dt);
            double n = Near(cat); if (does != Doing.steal && n < 1) { n = Math.Max(n, 0.02); double ex = cat.x + (at.x - cat.x) / n - at.x, ey = cat.y + (at.y - cat.y) / n - at.y, e = M.hypot(ex, ey), s = Math.Min(e, 700 * dt); if (e > 0.01) at = new P2(at.x + ex / e * s, at.y + ey / e * s); }
        }
    }

    static void Shot(string path) { var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; using (var i = new Bitmap(b.Width, b.Height)) { using (var g = Graphics.FromImage(i)) g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size); i.Save(path, ImageFormat.Png); } }

    /// Puts the real overlay on the real screen, first with a scripted pointer, then with simulated mouse input.
    public static bool Screen(string dir)
    {
        var area = System.Windows.Forms.Screen.PrimaryScreen.Bounds; double cx = area.Width / 2.0, cy = -area.Height / 2.0; var seen = new HashSet<Act>(); int n = 0, frames = 0; double next = 0; var end = new ManualResetEvent(false);
        var model = new Model(); model.set.sounds = false; model.Select("marmalade");
        var o = new Overlay(model) { done = () => end.Set() };
        o.script = t =>
        {
            var m = At(cx, cy);
            if (t < 1.5) m.p = new P2(cx + 300 * Math.Cos(t * 3), cy + 160 * Math.Sin(t * 3));
            else if (t < 3) m.leftClicks = t > 2.2 && !seen.Contains(Act.leftPaw) ? 1 : 0;
            else if (t < 4) m.scroll = 5;
            else if (t < 5.5) m.volume = t > 4.4 && !seen.Contains(Act.meow) ? 0.8f : (float?)null;
            else if (t < 7) m.p = new P2(cx + 160 * Math.Sin(t * 25), cy);
            else if (t > 10) return null;
            return m;
        };
        o.watch = (t, s, f) => { frames++; seen.Add(f.anim.act); if (t > next) { next = t + 0.5; s.bmp.Save(Path.Combine(dir, $"frame{++n:00}.png"), ImageFormat.Png); } };
        var w = System.Diagnostics.Stopwatch.StartNew(); o.Start(); Thread.Sleep(4800); Shot(Path.Combine(dir, "screen.png")); end.WaitOne(20000); double secs = w.Elapsed.TotalSeconds; o.Stop();
        Check("the cat runs on screen", o.failed == null && frames > 50, $"{frames} frames in {secs:0.0} s, software drawing: {Renderer.Shared.Software} {o.failed}");
        foreach (var a in new[] { Act.run, Act.leftPaw, Act.roll, Act.meow, Act.fall }) Check("shows " + a, seen.Contains(a));

        // Real input, sent through Windows itself
        long arrow = SystemPointer.Fingerprint(); seen.Clear(); o = new Overlay(model); o.watch = (t, s, f) => { lock (seen) seen.Add(f.anim.act); };
        o.Start(); Thread.Sleep(1500); long dot = SystemPointer.Fingerprint(); Check("the arrow turns into a dot", dot != arrow);
        void Send(int x, int y, int data, int flags) => Native.SendInput(1, new[] { new Native.MOUSEINPUT { dx = x, dy = y, data = data, flags = flags } }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MOUSEINPUT)));
        void Move(double x, double y) => Send((int)(x * 65535), (int)(y * 65535), 0, 0x8001);
        bool Saw(Act a) { lock (seen) return seen.Contains(a); }
        for (int i = 0; i < 40; i++) { Move(0.3 + i * 0.01, 0.5); Thread.Sleep(15); } Thread.Sleep(900); Native.GetCursorPos(out var at); Check("simulated mouse moves the pointer", Math.Abs(at.x - 0.69 * area.Width) < 5, at.x); Check("follows the real pointer", Saw(Act.run) || Saw(Act.walk)); double S = Native.Scale(at);
        Check("stands at the real pointer", M.hypot(o.follower.pos.x - at.x / S, o.follower.pos.y + at.y / S) < 45, $"{o.follower.pos.x:0},{o.follower.pos.y:0} pointer {at.x},{at.y}"); Shot(Path.Combine(dir, "live.png"));
        Send(0, 0, 0, 0x8); Send(0, 0, 0, 0x10); Thread.Sleep(600); Check("hears a right click", Saw(Act.rightPaw));
        for (int i = 0; i < 6; i++) { Send(0, 0, -120, 0x800); Thread.Sleep(60); } Thread.Sleep(300); Check("hears scrolling", Saw(Act.roll));
        o.ToggleYarn(); Thread.Sleep(500); Check("throws the yarn", o.HasYarn && o.failed == null); Shot(Path.Combine(dir, "yarn.png")); o.ToggleYarn(); Thread.Sleep(300); Check("puts the yarn away", !o.HasYarn);
        model.set.hidePointer = false; Thread.Sleep(500); Check("shows the arrow when asked", SystemPointer.Fingerprint() == arrow); model.set.hidePointer = true; Thread.Sleep(500);
        // Typing hides everything, but clicks in an administrator program must not be mistaken for typing.
        void Key() { foreach (int up in new[] { 0, 2 }) Native.SendInput(1, new[] { new Native.MOUSEINPUT { type = (IntPtr)1, dx = 0x10, dy = up } }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MOUSEINPUT))); }
        bool Soon(Func<bool> f) => SpinWait.SpinUntil(() => { Thread.Sleep(30); return f(); }, 3000);
        Check("asks Windows what it may hear", Reach.Now() == Hearing.all, Reach.Now());
        Key(); Check("typing hides the dot", Soon(() => SystemPointer.Fingerprint() != dot && SystemPointer.Fingerprint() != arrow));
        o.hearing = () => Hearing.administrator; Check("the dot is back in an administrator program", Soon(() => SystemPointer.Fingerprint() == dot));
        Key(); Thread.Sleep(700); Check("and stays there", SystemPointer.Fingerprint() == dot);
        o.hearing = () => Hearing.elsewhere; Check("the permission screen gets the normal arrow", Soon(() => SystemPointer.Fingerprint() == arrow));
        o.hearing = () => Hearing.all; Check("and the dot returns after it", Soon(() => SystemPointer.Fingerprint() == dot));
        o.Stop(); Check("gives the arrow back", SystemPointer.Fingerprint() == arrow); Check("no errors", o.failed == null, o.failed);
        File.WriteAllText(Path.Combine(dir, "screen.txt"), log.ToString()); return ok;
    }

    /// If a test gets stuck, writes down what every step was doing instead of just timing out.
    static string step = "start";
    static void Watch(string file, int seconds)
    {
        var main = Thread.CurrentThread;
        new Thread(() =>
        {
            Thread.Sleep(seconds * 1000);
#pragma warning disable 618
            string where; try { main.Suspend(); where = new System.Diagnostics.StackTrace(main, false).ToString(); } catch (Exception e) { where = e.Message; } finally { try { main.Resume(); } catch (ThreadStateException) { } }
#pragma warning restore 618
            File.WriteAllText(file, log + "FAIL stuck at " + step + "\n" + where); Environment.Exit(4);
        }) { IsBackground = true }.Start();
    }

    public static bool StudioTest(string dir)
    {
        Directory.CreateDirectory(dir); Watch(Path.Combine(dir, "studio.txt"), 240);
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; var model = new Model(); model.set.sounds = false; model.Select("tuxedo");
        var s = new Studio(model); s.Show(); Exception bad = null; app.DispatcherUnhandledException += (o, e) => { bad = e.Exception; e.Handled = true; };
        void Wait(double secs) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(secs) }; t.Tick += (o, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        Wait(1.5); s.Snap(Path.Combine(dir, "studio-style.png")); Shot(Path.Combine(dir, "studio-screen.png")); int steps = 0;
        foreach (var now in s.ClickEverything()) { step = now; Wait(0.06); steps++; if (now == "cursor tab") { Wait(0.4); s.Snap(Path.Combine(dir, "studio-cursor.png")); } if (now == "style Emoji") { Wait(0.4); s.Snap(Path.Combine(dir, "studio-emoji.png")); } if (bad != null) { Check(now, false, bad); break; } }
        Check("every button works", bad == null, steps + " presses");
        foreach (var l in Lang.All)
        {
            step = "language " + l.id; model.Speak(l.id); var on = new[] { "bear", "fox", "marmalade", "santa", "midnight", "smoke" };
            foreach (var look in new[] { "yarn", "parts" })
            {
                s.Dress(look); for (int i = 0; i < 6; i++) { if (l.id != "en" && i != 5 && (look == "yarn") != (i % 2 == 0)) continue; model.Select(on[i]); s.OpenTab(i); Wait(0.2); s.Snap(Path.Combine(dir, l.id + "-" + look + "-" + i + ".png")); }
                Studio.Snap(s.Languages(), Path.Combine(dir, l.id + "-picker-" + look + ".png"));
            }
            s.Dress("yarn"); model.Select("frog"); s.OpenTab(0); Wait(0.2); s.Snap(Path.Combine(dir, l.id + "-emoji.png"));
            foreach (var id in new[] { "midnight", "bunny" }) using (var i = Still.Image(Style.Builtins.First(x => x.id == id), Act.meow, 0.5f)) i.Save(Path.Combine(dir, l.id + "-says-" + id + ".png"), ImageFormat.Png);
        }
        Check("switches languages while open", bad == null && model.custom.Count == 0, bad); step = "language menu"; var menu = s.Languages(); Check("the picker lists every language", Studio.Count(menu, "language") == Lang.All.Count + 1, Studio.Count(menu, "language")); s.OpenLanguages(true); Wait(0.3); Check("the picker opens", s.LanguagesOpen); Shot(Path.Combine(dir, "picker-screen.png")); s.OpenLanguages(false); Wait(0.3); Check("the picker closes", !s.LanguagesOpen && bad == null, bad); model.Speak("en");
        step = "own styles"; model.Select("fox"); model.Edit(x => x.fur = "3366FF"); model.Add(Style.Surprise()); Wait(0.6); s.Snap(Path.Combine(dir, "studio-own.png"));
        foreach (bool red in new[] { true, false }) { Model.Red = red; Still.AppIcon(Style.Builtins[1], 256).Save(Path.Combine(dir, red ? "icon-yarn.png" : "icon-parts.png")); }
        step = "every setting"; int pressed = 0; foreach (var look in new[] { "parts", "yarn" }) { s.Dress(look); for (int i = 0; i < 6; i++) { pressed += s.ClickForm(i); Wait(0.05); } } Check("every setting moves", pressed > 100 && bad == null, pressed + " " + bad); Check("the design is remembered", model.set.look == "yarn"); s.Snap(Path.Combine(dir, "studio-after.png")); Check("own styles appear", model.custom.Count == 2 && bad == null, bad);
        step = "closing"; s.Close(); Wait(0.2); Check("closes", bad == null, bad); File.WriteAllText(Path.Combine(dir, "studio.txt"), log.ToString()); return ok;
    }
}
