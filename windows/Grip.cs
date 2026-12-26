using System;
using System.Drawing;
using System.Windows.Forms;

/// Lets the person pick up an animal. An unseen pad lies over it, but only after the hand moved there by itself: an animal that walks under a resting pointer never eats a click.
sealed class Grip : IDisposable
{
    sealed class Pad : Layer
    {
        public Pad() : base(true) { }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x201) { Native.SetCapture(Handle); return; }
            if (m.Msg == 0x20) { Native.SetCursor(SystemPointer.Arrow); m.Result = (IntPtr)1; return; }
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }        // the window with the keyboard keeps it
            base.WndProc(ref m);
        }
    }
    Pad pad; bool over, shown; double startX, startY; int w, h;
    public bool Armed { get; private set; } public bool Pressed { get; private set; } public bool Held { get; private set; } public bool Clicked { get; private set; }
    public double OffX { get; private set; } public double OffY { get; private set; }       // from the hand to the animal

    /// The rules, without a window. Screen pixels.
    public void Feel(double cx, double cy, double rx, double ry, double x, double y, bool moved, bool down, bool allowed, double S)
    {
        double dx = (x - cx) / rx, dy = (y - cy) / ry; bool inside = dx * dx + dy * dy < 1; Clicked = false;
        if (Pressed) { if (!down) { Clicked = !Held; Pressed = Held = Armed = false; } else if (M.hypot(x - startX, y - startY) > 6 * S) Held = true; }
        else if (!allowed || !inside) Armed = false;
        else if (Armed && down) { Pressed = true; startX = x; startY = y; OffX = cx - x; OffY = cy - y; }
        else if (!over && moved && !down) Armed = true;
        over = inside;
    }
    public void Show(double cx, double cy, double rx, double ry)
    {
        bool on = Armed || Pressed; if (!on) { if (shown) { pad.Show(false); shown = false; } return; }
        if (pad == null) pad = new Pad(); int nw = (int)(2 * rx), nh = (int)(2 * ry);
        if (nw != w || nh != h) { w = nw; h = nh; var c = pad.Canvas(w, h); c.Clear(); using (var g = Graphics.FromImage(c.bmp)) using (var b = new SolidBrush(Color.FromArgb(2, 0, 0, 0))) g.FillEllipse(b, 0, 0, w, h); }
        pad.Present((int)(cx - rx), (int)(cy - ry), 1); if (!shown) { pad.Show(true); pad.Raise(); shown = true; }
    }
    public void Dispose() { pad?.Dispose(); pad = null; }
}
