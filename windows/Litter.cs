using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

/// What the cat leaves lying about: muddy paw prints that fade, and notes. Screen pixels, y down.
sealed class Litter : IDisposable
{
    const double Life = 8.5, Fades = 1.5;
    sealed class Print { public Layer win; public double age = 99; public int x, y; }
    sealed class Paper : Layer { public Action away; public Paper() : base(true) { } protected override void WndProc(ref Message m) { if (m.Msg == 0x201 || m.Msg == 0x204) { away(); return; } base.WndProc(ref m); } }
    readonly List<Print> prints = new List<Print>(); double lastX, lastY; int foot;
    Paper note; bool gone; double noteAge; int noteW, noteH, said = (int)M.random(0, Notes); public bool HasNote => note != null;
    public const int Notes = 5;
    public int Showing => prints.Count(p => p.age < Life);

    public void Step(double dt, bool muddy, double x, double y, double S, double k)
    {
        foreach (var p in prints)
        {
            if (p.age > Life) continue; double was = p.age; p.age += dt;
            if (p.age > Life) p.win.Show(false); else if (p.age > Life - Fades) p.win.Present(p.x, p.y, (Life - p.age) / Fades);
        }
        double dx = x - lastX, dy = y - lastY, d = M.hypot(dx, dy);
        if (d > 26 * S * k) { lastX = x; lastY = y; if (muddy && d < 200 * S) Stamp(x, y, Math.Atan2(dy, dx), S, k); }
        if (note != null) { noteAge += dt; if (gone || noteAge > 45) { note.Dispose(); note = null; } }
    }
    void Stamp(double x, double y, double way, double S, double k)
    {
        var p = prints.FirstOrDefault(q => q.age > Life); if (p == null) { if (prints.Count >= 40) return; prints.Add(p = new Print { win = new Layer(false) }); }
        int n = (int)Math.Ceiling(22 * S * k); var c = p.win.Canvas(n, n); c.Clear(); int s = ++foot % 2 == 0 ? 1 : -1;
        using (var g = Graphics.FromImage(c.bmp)) Paw(g, n, way);
        p.x = (int)(x - Math.Sin(way) * s * 6 * S * k - n / 2.0); p.y = (int)(y + Math.Cos(way) * s * 4 * S * k - n / 2.0); p.age = 0; p.win.Present(p.x, p.y, 1); p.win.Show(true); p.win.Raise();
    }
    public static void Paw(Graphics g, int n, double way)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(n / 2f, n / 2f); g.RotateTransform((float)(way * 57.29578) + 90); g.ScaleTransform(n / 22f, n / 22f);
        using (var mud = new SolidBrush(Color.FromArgb(205, 104, 72, 46)))
        {
            g.FillEllipse(mud, -4.6f, -1, 9.2f, 7.6f);
            foreach (var (x, y) in new[] { (-5.6f, -2.2f), (-2.1f, -5.2f), (2.1f, -5.2f), (5.6f, -2.2f) }) g.FillEllipse(mud, x - 1.7f, y - 2.1f, 3.4f, 4.2f);
        }
    }

    public void Bring(double S)
    {
        note?.Dispose(); gone = false; noteAge = 0; said = (said + 1 + (int)M.random(0, Notes - 1)) % Notes;
        note = new Paper { away = () => gone = true }; noteW = (int)(210 * S); noteH = (int)(130 * S); var c = note.Canvas(noteW, noteH); c.Clear();
        using (var g = Graphics.FromImage(c.bmp)) Write(g, noteW, noteH, (float)S, Lang.L("note." + said));
    }
    public static void Write(Graphics g, int w, int h, float S, string text)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var shade = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillRectangle(shade, 4 * S, 5 * S, w - 4 * S, h - 5 * S);
        using (var paper = new SolidBrush(Color.FromArgb(255, 255, 243, 176))) g.FillRectangle(paper, 0, 0, w - 4 * S, h - 4 * S);
        using (var tape = new SolidBrush(Color.FromArgb(255, 245, 221, 120))) g.FillRectangle(tape, 0, 0, w - 4 * S, 16 * S);
        using (var ink = new SolidBrush(Color.FromArgb(255, 70, 56, 44))) using (var font = new Font("Segoe Print", 15 * S, FontStyle.Regular, GraphicsUnit.Pixel)) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(text, font, ink, new RectangleF(8 * S, 18 * S, w - 20 * S, h - 24 * S), mid);
        var st = g.Save(); g.TranslateTransform(w - 26 * S, h - 26 * S); g.ScaleTransform(0.8f, 0.8f); Paw(g, (int)(22 * S), -0.5 * Math.PI); g.Restore(st);
        using (var x = new Pen(Color.FromArgb(160, 90, 70, 40), 1.4f * S)) { float q = w - 13 * S, e = 8 * S, r = 3 * S; g.DrawLine(x, q - r, e - r, q + r, e + r); g.DrawLine(x, q - r, e + r, q + r, e - r); }
    }
    /// Held by its near edge, behind the cat.
    public void Carry(double x, double y, int side, double S) { if (note == null) return; noteAge = 0; note.Present((int)(side < 0 ? x - noteW - 14 * S : x + 14 * S), (int)(y - noteH - 4 * S), 1); note.Show(true); }
    public void Raise() { note?.Raise(); }
    public void Clear() { foreach (var p in prints) p.win.Dispose(); prints.Clear(); note?.Dispose(); note = null; }
    public void Dispose() => Clear();
}
