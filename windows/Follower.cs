using System;
using System.Collections.Generic;
using System.Linq;
using static M;

struct P2 { public double x, y; public P2(double x, double y) { this.x = x; this.y = y; } }

/// One frame of mouse state. The live app reads it from Windows; the self-test feeds a script. y points up.
struct MouseSample
{
    public P2 p;
    public bool left, right, other;                     // currently held
    public int leftClicks, rightClicks, otherClicks;    // new presses since last frame
    public double scroll;
    public float? volume;                               // set when the volume just changed
    public bool busy, small, typed;
}

/// Decides what the cat does and where it stands. Position is the cat's feet.
sealed class Follower
{
    public readonly Animator anim = new Animator();
    public P2 pos = new P2(400, 400);
    public double size = 1;             // points per rig unit
    public bool allowSleep = true;
    public bool slams;                  // types along on its own keyboard
    double sinceKey = 9; int burst;     // one lone key, like the volume or a shortcut, is not typing
    public bool gooseHeld;              // the person carries it
    /// Room for a goose beside the cat, from middle to middle. More with the keyboard out.
    public double RoomX => 34 + 44 * size + 16 * size * anim.keys.show; public const double RoomY = 64;
    public Follower() { anim.keys.auto = false; }
    public Plaything toy = Plaything.none;      // what it plays with when nothing happens
    public double calm; double playFrom = 12, playFor = 15;   // calm: no mouse and no keyboard
    public double shrink = 1, idle, gap;
    public Act? cue;                    // set for the one frame where a move with a sound begins
    // The goose, if there is one: where it is, what it does, and what the cat has to say to it in this frame.
    public P2? goose; public Doing gooseDoes; public bool honked; public Ask ask;
    public bool roams, friends; public Act? wish; public P2? face;      // set by the Roamer: a cat with a will of its own
    double nosy, robbed, temper, bored = 30;
    public bool Watching { get; private set; }
    P2? last, trail, downAt;            // trail: dragged behind the pointer like a leash, so the cat faces where it is going
    double velocity, scrollIdle = 9, dirX, runX, runStart, clock, cooldown, nextFidget = 8;
    Act fidget = Act.stretch; bool yawned;     // the last one, so it never does the same thing twice in a row
    float wanted = -2.3f; bool dragging;
    readonly List<(double at, double speed)> reversals = new List<(double, double)>();

