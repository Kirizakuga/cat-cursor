using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using static M;

/// The little keyboard it pulls out from behind its back while you type, and slams. One slam for every key: which key it was, nobody knows.
sealed class Slammer
{
    struct Hit { public float age, side; public int seed; }
    readonly List<Hit> hits = new List<Hit>(); bool waiting; int count;
    public bool auto = true;            // slams by itself: the settings window and pictures. The follower turns this off
    public float show, side = 1, since = 9, left = 9, right = 9, heat;      // since, left, right: seconds since a slam. heat: 0 = calm, 1 = furious
    public bool On { get; private set; }
    public bool Visible => show > 0.01f || hits.Count > 0;

    public void Press() => waiting = true;
    public void Step(float dt, bool on)
    {
        On = on; show = on ? min(1, show + dt / 0.38f) : max(0, show - dt / 0.16f);
        since += dt; left += dt; right += dt; heat = max(0, heat - dt * 0.35f);
        for (int i = hits.Count - 1; i >= 0; i--) { var h = hits[i]; h.age += dt; if (h.age > 0.6f) hits.RemoveAt(i); else hits[i] = h; }
        if (!on) { waiting = false; return; }
        if (auto && since > 0.1f + 0.09f * (count * 7 % 4)) waiting = true;
        if (waiting && show >= 1 && since > 0.085f) Slam();
    }
    void Slam() { waiting = false; side = -side; since = 0; if (side > 0) left = 0; else right = 0; heat = min(1, heat + 0.09f); hits.Add(new Hit { side = side, seed = ++count }); }
    /// For still pictures: as if it had been going for t seconds.
    public void Seek(float t, bool on) { show = 0; heat = 0; count = 0; since = left = right = 9; hits.Clear(); if (on) for (int i = 0; i < (int)(t * 60); i++) Step(1 / 60f, true); }

    public void Pose(ref Pose p, float time, float near)
    {
        p.hip = new V3(-10, 0, 17); p.chest = new V3(4, 0, 34); p.head = new V3(13, 0, 58); p.hipR = 18; p.chestR = 14; p.headPitch = -0.16f;
        p.hl = new V3(3, 11, 5); p.hr = new V3(3, -11, 5); p.tailBase = new V3(-13, 0, -4); p.tailUp = 0.3f; p.tailCurl = 0.1f; p.tailSide = near * (0.7f + sin(time * 8) * 0.3f); p.tailSideCurl = near * 0.15f;
        if (show < 1)       // reach behind, and swing it to the front
        {
            var c = Middle(near); var other = new V3(13, -near * 6, 5); V3 hold = c + new V3(-4, 0, 5);
            if (show > 0.55f) other = c + new V3(-4, -near * 10, 4);
            p.fl = near > 0 ? hold : other; p.fr = near > 0 ? other : hold; p.headYaw = near * 0.5f * (1 - show); p.head.y = near * 3 * (1 - show); return;
        }
        bool resting = since > 0.4f;
        V3 Paw(float s, float age) => age < 0.075f ? new V3(38, s * 12, 9) : resting ? new V3(34, s * 11, 11) : new V3(29, s * 21, 42 + 6 * heat);
        p.fl = Paw(1, left); p.fr = Paw(-1, right);
        if (resting) return;
        bool down = since < 0.075f;
        p.headRoll = side * (0.08f + 0.12f * heat); p.earBack = 0.3f + 0.5f * heat; p.squash = down ? -0.05f - 0.05f * heat : 0.03f; p.mouth = heat > 0.55f ? 0.55f : 0;
        if (down) { p.chest += new V3(3, 0, -4); p.head += new V3(4, 0, -6); } else p.head.z += 2;
    }

    /// Where the keyboard is, in cat space.
    V3 Middle(float near) { if (!On) return new V3(41, 0, 0); float k = smooth(show); return V3.Mix(new V3(-14, near * 22, 12), new V3(41, 0, 0), k) + new V3(0, near * 12, 24) * sin(k * PI); }

    // ---- drawings. Canvas units, y up.
    static PointF Flat(V3 v, float h) => new PointF(120 + v.x * cos(h) - v.y * sin(h), 58 + (v.x * sin(h) + v.y * cos(h)) * 0.42f + v.z * 0.9075f);
    static Pen Round(Color c, float w) => new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    static Color See(string c, float al) => Color.FromArgb((int)(clamp01(al) * 255), Style.Rgb(c));

    [ThreadStatic] static Surface spare;
    /// Puts the keyboard behind what is already in the picture, so the paws land on top of it.
    public static unsafe void Under(Surface to, Animator a, float scale, float ox, float oy)
    {
        if (a.keys.show <= 0.01f) return;
        if (spare == null || spare.w != to.w || spare.h != to.h) { spare?.Dispose(); spare = new Surface(to.w, to.h); }
        spare.Clear(); using (var g = Graphics.FromImage(spare.bmp)) { Effects.Setup(g, to.h, scale, ox, oy); a.keys.Board(g, a.heading); g.Flush(FlushIntention.Sync); }
        Native.GdiFlush(); byte* d = (byte*)to.bits, s = (byte*)spare.bits;
        for (int i = 0, n = to.w * to.h; i < n; i++, d += 4, s += 4) { int room = 255 - d[3]; if (room == 0 || s[3] == 0) continue; for (int c = 0; c < 4; c++) d[c] = (byte)Math.Min(255, d[c] + (s[c] * room + 127) / 255); }
    }

