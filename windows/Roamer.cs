using System;
using System.Collections.Generic;
using System.Linq;
using static M;

/// What the cat is up to while it lives on the screen by itself.
enum Plan { rest, stroll, toy, dot, pet, nap, cuddle, parade, tag, pounce, rescue, steal, mud, fetch, wreck }

/// The cat's own will. It leads the follower around with a pointer that nobody sees, so walking, turning and every move work as they always do. Points, y up.
sealed class Roamer
{
    public struct Room { public double l, b, r, t; }
    public Plan plan = Plan.rest; public int stage;
    public Ask ask;                     // for the goose, in this frame
    public bool holds;                  // it has the mouse in its mouth: the real pointer goes where Spot is
    public bool carries, dropped;       // a note; dropped is set for the frame where it lets go
    public bool muddy; public double away;      // away: since the person did anything
    public bool grabbed; bool hung;     // the person holds it by the scruff of the neck
    public bool wild, struck; public P2? prey; bool raging;     // destructive mode: prey is the X of a window, struck is set for the frame where it is hit
    public P2 Spot => spot; public int Side => side < 0 ? -1 : 1;     // where the note comes from
    P2 spot, goal, seen; double t, total, speed, wait = 3, taken, still, typed = 9, struggle, sinceSteal = 60, sinceMud = 40, sinceNote = 30, side = 1, heard; bool started, done; Plan last = Plan.rest; Act fidget;
    public static readonly Plan[] Cute = { Plan.cuddle, Plan.nap, Plan.parade, Plan.tag }, Naughty = { Plan.steal, Plan.mud, Plan.fetch };

    /// Esc: the person wants the mouse back.
    public void LetGo() { if (!holds) return; holds = false; Rest(); }
    public void Leave(Follower f) { started = raging = wild = false; holds = carries = muddy = false; f.roams = f.friends = false; f.wish = null; f.face = null; }

    static double Far(P2 a, P2 b) => hypot(a.x - b.x, a.y - b.y);
    P2 Inside(P2 p, Room a) => new P2(Math.Max(a.l, Math.Min(a.r, p.x)), Math.Max(a.b, Math.Min(a.t, p.y)));
    P2 Anywhere(Room a) => new P2(random(a.l, a.r), random(a.b, a.t));
    P2 Nearby(Room a, double lo, double hi) { double q = random(0, 2 * Math.PI), d = random(lo, hi); return Inside(new P2(spot.x + Math.Cos(q) * d, spot.y + Math.Sin(q) * d * 0.6), a); }
    void Next(int s) { stage = s; t = 0; }
    public void Begin(Plan p) { last = plan == Plan.rest || plan == Plan.stroll ? last : plan; plan = p; total = 0; done = false; heard = 0; Next(0); }
    void Rest(double lo = 3, double hi = 7) { Begin(Plan.rest); wait = random(lo, hi); fidget = Acts.Fidgets[Math.Min(Acts.Fidgets.Length - 1, (int)random(0, Acts.Fidgets.Length))]; }

    /// Handled roughly: it stands still for a moment and shakes itself.
    void Ruffled() { Rest(); fidget = Act.shake; t = 0.85; }
    void Choose(bool goose, bool pranks, bool toys, Room a)
    {
        if (last != Plan.rest && random(0, 1) < 0.35) { last = Plan.rest; Stroll(a); return; }      // not one thing after the other all day
        var l = new List<Plan> { Plan.stroll, Plan.dot, Plan.dot }; if (toys) l.Add(Plan.toy);
        if (goose) { l.AddRange(Cute); l.AddRange(Cute); l.Add(Plan.pounce); l.Add(Plan.pounce); }
        if (pranks) { if (sinceSteal > 90 && still > 1 && away < 60) { l.Add(Plan.steal); l.Add(Plan.steal); } if (sinceMud > 60) { l.Add(Plan.mud); l.Add(Plan.mud); } if (sinceNote > 100) { l.Add(Plan.fetch); l.Add(Plan.fetch); } }
        l.RemoveAll(x => x == last); var p = l[Math.Min(l.Count - 1, (int)random(0, l.Count))];
        if (p == Plan.stroll) Stroll(a); else Begin(p);
    }
    void Stroll(Room a) { Begin(Plan.stroll); goal = Nearby(a, 150, 480); }