    public void step(double dt, MouseSample m)
    {
        clock += dt; cooldown -= dt; cue = null;
        // The goose is where the pointer is: run along beside it, not inside it.
        var hand = m.p; bool shares = goose is P2 thief && !roams && (gooseHeld || gooseDoes == Doing.steal && hypot(thief.x - hand.x, thief.y - hand.y) < 80);
        if (shares) { var b = goose.Value; m.p = new P2(b.x + (pos.x < b.x ? -1 : 1) * (RoomX + 6), b.y); }
        var from = last ?? m.p; last = m.p;
        double dx = m.p.x - from.x, moved = hypot(dx, m.p.y - from.y), wasIdle = idle;
        if (moved > 0.5 || m.leftClicks + m.rightClicks + m.otherClicks > 0 || m.scroll != 0) idle = 0; else idle += dt;
        if (idle < wasIdle) nextFidget = random(7, 9.5);
        if (idle == 0 || m.typed) { if (calm > 0) { playFrom = random(11, 14); playFor = random(14, 20); } calm = 0; yawned = false; } else calm += dt;
        if (idle == 0) burst = 0;
        if (m.typed && slams && idle > 0.3) { burst = sinceKey < 1.2 ? burst + 1 : 1; sinceKey = 0; anim.keys.Press(); } else sinceKey += dt;
        bool typing = slams && burst > 2 && sinceKey < 1.6;
        ask = Ask.nothing; temper -= dt; Watching = false; bool swat = false, startled = false; double gx = 0, gy = 0;
        if (goose is P2 bird)
        {
            gx = bird.x - pos.x; gy = bird.y - pos.y; double far = hypot(gx, gy), reach = 75 + 70 * size;
            // It has the pointer: run along for a moment, then take it back.
            robbed = !roams && gooseDoes == Doing.steal && hypot(bird.x - hand.x, bird.y - hand.y) < 70 ? robbed + dt : 0;
            if (robbed > 1.6) { robbed = 0; swat = true; ask = Ask.letGo; temper = 6; }
            bool free = !typing && !m.left && idle > 0.35 && gooseDoes != Doing.steal;
            startled = honked && free && !friends && far < 320 && gooseDoes != Doing.flee;
            if (startled) { calm = 0; yawned = false; }
            Watching = free && far < reach * 1.7 && anim.act != Act.sleep;
            // It may come close for a moment. Then it gets a paw.
            nosy = Watching && far < reach ? nosy + dt : 0;
            if (nosy > 1.3 && temper <= 0 && !friends && (gooseDoes == Doing.wander || gooseDoes == Doing.visit || gooseDoes == Doing.mud)) { swat = true; ask = Ask.flee; temper = 8; nosy = 0; }
            // Bored, but somebody is still at the computer: call it over.
            if (!roams && calm > 12 && calm < 90 && !typing) { bored -= dt; if (bored <= 0) { bored = random(40, 70); if (ask == Ask.nothing) ask = Ask.visit; } }
        }
        shrink += ((m.small ? 0.62 : 1) - shrink) * (1 - Math.Exp(-12 * dt));
        double k = size * shrink; var act = anim.act;

        // Shake: several quick left-right reversals. Speed tells petting from shaking.
        if (dx != 0)
        {
            if (dx * dirX < 0)
            {
                if (Math.Abs(runX) > 14 && clock - runStart < 0.6) reversals.Add((clock, Math.Abs(runX) / Math.Max(0.01, clock - runStart)));
                runX = 0; runStart = clock;
            }
            if (runX == 0) runStart = clock - dt;
            runX += dx; dirX = dx;
        }
        reversals.RemoveAll(r => clock - r.at > 1.3);
        Act? shake = null;
        if (reversals.Count >= 5 && cooldown <= 0 && !m.left) { shake = reversals.Average(r => r.speed) > 1100 ? Act.fall : Act.purr; reversals.Clear(); cooldown = 3; }

        // Where to look and stand: paws just behind the pointer.
        P2 to = new P2(m.p.x - pos.x, m.p.y - pos.y); double dist = hypot(to.x, to.y);
        var tail = trail ?? m.p; double px = m.p.x - tail.x, py = m.p.y - tail.y, leash = hypot(px, py), reachLeash = 12 * k;
        trail = tail;
        if (leash > reachLeash)
        {
            trail = new P2(m.p.x - px / leash * reachLeash, m.p.y - py / leash * reachLeash);
            wanted = (float)Math.Atan2(py / 0.62, px);
        }
        // Settle facing the viewer, so the body never hides what the pointer is on for long.
        else if (shares) wanted = (float)Math.Atan2(gy / 0.62, gx);
        else if (face is P2 other && idle > 0.1 && act != Act.fall) wanted = (float)Math.Atan2((other.y - pos.y) / 0.62, other.x - pos.x);
        else if (Watching && act != Act.fall && act != Act.purr) wanted = (float)Math.Atan2(gy / 0.62, gx);
        else if (idle > 0.35 && !m.left && act != Act.fall && act != Act.purr) wanted = cos(wanted) <= 0 ? -2.35f : -0.8f;
        bool locked = (act == Act.fall || act == Act.purr) && !anim.finished;
        if (!locked)
        {
            float turn = wrapAngle(wanted - anim.heading);
            // Turn around through the front, so the face stays in view.
            if (abs(turn) > 2.2f && sin(wanted) < 0.4f && sin(anim.heading + turn / 2) > 0.1f) turn -= turn > 0 ? 2 * PI : -2 * PI;
            float maxTurn = (float)dt * 15, now = clamp(turn * (float)(1 - Math.Exp(-18 * dt)), -maxTurn, maxTurn);
            anim.heading = wrapAngle(anim.heading + now);
            anim.turnRate += (now / (float)dt - anim.turnRate) * (float)(1 - Math.Exp(-20 * dt));
        }
        else anim.turnRate = 0;
        var g = Rig.ProjectGround(cos(anim.heading) * 33, sin(anim.heading) * 33);
        double ex = m.p.x - g.x * k - pos.x, ey = m.p.y - (g.y * k - 1) - pos.y, err = hypot(ex, ey), speed = 0;
        gap = dist;
        // Busy spinning or purring: stay put, but glide along if the pointer leaves.
        double pullIn = locked ? Math.Max(0, 1 - 90 / Math.Max(err, 1)) : 1;
        if (pullIn > 0)
        {
            double f = (1 - Math.Exp(-(m.left ? 22.0 : 11.0) * dt)) * pullIn;
            pos.x += ex * f; pos.y += ey * f; speed = err * f / dt;
        }
        double unit = speed / k;        // rig units per second
        double push = (unit - velocity) * (1 - Math.Exp(-9 * dt)); velocity += push;
        anim.push = clamp((float)(push / dt) / 2200, -1, 1);

        // Pick the move, most urgent first.
        anim.held = m.left || m.right || m.other;
        if (m.leftClicks > 0) downAt = m.p;
        if (!m.left) { downAt = null; dragging = false; } else if (downAt is P2 d && hypot(m.p.x - d.x, m.p.y - d.y) > 6) dragging = true;
        scrollIdle = m.scroll != 0 ? 0 : scrollIdle + dt;
        bool moving = unit > 26 || err > 9 * k;
        void Hit(Act a) { anim.play(a, true); cue = a; }
        if (shake is Act s)
        {
            if (s == Act.fall) { anim.heading = cos(anim.heading) <= 0 ? -2.75f : -0.4f; wanted = anim.heading; }
            Hit(s);
        }
        else if (m.leftClicks > 0) Hit(Act.leftPaw);
        else if (m.rightClicks > 0) Hit(Act.rightPaw);
        else if (m.otherClicks > 0) Hit(Act.bothPaws);
        else if (swat) Hit(ask == Ask.letGo ? Act.bothPaws : Act.leftPaw);
        else if (dragging) anim.play(Act.drag);
        else if (m.volume is float v)
        {
            anim.loudness = v; bool again = act == Act.meow; Hit(Act.meow);
            if (again) anim.step(0.13f);        // already talking: skip the pop-in
        }
        else if (wish is Act w && (!moving || w.Duration() == null && w != Act.play))
        {
            if (w == Act.play) anim.toys = toy;
            if (act != w || w.Duration() != null && anim.finished) { anim.play(w, true); if (w != Act.play && w != Act.sleep) cue = w; }
        }
        else if (startled) anim.play(act == Act.sleep ? Act.wake : Act.shake, true);
        else if (act.Duration() != null && !anim.finished && !(moving && (act == Act.stretch || act == Act.wake) && dist > 70 * k) && !(act == Act.shake ? idle == 0 : (moving || typing) && act.Idles())) { }
        else if (scrollIdle < 0.32 && (Math.Abs(m.scroll) > 0 || act == Act.roll)) { if (act != Act.roll) cue = Act.roll; anim.play(Act.roll); }
        else if (act == Act.fall && idle > 0.1) anim.play(Act.shake);      // back on its feet: shake it off, then catch up
        else if (moving)
        {
            if (act == Act.sleep && anim.t > 3 && dist < 90 * k) anim.play(Act.wake);
            else anim.play(unit > (act == Act.run ? 190 : 260) ? Act.run : Act.walk);
        }
        else if (typing) anim.play(Act.type);
        else if (m.busy) anim.play(Act.loading);
        else if (act == Act.sleep && idle < 0.1) anim.play(Act.wake);
        else if (calm > (toy == Plaything.none ? 40 : 80) && allowSleep) { if (yawned) anim.play(Act.sleep); else { yawned = true; anim.play(Act.yawn, true); } }
        else if (toy != Plaything.none && calm > playFrom)
        {
            anim.toys = toy;
            if (calm < playFrom + playFor) anim.play(Act.play); else { playFrom = calm + random(8, 14); playFor = random(14, 20); anim.play(Act.sit); }
        }
        else if (idle > 6)
        {
            if (idle > nextFidget) { nextFidget = idle + random(7, 12); fidget = Fidget(); anim.play(fidget, true); } else anim.play(Act.sit);
        }
        else anim.play(Act.idle);

        anim.gait = anim.act == Act.run ? (float)Math.Min(3.4, Math.Max(2, unit / 120)) : (float)Math.Min(2.6, Math.Max(1.1, unit / 55));
        if (m.scroll != 0) anim.rollSpeed = clamp((float)Math.Abs(m.scroll) * 1.1f + 4, 4, 16) * (m.scroll > 0 ? -1 : 1);
        anim.step((float)dt);
    }
    Act Fidget() { var l = Acts.Fidgets.Where(a => a != fidget).ToArray(); return l[Math.Min(l.Length - 1, (int)random(0, l.Length))]; }
    public void jump(P2 p) { pos = p; last = p; trail = null; }
}