    void Board(Graphics g, float h)
    {
        float near = cos(h) <= 0 ? 1 : -1, size = On ? 0.35f + 0.65f * smooth(show) : show, turn = On ? (1 - smooth(show)) * 1.7f * near : 0, shake = (float)Math.Exp(-since * 16) * (0.6f + heat * 0.6f);
        var mid = Middle(near); mid.z += 2.5f * shake * abs(sin(since * 40)); float ct = cos(turn), st = sin(turn), tilt = -side * 0.09f * shake;
        PointF At(float v, float u, float z) { v *= size; u *= size; return Flat(mid + new V3(v * ct - u * st, v * st + u * ct, z * size + max(0, tilt * u)), h); }
        PointF[] Quad(float v0, float v1, float u0, float u1, float z) => new[] { At(v0, u0, z), At(v0, u1, z), At(v1, u1, z), At(v1, u0, z) };
        const float V = 11, W = 28, H = 5;
        var low = Quad(-V, V, -W, W, 0); var top = Quad(-V, V, -W, W, H); var walls = new List<PointF[]>(); for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; walls.Add(new[] { low[i], low[j], top[j], top[i] }); }
        using (var b = new SolidBrush(Color.FromArgb((int)(36 * size), 0, 0, 0))) { var dark = new PointF[4]; for (int i = 0; i < 4; i++) dark[i] = new PointF(low[i].X + 3 + mid.z * 0.24f, low[i].Y - 3 - mid.z * 0.9f); g.FillPolygon(b, dark); }
        using (var p = Round(Style.Rgb("FAFAF7"), 5)) { foreach (var w in walls) g.DrawPolygon(p, w); g.DrawPolygon(p, top); }
        using (var b = new SolidBrush(Style.Rgb("A9A294"))) foreach (var w in walls) g.FillPolygon(b, w);
        using (var b = new SolidBrush(Style.Rgb("E4DED0"))) g.FillPolygon(b, top);
        using (var plain = new SolidBrush(Style.Rgb("565C69"))) using (var hot = new SolidBrush(Style.Rgb(Model.Accent)))
            for (int r = 0; r < 4; r++)
            {
                float v0 = -V + 1.8f + r * 4.7f, v1 = v0 + 3.7f;
                if (r == 0) { g.FillPolygon(hot, Quad(v0, v1, -11, 11, H + 0.6f)); g.FillPolygon(plain, Quad(v0, v1, -26, -13, H + 0.6f)); g.FillPolygon(plain, Quad(v0, v1, 13, 26, H + 0.6f)); continue; }
                for (int c = 0; c < 9; c++)
                {
                    float u = -26 + c * 5.8f; bool pressed = u > -5 && left < 0.09f || u < 0 && right < 0.09f;
                    g.FillPolygon(r == 3 && c == 0 ? hot : plain, Quad(v0, v1, u, u + 4.8f, pressed && Math.Abs(Math.Abs(u + 2.4f) - 12) < 8 ? H - 1.2f : H + 0.8f));
                }
            }
    }

    /// In front of everything: the lines of a slam, and the keys that did not survive it.
    public void Over(Graphics g, float heading)
    {
        foreach (var hit in hits)
        {
            var at = Flat(new V3(42, hit.side * 13, 7), heading); float t = hit.age;
            if (t < 0.16f) for (int i = -1; i <= 1; i++)
                {
                    float k = t / 0.16f, q = PI / 2 + i * 0.75f, r0 = 9 + 7 * k, r1 = r0 + 6 * (1 - k * 0.5f); PointF a = new PointF(at.X + cos(q) * r0, at.Y + sin(q) * r0), b = new PointF(at.X + cos(q) * r1, at.Y + sin(q) * r1);
                    using (var p = Round(See("FAFAF7", 0.9f * (1 - k)), 4)) g.DrawLine(p, a, b); using (var p = Round(See("1A1A1A", 1 - k), 1.7f)) g.DrawLine(p, a, b);
                }
            float vx = (hit.seed * 37 % 100 / 100f - 0.5f) * 110, vy = 105 + hit.seed * 53 % 45, al = 1 - smooth((t - 0.4f) / 0.2f); var st = g.Save();
            g.TranslateTransform(at.X + vx * t, at.Y + 4 + vy * t - 230 * t * t); g.RotateTransform(vx * 9 * t);
            using (var p = Round(See("FAFAF7", al), 2.6f)) g.DrawRectangle(p, -2.6f, -2.4f, 5.2f, 4.8f); using (var b = new SolidBrush(See(hit.seed % 4 == 0 ? Model.Accent : "565C69", al))) g.FillRectangle(b, -2.6f, -2.4f, 5.2f, 4.8f); g.Restore(st);
        }
    }
}