    /// `real` is the person's mouse. What comes back is the pointer that the cat follows.
    public MouseSample Step(double dt, Follower f, MouseSample real, Room a, bool pranks, bool hidden = false)
    {
        double k = f.size; ask = Ask.nothing; dropped = struck = false; f.roams = true; f.wish = null; f.face = null;
        if (!started) { started = true; spot = f.pos; seen = real.p; Rest(1, 2); away = 0; }
        double moved = Far(real.p, holds ? spot : seen); if (holds && moved <= 1.5) moved = 0; seen = real.p;       // it was put on spot, give or take a pixel: anything more is a hand
        bool clicked = real.leftClicks + real.rightClicks + real.otherClicks > 0, hand = real.left || real.right || real.other;
        still = moved > 0.5 ? 0 : still + dt; away = moved > 0.5 || clicked || real.typed || real.scroll != 0 ? 0 : away + dt; typed = real.typed ? 0 : typed + dt;
        t += dt; total += dt; sinceSteal += dt; sinceMud += dt; sinceNote += dt; speed = 0;
        bool goose = f.goose != null; P2 bird = f.goose ?? spot; double near = Far(bird, f.pos); var does = f.gooseDoes;

        taken = goose && does == Doing.steal && Far(bird, real.p) < 70 ? taken + dt : 0;       // not while it is only running after it: let it have its fun first
        if (wild) { if (!raging) { raging = true; hung = holds = false; Free(); goal = Escape(spot, a); Begin(Plan.wreck); } return Wreck(); }
        if (raging) { raging = muddy = f.friends = false; Ruffled(); }
        if (grabbed)
        {
            if (!hung) { hung = true; holds = false; Free(); }
            var paws = Rig.ProjectGround(cos(f.anim.heading) * 33, sin(f.anim.heading) * 33); spot = new P2(real.p.x + paws.x * k, real.p.y - 56 * k + paws.y * k); f.wish = Act.held; f.friends = true;
            var s = Sample(real, dt, 0); s.left = true; return s;
        }
        if (hung) { hung = false; Ruffled(); }
        if (holds && ((struggle += moved) > 140 || clicked || hand || real.typed || hidden || total > 14)) { holds = false; Ruffled(); }        // you want it back: fine
        // It puts everything down for a pat, for typing, and for a stolen mouse.
        if (clicked && !holds && plan != Plan.pet && !carries && Far(real.p, new P2(f.pos.x, f.pos.y + 28 * k)) < 42 * k) { Free(); Begin(Plan.pet); }
        else if (taken > 1.5 && plan != Plan.rescue && plan != Plan.fetch && !holds) { Free(); Begin(Plan.rescue); }
        bool sits = f.slams && typed < 1.7 && !holds;
        if (sits) { t -= dt; total -= dt; return Sample(real, dt, 0); }

        switch (plan)
        {
            case Plan.rest:
                if (away > 180) { f.wish = Act.sleep; break; }      // nobody there to see it
                if (stage == 0 && t > 1.2) { if (f.anim.act == fidget || t > 2.5) Next(1); else f.wish = fidget; }
                if (total > wait && (f.anim.finished || !f.anim.act.Idles())) Choose(goose && does == Doing.wander, pranks && !hidden && typed > 5 && !hand, f.toy != Plaything.none, a);
                break;
            case Plan.stroll: if (Go(goal, 85) || total > 14) Rest(2, 5); break;
            case Plan.toy: f.wish = Act.play; if (t > 9) Rest(); break;
            case Plan.pet: f.wish = Act.purr; f.face = null; if (t > 2.4) Rest(2, 4); break;

            case Plan.dot:      // everything that moves and is small wants to be caught
                if (stage == 0) { var at = Beside(real.p, 16 * k); if (Go(at, Far(spot, at) > 260 ? 280 : 60)) Next(1); else if (total > 12) Rest(); }
                else if (stage == 1) { f.face = real.p; if (t > 0.7) { f.wish = Act.bothPaws; Next(2); } }
                else { f.face = real.p; if (Far(spot, real.p) > 90 * k && total < 12) Next(0); else if (t > 2) Rest(2, 4); }
                break;

            case Plan.cuddle: case Plan.nap:
                if (!goose) { Rest(); break; }
                f.friends = true;
                if (stage == 0) { ask = Ask.sit; Next(1); }
                else if (Lost(does, Doing.sit, dt)) { Free(); Rest(); }
                else if (stage == 1) { side = f.pos.x < bird.x ? -1 : 1; if (bird.x + side * f.RoomX < a.l || bird.x + side * f.RoomX > a.r) side = -side; if (Go(new P2(bird.x + side * (f.RoomX + 5), bird.y - 4), 120)) Next(2); else if (t > 14) { Free(); Rest(); } }
                else if (plan == Plan.cuddle) { f.face = bird; f.wish = t < 0.8 ? (Act?)null : t < 5 ? Act.purr : Act.sit; if (t > 6.5) { Free(); Rest(); } }
                else if (t < 9) f.wish = Act.sleep;
                else if (!done) { done = true; f.friends = false; ask = Ask.honk; }        // of course it cannot let the cat sleep
                else if (t > 10.5) { Free(); Rest(); }
                break;

            case Plan.parade:   // the goose walks behind the cat like a duckling
                if (!goose) { Rest(); break; }
                f.friends = true;
                if (stage == 0) { ask = Ask.follow; goal = Anywhere(a); Next(1); }
                else if (Lost(does, Doing.follow, dt)) { Free(); Rest(); }
                else if (total > 15) { Free(); f.wish = Act.meow; Rest(); }
                else if (Go(goal, near > 210 ? 30 : 95)) goal = Anywhere(a);
                break;

            case Plan.tag:
                if (!goose) { Rest(); break; }
                f.friends = true;
                if (stage == 0)     // the cat is it
                {
                    if (does != Doing.flee && heard <= 0) { ask = Ask.flee; heard = 0.6; } heard -= dt;
                    if (total > 25 || does == Doing.fetch) { Free(); Rest(); break; }
                    Go(Inside(bird, a), 300); if (t > 6 || t > 2.5 && near < f.RoomX + 24) { ask = Ask.chase; heard = 0; goal = Escape(bird, a); Next(1); }
                }
                else if (stage == 1)        // now the goose is
                {
                    if (does == Doing.chase) done = true;
                    if (done && does != Doing.chase) { Next(2); break; }        // got it
                    if (!done && t > 1.5 || t > 8) { Free(); Rest(); break; }
                    if (Go(goal, 290)) goal = Escape(bird, a);
                }
                else { f.face = bird; if (t < 0.1) f.wish = Act.fall; else if (t > 3) { Free(); Rest(); } }
                break;

            case Plan.pounce:   // creeps up on the goose
                if (!goose || does == Doing.fetch || total > 14) { Rest(); break; }
                f.friends = true;
                if (stage == 0) { if (near < f.RoomX + 24) Next(1); else Go(Inside(bird, a), near > 300 ? 170 : 60); }
                else if (stage == 1) { f.face = bird; if (t > 0.6) { f.wish = Act.bothPaws; ask = Ask.flee; Next(2); } }
                else { f.face = bird; if (t > 0.9 && !done) { done = true; f.wish = Act.meow; } if (t > 2.4) Rest(); }
                break;

            case Plan.rescue:   // stealing mice is a cat's job
                f.friends = true;
                if (stage == 0) { if (!goose || does != Doing.steal) Rest(1, 2); else if (near < f.RoomX + 45) { f.face = bird; f.wish = Act.bothPaws; ask = Ask.letGo; Next(1); } else Go(Inside(Side2(bird, f), a), 620); }
                else { f.face = real.p; if (t > 1.2) Rest(1, 3); }
                break;

            case Plan.steal:
                if (stage == 0)
                {
                    if (hand || typed < 3 || hidden || total > 9) { Rest(); break; }
                    if (Go(real.p, Far(spot, real.p) > 200 ? 300 : 110)) { holds = true; struggle = 0; sinceSteal = 0; seen = spot; goal = Escape(new P2(spot.x + random(-60, 60), spot.y + random(-60, 60)), a); total = 0; f.wish = null; Next(1); }
                }
                else if (stage == 1) { if (Go(goal, 230)) goal = Escape(spot, a); if (t > 2.8) { holds = false; Next(2); } }
                else { if (t > 0.35 && !done) { done = true; f.wish = Act.meow; } if (t > 1.6) { goal = Escape(spot, a); Begin(Plan.stroll); } }       // and off it goes, very proud
                break;

            case Plan.mud:
                if (stage == 0) { sinceMud = 0; muddy = true; goal = Escape(spot, a); Next(1); }
                else if (Go(goal, 280)) goal = Anywhere(a);
                if (t > 7) { muddy = false; f.wish = Act.shake; Rest(); }
                break;

            case Plan.fetch:    // out of the picture, and back with something for you
                if (stage == 0) { sinceNote = 0; side = spot.x < (a.l + a.r) / 2 ? -1 : 1; goal = new P2(side < 0 ? a.l - 170 : a.r + 170, spot.y); Next(1); }
                else if (stage == 1) { if (Go(goal, 170)) Next(2); }
                else if (stage == 2) { if (t > 1) { carries = true; goal = new P2(side < 0 ? a.l + random(260, 420) : a.r - random(260, 420), Math.Max(a.b + 60, Math.Min(a.t - 80, spot.y))); Next(3); } }
                else if (stage == 3) { if (Go(goal, 105)) { carries = false; dropped = true; Next(4); } }
                else { if (t > 0.3 && !done) { done = true; f.wish = Act.meow; } if (t > 1.8) Rest(); }
                break;
        }
        if (plan == Plan.rest || plan == Plan.stroll) f.friends = false;
        return Sample(real, dt, speed * k);

        // Races around with muddy paws. When a window opens, it goes for the X.
        MouseSample Wreck()
        {
            f.friends = muddy = true;
            if (stage == 0) { if (prey != null) Next(1); else if (Go(goal, 750) || t > 3) { goal = Anywhere(a); t = 0; } }
            else if (stage == 1) { if (prey == null) Next(0); else if (Go(Inside(prey.Value, a), 1500) || t > 1.3) { struck = true; Next(2); } }
            else if (t > 0.35) Next(0);
            var m = Sample(real, dt, speed * k); m.typed = false; if (struck) m.otherClicks = 1;       // a click makes it hit at once, even on the run
            if (goose)      // the goose is busy with the mouse and does not give way, so the cat does
            {
                double w = f.RoomX + 45, h = Follower.RoomY + 45, dx = spot.x - bird.x, dy = spot.y - bird.y, n = hypot(dx / w, dy / h);
                if (n < 1) { if (n < 0.02) { dx = w; dy = 0; n = 1; } spot = new P2(bird.x + dx / n, bird.y + dy / n); m.p = spot; }
            }
            return m;
        }
        void Free() { if (goose && f.friends && (does == Doing.sit || does == Doing.follow || does == Doing.chase)) ask = Ask.done; f.friends = false; muddy = false; if (carries) { carries = false; dropped = true; } }
        // Heads for `to`; true once it is there.
        bool Go(P2 to, double v) { goal2 = to; speed = v; return Far(spot, to) < 6 && Far(f.pos, to) < 45 * k + 6; }
    }
    P2 Side2(P2 bird, Follower f) => new P2(bird.x + (f.pos.x < bird.x ? -1 : 1) * f.RoomX, bird.y);
    P2 goal2;
    /// The goose had other plans, or never heard the question.
    bool Lost(Doing does, Doing hoped, double dt) { if (does == hoped) { heard = 0; return false; } return (heard += dt) > 1.2; }
    P2 Beside(P2 p, double d) => new P2(p.x + (spot.x < p.x ? -d : d), p.y);
    /// The best of a few places: far from `from`, and not a walk across the whole screen.
    P2 Escape(P2 from, Room a) { var best = spot; double most = -1; for (int i = 0; i < 8; i++) { var p = Nearby(a, 220, 520); double d = Far(p, from) + 0.5 * Far(p, spot); if (d > most) { most = d; best = p; } } return best; }

    MouseSample Sample(MouseSample real, double dt, double v)
    {
        if (v > 0) { double dx = goal2.x - spot.x, dy = goal2.y - spot.y, d = hypot(dx, dy), step = Math.Min(d, v * dt); if (d > 0.01) spot = new P2(spot.x + dx / d * step, spot.y + dy / d * step); }
        return new MouseSample { p = spot, typed = real.typed, volume = real.volume };
    }
}
