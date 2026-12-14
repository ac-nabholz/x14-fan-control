using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace X14FanControl
{
    // =====================================================================================
    //  Theme for the gaming layout (dark, neon accent: cyan or red)
    // =====================================================================================
    public static class G
    {
        public static readonly Color Back = Color.FromArgb(11, 12, 14);
        public static readonly Color Panel = Color.FromArgb(21, 23, 27);
        public static readonly Color PanelHi = Color.FromArgb(31, 34, 40);
        public static readonly Color Inset = Color.FromArgb(14, 15, 18);
        public static readonly Color Line = Color.FromArgb(44, 48, 56);
        public static readonly Color Dim = Color.FromArgb(46, 50, 58);
        public static readonly Color Text = Color.FromArgb(232, 235, 240);
        public static readonly Color Muted = Color.FromArgb(132, 139, 150);

        public static readonly Color SysLine = Color.FromArgb(170, 140, 255);

        public static Color Accent, AccentDeep, Hot, Warm, CpuLine, GpuLine;
        public static bool Red { get; private set; }

        static G() { SetAccent(false); }

        public static void SetAccent(bool red)
        {
            Red = red;
            Version++;
            if (red)
            {
                Accent = Color.FromArgb(238, 42, 50);
                AccentDeep = Color.FromArgb(78, 14, 18);
                Warm = Color.FromArgb(255, 140, 40);
                Hot = Color.FromArgb(255, 214, 0);
                CpuLine = Color.FromArgb(255, 140, 40);
                GpuLine = Color.FromArgb(255, 214, 0);
            }
            else
            {
                Accent = Color.FromArgb(0, 212, 235);
                AccentDeep = Color.FromArgb(0, 58, 68);
                Warm = Color.FromArgb(255, 170, 0);
                Hot = Color.FromArgb(255, 45, 85);
                CpuLine = Color.FromArgb(255, 122, 48);
                GpuLine = Color.FromArgb(80, 230, 120);
            }
        }

        /// <summary>Accent while cool, then warm, then hot.</summary>
        public static Color TempColor(float t)
        {
            if (t < 70) return Accent;
            if (t < 80) return Lerp(Accent, Warm, (t - 70) / 10f);
            if (t < 90) return Lerp(Warm, Hot, (t - 80) / 10f);
            return Hot;
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color A(int alpha, Color c)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c);
        }

        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Font F(string family, float size)
        {
            return F(family, size, FontStyle.Regular);
        }

        public static Font F(string family, float size, FontStyle style)
        {
            string key = family + "|" + size + "|" + style;
            Font f;
            if (!fonts.TryGetValue(key, out f))
            {
                f = new Font(family, size, style);
                fonts[key] = f;
            }
            return f;
        }

        public static Font Head(float size) { return F("Bahnschrift SemiBold", size); }
        public static Font Body(float size) { return F("Bahnschrift", size); }
        public static Font Light(float size) { return F("Bahnschrift Light", size); }

        /// <summary>Screen scale factor (DPI / 96). The app is system-DPI aware, so it never changes.</summary>
        public static readonly float K = ScreenK();

        private static float ScreenK()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        /// <summary>Incremented whenever the accent colour changes, so cached layers can be rebuilt.</summary>
        public static int Version { get; private set; }

        /// <summary>Off-screen layer. Opaque layers (no alpha) are needed for ClearType text.</summary>
        public static Bitmap Layer(int w, int h, bool alpha)
        {
            return new Bitmap(Math.Max(1, w), Math.Max(1, h),
                alpha ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppRgb);
        }

        /// <summary>
        /// Converts a finished opaque layer to premultiplied ARGB, the format GDI+ copies fastest
        /// (copying 32bppRgb onto the screen buffer converts every pixel on every frame).
        /// </summary>
        public static Bitmap Finish(Bitmap rgb)
        {
            Bitmap fast = rgb.Clone(new Rectangle(0, 0, rgb.Width, rgb.Height), PixelFormat.Format32bppPArgb);
            rgb.Dispose();
            return fast;
        }

        /// <summary>Copies the part of a layer (placed at x,y) that lies in clip.</summary>
        public static void Blit(Graphics g, Bitmap b, Rectangle clip, int x, int y)
        {
            Blit(g, b, clip, x, y, false);
        }

        /// <summary>opaque: the layer covers everything below, so GDI+ may copy instead of blend.</summary>
        public static void Blit(Graphics g, Bitmap b, Rectangle clip, int x, int y, bool opaque)
        {
            Rectangle dst = Rectangle.Intersect(clip, new Rectangle(x, y, b.Width, b.Height));
            if (dst.Width <= 0 || dst.Height <= 0) return;
            CompositingMode old = g.CompositingMode;
            if (opaque) g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(b, dst, new Rectangle(dst.X - x, dst.Y - y, dst.Width, dst.Height), GraphicsUnit.Pixel);
            if (opaque) g.CompositingMode = old;
        }

        public static void Drop(ref Bitmap b)
        {
            if (b != null) { b.Dispose(); b = null; }
        }

        private static Graphics measureG;
        private static readonly Dictionary<Font, Dictionary<char, int>> charWidths = new Dictionary<Font, Dictionary<char, int>>();

        /// <summary>Width of one character, measured once per font.</summary>
        public static int CharWidth(Font f, char ch)
        {
            Dictionary<char, int> map;
            if (!charWidths.TryGetValue(f, out map))
            {
                map = new Dictionary<char, int>();
                charWidths[f] = map;
            }
            int w;
            if (!map.TryGetValue(ch, out w))
            {
                // measure against the screen DC: the overload without a device context pads
                // single characters and returns about twice the real width
                if (measureG == null) measureG = Graphics.FromHwnd(IntPtr.Zero);
                w = TextRenderer.MeasureText(measureG, ch.ToString(), f, Size.Empty, TextFormatFlags.NoPadding).Width;
                map[ch] = w;
            }
            return w;
        }

        /// <summary>Draws text with extra letter spacing (GDI has no tracking).</summary>
        public static int DrawSpaced(Graphics g, string text, Font f, Color c, int x, int y, float spacing)
        {
            float cx = x;
            foreach (char ch in text)
            {
                TextRenderer.DrawText(g, ch.ToString(), f, new Point((int)cx, y), c, TextFormatFlags.NoPadding);
                cx += CharWidth(f, ch) + spacing;
            }
            return (int)(cx - x - spacing);
        }

        public static int MeasureSpaced(Graphics g, string text, Font f, float spacing)
        {
            float w = 0;
            foreach (char ch in text) w += CharWidth(f, ch) + spacing;
            return (int)Math.Max(0, w - spacing);
        }

        /// <summary>Width of spaced text in 96-dpi units (for sizes that WinForms scales later).</summary>
        public static int LogicalSpacedWidth(string text, Font f, float spacing96)
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                float k = g.DpiX / 96f;
                return (int)Math.Ceiling(MeasureSpaced(g, text, f, spacing96 * k) / k);
            }
        }

        public static GraphicsPath Chamfer(RectangleF r, float c, bool tl, bool tr, bool br, bool bl)
        {
            var pts = new List<PointF>();
            if (tl) { pts.Add(new PointF(r.Left, r.Top + c)); pts.Add(new PointF(r.Left + c, r.Top)); }
            else pts.Add(new PointF(r.Left, r.Top));
            if (tr) { pts.Add(new PointF(r.Right - c, r.Top)); pts.Add(new PointF(r.Right, r.Top + c)); }
            else pts.Add(new PointF(r.Right, r.Top));
            if (br) { pts.Add(new PointF(r.Right, r.Bottom - c)); pts.Add(new PointF(r.Right - c, r.Bottom)); }
            else pts.Add(new PointF(r.Right, r.Bottom));
            if (bl) { pts.Add(new PointF(r.Left + c, r.Bottom)); pts.Add(new PointF(r.Left, r.Bottom - c)); }
            else pts.Add(new PointF(r.Left, r.Bottom));
            var p = new GraphicsPath();
            p.AddPolygon(pts.ToArray());
            return p;
        }

        public static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static PointF Polar(float cx, float cy, float r, float deg)
        {
            double a = deg * Math.PI / 180.0;
            return new PointF(cx + (float)(r * Math.Cos(a)), cy + (float)(r * Math.Sin(a)));
        }

        /// <summary>Small 5-blade fan glyph.</summary>
        public static void DrawFanGlyph(Graphics g, float cx, float cy, float r, float angle, Color c)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angle);
            using (var b = new SolidBrush(c))
            {
                for (int i = 0; i < 5; i++)
                {
                    g.FillEllipse(b, -r * 0.2f, -r, r * 0.42f, r * 0.82f);
                    g.RotateTransform(72f);
                }
            }
            g.Restore(st);
            using (var hub = new SolidBrush(G.Inset)) g.FillEllipse(hub, cx - r * 0.2f, cy - r * 0.2f, r * 0.4f, r * 0.4f);
        }

        public static bool Minimized(Control c)
        {
            Form f = c.FindForm();
            return f == null || f.WindowState == FormWindowState.Minimized;
        }
    }

    // =====================================================================================
    //  Shared animation clock (one timer for all animated controls, 15 fps)
    // =====================================================================================
    public interface IAnimated
    {
        /// <summary>Advance by dt seconds; return false when nothing is moving any more.</summary>
        bool Animate(float dt);
    }

    /// <summary>
    /// One timer for all animations. When animations are not allowed (switched off, window in the
    /// background or minimized, running on battery) nothing is scheduled: Start() lets the control
    /// jump to its end state once (dt = SnapDt) and continuous effects stay still.
    /// </summary>
    public static class Anim
    {
        public const float SnapDt = 10f;
        private const int IntervalMs = 66;   // ~15 fps

        private static Timer timer;
        private static readonly List<IAnimated> items = new List<IAnimated>();
        private static readonly List<IAnimated> known = new List<IAnimated>();
        private static DateTime last;
        private static bool allowed = true;

        public static bool Allowed { get { return allowed; } }

        public static void Start(IAnimated a)
        {
            if (!known.Contains(a)) known.Add(a);
            if (!allowed)
            {
                try { a.Animate(SnapDt); } catch { }
                return;
            }
            if (timer == null)
            {
                timer = new Timer { Interval = IntervalMs };
                timer.Tick += Tick;
            }
            if (!items.Contains(a)) items.Add(a);
            if (!timer.Enabled)
            {
                last = DateTime.UtcNow;
                timer.Start();
            }
        }

        public static void SetAllowed(bool on)
        {
            if (on == allowed) return;
            allowed = on;
            if (on)
            {
                foreach (IAnimated a in known.ToArray()) Start(a);
            }
            else
            {
                if (timer != null) timer.Stop();
                IAnimated[] running = items.ToArray();
                items.Clear();
                foreach (IAnimated a in running)
                {
                    try { a.Animate(SnapDt); } catch { }
                }
            }
        }

        /// <summary>Forgets controls that were disposed (the window rebuilds its views when the language changes).</summary>
        public static void Prune()
        {
            known.RemoveAll(Dead);
            items.RemoveAll(Dead);
        }

        private static bool Dead(IAnimated a)
        {
            var c = a as Control;
            return c != null && c.IsDisposed;
        }

        private static void Tick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            float dt = (float)(now - last).TotalSeconds;
            last = now;
            if (dt > 0.2f) dt = 0.2f;
            foreach (IAnimated a in items.ToArray())
            {
                bool keep;
                try { keep = a.Animate(dt); } catch { keep = false; }
                if (!keep) items.Remove(a);
            }
            if (items.Count == 0) timer.Stop();
        }
    }

    // =====================================================================================
    //  Header with title, slanted accent bars and a light sweep along the bottom edge
    // =====================================================================================
    public sealed class GamingHeader : PaintedControl, IAnimated
    {
        private float sweep;
        private Bitmap layer;
        private int layerVersion = -1;
        public string Title = "FAN CONTROL";
        public string Sub = "SWIFT X 14  ·  THERMAL CENTER";

        public GamingHeader()
        {
            BackColor = G.Back;
            Height = 54;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Anim.Start(this);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref layer);
        }

        private Rectangle SweepStrip
        {
            get { int h = (int)(6 * G.K); return new Rectangle(0, Height - h, Width, h); }
        }

        public bool Animate(float dt)
        {
            if (!Visible || !Anim.Allowed)
            {
                Invalidate(SweepStrip);   // remove a half-drawn sweep
                return false;
            }
            sweep += dt * 0.22f;
            if (sweep > 1f) sweep -= 1f;
            if (!G.Minimized(this)) Invalidate(SweepStrip);
            return true;
        }

        private void BuildLayer()
        {
            G.Drop(ref layer);
            layer = G.Layer(Width, Height, false);
            layerVersion = G.Version;
            float k = G.K;
            using (Graphics g = Graphics.FromImage(layer))
            {
                g.Clear(G.Back);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float top = 8 * k, bottom = Height - 12 * k;
                for (int i = 0; i < 2; i++)
                {
                    float x = i * 10 * k;
                    var poly = new[]
                    {
                        new PointF(x + 8 * k, top), new PointF(x + 14 * k, top),
                        new PointF(x + 6 * k, bottom), new PointF(x, bottom)
                    };
                    using (var b = new SolidBrush(i == 0 ? G.Accent : G.A(110, G.Accent))) g.FillPolygon(b, poly);
                }
                g.SmoothingMode = SmoothingMode.None;

                int tx = (int)(34 * k);
                Font tf = G.Head(16f);
                G.DrawSpaced(g, Title, tf, G.Text, tx, (int)(4 * k), 3 * k);
                G.DrawSpaced(g, Sub, G.Body(8f), G.Muted, tx + (int)(1 * k), (int)(4 * k) + tf.Height, 2 * k);

                // bottom accent line fading to the right
                int ly = Height - (int)(3 * k);
                int lh = Math.Max(1, (int)(2 * k));
                using (var lb = new LinearGradientBrush(new Rectangle(0, ly, Math.Max(2, Width), lh), G.A(220, G.Accent), G.A(0, G.Accent), LinearGradientMode.Horizontal))
                    g.FillRectangle(lb, new Rectangle(0, ly, Math.Max(1, Width), lh));
            }
            layer = G.Finish(layer);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            if (layer == null || layerVersion != G.Version) BuildLayer();
            Graphics g = e.Graphics;
            G.Blit(g, layer, e.ClipRectangle, 0, 0, true);
            if (!Anim.Allowed) return;

            float k = G.K;
            int ly = Height - (int)(3 * k);
            int lh = Math.Max(1, (int)(2 * k));
            float sw = 160 * k;
            float sx = sweep * (Width + sw) - sw;
            var sr = new RectangleF(sx, ly - k, sw, lh + 2 * k);
            using (var sb = new LinearGradientBrush(new RectangleF(sx - 1, sr.Y, sw + 2, sr.Height), Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
            {
                var blend = new ColorBlend(3);
                blend.Colors = new[] { G.A(0, Color.White), G.A(200, Color.White), G.A(0, Color.White) };
                blend.Positions = new[] { 0f, 0.5f, 1f };
                sb.InterpolationColors = blend;
                g.FillRectangle(sb, sr);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) G.Drop(ref layer);
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Dark panel with a slanted title tab (children go inside Padding)
    // =====================================================================================
    public class NeonPanel : Panel
    {
        private string title;
        private string hint;
        private bool active;

        public NeonPanel(string title)
        {
            this.title = title;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = G.Panel;
            Padding = new Padding(12, 40, 12, 12);
        }

        public string Hint { get { return hint; } set { hint = value; Invalidate(); } }
        public string Title { get { return title; } set { title = value; Invalidate(); } }
        public bool Active { get { return active; } set { if (active == value) return; active = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(Parent != null ? Parent.BackColor : G.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = G.Chamfer(r, 12 * k, false, false, true, false))
            {
                using (var b = new SolidBrush(G.Panel)) g.FillPath(b, path);
                using (var p = new Pen(active ? G.A(150, G.Accent) : G.Line)) g.DrawPath(p, path);
            }

            // title tab
            Font tf = G.Head(9.5f);
            int th = (int)(28 * k);
            int tw = G.MeasureSpaced(g, title, tf, 2 * k) + (int)(30 * k);
            var tab = new[]
            {
                new PointF(0.5f, 0.5f), new PointF(tw, 0.5f), new PointF(tw + 14 * k, th), new PointF(0.5f, th)
            };
            using (var b = new SolidBrush(active ? G.AccentDeep : G.PanelHi)) g.FillPolygon(b, tab);
            using (var b = new SolidBrush(G.Accent)) g.FillRectangle(b, 0, 0, 3 * k, th);
            g.SmoothingMode = SmoothingMode.None;

            // accent line under the tab, fading out
            using (var lb = new LinearGradientBrush(new RectangleF(0, th, Math.Max(2, Width * 0.6f), 2), G.A(active ? 230 : 120, G.Accent), G.A(0, G.Accent), LinearGradientMode.Horizontal))
                g.FillRectangle(lb, 0, th, Width * 0.6f, Math.Max(1, k));

            G.DrawSpaced(g, title, tf, active ? G.Accent : G.Text, (int)(14 * k), (th - tf.Height) / 2, 2 * k);
            if (!string.IsNullOrEmpty(hint))
            {
                Font hf = G.Body(8f);
                Size hs = TextRenderer.MeasureText(g, hint, hf, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, hint, hf, new Point(Width - hs.Width - (int)(14 * k), (th - hs.Height) / 2), G.Muted, TextFormatFlags.NoPadding);
            }
        }
    }

    // =====================================================================================
    //  Temperature gauge: 270° arc with ticks, eased value, glow, pulsing when hot
    //  Static parts and the fully lit arc are pre-rendered; each frame only clips the lit
    //  layer to the current angle and draws the texts.
    // =====================================================================================
    public sealed class ArcGauge : PaintedControl, IAnimated
    {
        public string Label = "CPU";
        public string Unit = "°C";
        public float Min = 20, Max = 100;
        private float target = float.NaN, shown = float.NaN, pulse;
        private string sub = "";
        private string power;   // e.g. "12,3 W"; null = hidden

        private Bitmap bgLayer, litLayer;
        private int layerVersion = -1;

        public ArcGauge()
        {
            BackColor = G.Panel;
            Size = new Size(200, 190);
        }

        public void SetPower(string text)
        {
            if (text == power) return;
            power = text;
            Invalidate();
        }

        public void SetValue(float v, string subText)
        {
            target = v;
            sub = subText ?? "";
            Anim.Start(this);
            Invalidate();
        }

        private float Goal { get { return float.IsNaN(target) ? Min : target; } }
        private bool Hot { get { return !float.IsNaN(target) && target >= 85; } }

        public bool Animate(float dt)
        {
            if (!Visible) return false;
            if (float.IsNaN(shown)) shown = Min;
            bool busy = false;
            float d = Goal - shown;
            // the display shows whole degrees: stop easing once the rest is invisible
            if (Math.Abs(d) > 0.3f) { shown += d * Math.Min(1f, dt * 5f); busy = true; }
            else { if (shown != Goal) { shown = Goal; busy = true; } }
            if (Hot && Anim.Allowed) { pulse += dt * 5f; busy = true; }
            if (busy && !G.Minimized(this)) Invalidate();
            return busy && Anim.Allowed;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref bgLayer);
            G.Drop(ref litLayer);
        }

        // geometry shared by the layers and the live drawing
        private float Cx { get { return Width / 2f; } }
        private float Size0 { get { return Math.Min(Width, Height) - 4 * G.K; } }
        private float Cy { get { return Height / 2f + Size0 * 0.05f; } }
        private float Thick { get { return 11 * G.K; } }
        private float RArc { get { return Size0 / 2f - 14 * G.K; } }

        private void BuildLayers()
        {
            G.Drop(ref bgLayer);
            G.Drop(ref litLayer);
            layerVersion = G.Version;
            float k = G.K, cx = Cx, cy = Cy, thick = Thick, rArc = RArc;
            var arcR = new RectangleF(cx - rArc, cy - rArc, 2 * rArc, 2 * rArc);
            const int nt = 40;

            bgLayer = G.Layer(Width, Height, false);
            using (Graphics g = Graphics.FromImage(bgLayer))
            {
                g.Clear(BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float rDisc = rArc - thick / 2 - 7 * k;
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(cx - rDisc, cy - rDisc, 2 * rDisc, 2 * rDisc);
                    using (var pb = new PathGradientBrush(path))
                    {
                        pb.CenterColor = Color.FromArgb(30, 34, 41);
                        pb.SurroundColors = new[] { G.Inset };
                        g.FillPath(pb, path);
                    }
                }
                using (var pen = new Pen(G.Line, k)) g.DrawEllipse(pen, cx - rDisc, cy - rDisc, 2 * rDisc, 2 * rDisc);
                using (var tp = new Pen(G.Dim, k))
                {
                    for (int i = 0; i <= nt; i++)
                    {
                        float a = 135f + 270f * i / nt;
                        bool major = i % 5 == 0;
                        float r1 = rArc + thick / 2 + 3 * k, r2 = r1 + (major ? 7 * k : 4 * k);
                        tp.Width = (major ? 2f : 1f) * k;
                        g.DrawLine(tp, G.Polar(cx, cy, r1, a), G.Polar(cx, cy, r2, a));
                    }
                }
                using (var pen = new Pen(Color.FromArgb(29, 32, 38), thick)) g.DrawArc(pen, arcR, 135, 270);
                g.SmoothingMode = SmoothingMode.None;

                Font mf = G.Body(7.5f);
                string smin = Min.ToString("0") + "°", smax = Max.ToString("0") + "°";
                PointF pMin = G.Polar(cx, cy, rArc, 135f), pMax = G.Polar(cx, cy, rArc, 45f);
                Size mns = TextRenderer.MeasureText(g, smin, mf, Size.Empty, TextFormatFlags.NoPadding);
                Size mxs = TextRenderer.MeasureText(g, smax, mf, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, smin, mf, new Point((int)(pMin.X - mns.Width / 2f), (int)(pMin.Y + thick * 0.9f)), G.Muted, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, smax, mf, new Point((int)(pMax.X - mxs.Width / 2f), (int)(pMax.Y + thick * 0.9f)), G.Muted, TextFormatFlags.NoPadding);
            }
            bgLayer = G.Finish(bgLayer);

            // fully lit arc (glow + colour ramp) and lit ticks, transparent elsewhere
            litLayer = G.Layer(Width, Height, true);
            using (Graphics g = Graphics.FromImage(litLayer))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var tp = new Pen(G.Dim, k))
                {
                    for (int i = 0; i <= nt; i++)
                    {
                        float tf = i / (float)nt;
                        float a = 135f + 270f * tf;
                        bool major = i % 5 == 0;
                        float r1 = rArc + thick / 2 + 3 * k, r2 = r1 + (major ? 7 * k : 4 * k);
                        tp.Width = (major ? 2f : 1f) * k;
                        tp.Color = G.A(210, G.TempColor(Min + tf * (Max - Min)));
                        g.DrawLine(tp, G.Polar(cx, cy, r1, a), G.Polar(cx, cy, r2, a));
                    }
                }
                const int segs = 90;
                float step = 270f / segs;
                using (var pen = new Pen(Color.Black, thick))
                {
                    for (int pass = 0; pass < 2; pass++)
                    {
                        pen.Width = pass == 0 ? thick * 2.1f : thick;
                        for (int s = 0; s < segs; s++)
                        {
                            float tf = (s + 0.5f) / segs;
                            Color c = G.TempColor(Min + tf * (Max - Min));
                            pen.Color = pass == 0 ? G.A(40, c) : c;
                            g.DrawArc(pen, arcR, 135f + s * step, step + (s < segs - 1 ? 0.7f : 0f));
                        }
                    }
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 10 || Height < 10) return;
            if (bgLayer == null || layerVersion != G.Version) BuildLayers();
            Graphics g = e.Graphics;
            float k = G.K, cx = Cx, cy = Cy, thick = Thick, rArc = RArc;

            G.Blit(g, bgLayer, e.ClipRectangle, 0, 0, true);

            float val = float.IsNaN(shown) ? Min : shown;
            float frac = Math.Max(0f, Math.Min(1f, (val - Min) / (Max - Min)));
            bool off = float.IsNaN(target);

            if (frac > 0.002f && !off)
            {
                float sweep = 270f * frac;
                float rc = Math.Max(Width, Height);
                using (var pie = new GraphicsPath())
                {
                    pie.AddPie(cx - rc, cy - rc, 2 * rc, 2 * rc, 135f, sweep);
                    g.SetClip(pie, CombineMode.Intersect);
                    G.Blit(g, litLayer, e.ClipRectangle, 0, 0);
                    g.ResetClip();
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                PointF end = G.Polar(cx, cy, rArc, 135f + sweep);
                Color ec = G.TempColor(val);
                float halo = thick;
                int haloA = 90;
                if (Hot && Anim.Allowed)
                {
                    float p = 0.5f + 0.5f * (float)Math.Sin(pulse);
                    halo = thick * (1f + 0.45f * p);
                    haloA = 70 + (int)(70 * p);
                }
                using (var b = new SolidBrush(G.A(haloA, ec))) g.FillEllipse(b, end.X - halo, end.Y - halo, halo * 2, halo * 2);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, end.X - thick * 0.3f, end.Y - thick * 0.3f, thick * 0.6f, thick * 0.6f);
                g.SmoothingMode = SmoothingMode.None;
            }

            // texts
            string vs = off ? L.TU("off") : Math.Round(val).ToString("0");
            Font vf = G.Head(26f);
            Font uf = G.Head(11f);
            Size vsz = TextRenderer.MeasureText(g, vs, vf, Size.Empty, TextFormatFlags.NoPadding);
            Size usz = TextRenderer.MeasureText(g, Unit, uf, Size.Empty, TextFormatFlags.NoPadding);
            int total = vsz.Width + (off ? 0 : usz.Width + (int)(3 * k));
            int lift = string.IsNullOrEmpty(power) ? 0 : (int)(10 * k);
            int vx = (int)(cx - total / 2f), vy = (int)(cy - vsz.Height / 2f) - lift;
            TextRenderer.DrawText(g, vs, vf, new Point(vx, vy), off ? G.Muted : G.Text, TextFormatFlags.NoPadding);
            if (!off)
                TextRenderer.DrawText(g, Unit, uf, new Point(vx + vsz.Width + (int)(3 * k), vy + (int)(4 * k)), G.TempColor(val), TextFormatFlags.NoPadding);

            Font lf = G.Head(9f);
            int lw = G.MeasureSpaced(g, Label, lf, 2.5f * k);
            G.DrawSpaced(g, Label, lf, G.Muted, (int)(cx - lw / 2f), vy - lf.Height - (int)(1 * k), 2.5f * k);
            if (sub.Length > 0)
            {
                Font sf = G.Body(8f);
                Size ssz = TextRenderer.MeasureText(g, sub, sf, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, sub, sf, new Point((int)(cx - ssz.Width / 2f), vy + vsz.Height + (int)(2 * k)), off ? G.Muted : G.A(220, G.TempColor(val)), TextFormatFlags.NoPadding);
            }
            if (!string.IsNullOrEmpty(power))
            {
                // small power "chip" below the subtitle: bolt + watts
                Font pf = G.Head(9.5f);
                Size psz = TextRenderer.MeasureText(g, power, pf, Size.Empty, TextFormatFlags.NoPadding);
                float bw = 7 * k, gap = 4 * k;
                float total2 = bw + gap + psz.Width;
                float px = cx - total2 / 2f;
                int py = vy + vsz.Height + (int)(4 * k) + (sub.Length > 0 ? G.Body(8f).Height : 0);
                var chip = new RectangleF(px - 7 * k, py - 2 * k, total2 + 14 * k, psz.Height + 4 * k);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath cp = G.Rounded(chip, chip.Height / 2))
                {
                    using (var b = new SolidBrush(G.A(40, G.Accent))) g.FillPath(b, cp);
                    using (var pen = new Pen(G.A(110, G.Accent), k)) g.DrawPath(pen, cp);
                }
                float by = py + psz.Height / 2f;
                var bolt = new[]
                {
                    new PointF(px + bw * 0.65f, by - 6 * k), new PointF(px, by + 0.8f * k), new PointF(px + bw * 0.45f, by + 0.8f * k),
                    new PointF(px + bw * 0.3f, by + 6 * k), new PointF(px + bw, by - 1.2f * k), new PointF(px + bw * 0.55f, by - 1.2f * k)
                };
                using (var b = new SolidBrush(G.Accent)) g.FillPolygon(b, bolt);
                g.SmoothingMode = SmoothingMode.None;
                TextRenderer.DrawText(g, power, pf, new Point((int)(px + bw + gap), py), G.Text, TextFormatFlags.NoPadding);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { G.Drop(ref bgLayer); G.Drop(ref litLayer); }
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Fan gauge: rotating ring of blades (speed follows rpm) plus a progress ring.
    //  Everything except the blades (background, progress ring, texts) is one cached image
    //  that only changes with a new rpm reading. The blade ring repeats every 10°, so 12
    //  pre-rendered frames cover any angle: a frame costs two image copies.
    // =====================================================================================
    public sealed class TurbineGauge : PaintedControl, IAnimated
    {
        private const int Blades = 36;
        private const float Period = 360f / Blades;   // 10°
        private const int Frames = 12;
        // At 15 fps the ring must turn less than half a period per frame, or it seems to stand
        // still or run backwards: 5200 rpm -> 60°/s -> 4°/frame.
        private const float DegPerRpmSecond = 0.0115f;

        public string Label = "FAN";
        public float Max = 5200;
        private float rpm, angle;
        private string sub = "";

        private Bitmap face;            // background + progress ring + texts
        private int faceVersion = -1;
        private string faceKey;
        private Bitmap[] frames;
        private int framesVersion = -1, framesLevel = -2;
        private Point framesAt;

        public TurbineGauge()
        {
            BackColor = G.Panel;
            Size = new Size(200, 190);
        }

        public void SetValue(float value, string subText)
        {
            rpm = Math.Max(0, value);
            sub = subText ?? "";
            Anim.Start(this);
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Anim.Start(this);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            DropLayers();
        }

        private void DropLayers()
        {
            G.Drop(ref face);
            G.Drop(ref plate);
            DropFrames();
        }

        private void DropFrames()
        {
            if (frames != null)
                for (int i = 0; i < frames.Length; i++) G.Drop(ref frames[i]);
            frames = null;
        }

        public bool Animate(float dt)
        {
            if (!Visible || !Anim.Allowed || rpm <= 1f) return false;
            float before = angle;
            angle = (angle + rpm * DegPerRpmSecond * dt) % 360f;
            if (FrameIndex(before) != FrameIndex(angle) && !G.Minimized(this)) Invalidate(BladeRect);
            return true;
        }

        private float Cx { get { return Width / 2f; } }
        private float Cy { get { return Height / 2f; } }
        private float ROuter { get { return (Math.Min(Width, Height) - 4 * G.K) / 2f - 4 * G.K; } }
        private float Frac { get { return Math.Max(0f, Math.Min(1f, rpm / Max)); } }

        private static int FrameIndex(float a)
        {
            float ph = ((a % Period) + Period) % Period;
            return Math.Min(Frames - 1, (int)(ph / Period * Frames));
        }

        private Rectangle BladeRect
        {
            get
            {
                float r2 = ROuter - 9 * G.K;
                int side = (int)Math.Ceiling(2 * r2 + 4 * G.K);
                return new Rectangle((int)Math.Round(Cx - side / 2f), (int)Math.Round(Cy - side / 2f), side, side);
            }
        }

        private Bitmap plate;   // never changes: track ring + centre disc
        private int plateVersion = -1;

        private void BuildPlate()
        {
            G.Drop(ref plate);
            plateVersion = G.Version;
            float k = G.K, cx = Cx, cy = Cy, rOuter = ROuter;
            float r1 = (rOuter - 9 * k) * 0.70f;
            var bmp = G.Layer(Width, Height, false);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var ringR = new RectangleF(cx - rOuter, cy - rOuter, 2 * rOuter, 2 * rOuter);
                using (var pen = new Pen(Color.FromArgb(29, 32, 38), 4 * k)) g.DrawEllipse(pen, ringR);
                float rDisc = r1 - 5 * k;
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(cx - rDisc, cy - rDisc, 2 * rDisc, 2 * rDisc);
                    using (var pb = new PathGradientBrush(path))
                    {
                        pb.CenterColor = Color.FromArgb(30, 34, 41);
                        pb.SurroundColors = new[] { G.Inset };
                        g.FillPath(pb, path);
                    }
                }
                using (var pen = new Pen(G.A(120, G.Accent), k)) g.DrawEllipse(pen, cx - rDisc, cy - rDisc, 2 * rDisc, 2 * rDisc);
            }
            plate = G.Finish(bmp);
        }

        private void BuildFace(string key)
        {
            if (plate == null || plateVersion != G.Version) BuildPlate();
            G.Drop(ref face);
            faceVersion = G.Version;
            faceKey = key;
            float k = G.K, cx = Cx, cy = Cy, rOuter = ROuter, frac = Frac;
            var bmp = G.Layer(Width, Height, false);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(plate, new Rectangle(0, 0, Width, Height), new Rectangle(0, 0, Width, Height), GraphicsUnit.Pixel);
                g.CompositingMode = CompositingMode.SourceOver;
                if (frac > 0.002f)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    var ringR = new RectangleF(cx - rOuter, cy - rOuter, 2 * rOuter, 2 * rOuter);
                    using (var glow = new Pen(G.A(60, G.Accent), 10 * k)) g.DrawArc(glow, ringR, -90, 360 * frac);
                    using (var pen = new Pen(G.Accent, 4 * k)) g.DrawArc(pen, ringR, -90, 360 * frac);
                    g.SmoothingMode = SmoothingMode.None;
                }

                string vs = Math.Round(rpm).ToString("N0");
                Font vf = G.Head(22f);
                Size vsz = TextRenderer.MeasureText(g, vs, vf, Size.Empty, TextFormatFlags.NoPadding);
                int vy = (int)(cy - vsz.Height / 2f);
                TextRenderer.DrawText(g, vs, vf, new Point((int)(cx - vsz.Width / 2f), vy), G.Text, TextFormatFlags.NoPadding);
                Font lf = G.Head(8.5f);
                int lw = G.MeasureSpaced(g, Label, lf, 2.5f * k);
                G.DrawSpaced(g, Label, lf, G.Muted, (int)(cx - lw / 2f), vy - lf.Height, 2.5f * k);
                Font uf = G.Body(8f);
                string u = L.TU("rpm");
                Size usz = TextRenderer.MeasureText(g, u, uf, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, u, uf, new Point((int)(cx - usz.Width / 2f), vy + vsz.Height), G.Accent, TextFormatFlags.NoPadding);
                if (sub.Length > 0)
                {
                    Font sf = G.Body(8f);
                    Size ssz = TextRenderer.MeasureText(g, sub, sf, Size.Empty, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, sub, sf, new Point((int)(cx - ssz.Width / 2f), vy + vsz.Height + usz.Height + (int)(1 * k)), G.Muted, TextFormatFlags.NoPadding);
                }
            }
            face = G.Finish(bmp);
        }

        /// <summary>level: blade brightness in tenths (0..10), -1 = fan stopped (dim).</summary>
        private void BuildFrames(int level)
        {
            DropFrames();
            framesVersion = G.Version;
            framesLevel = level;
            float k = G.K, rOuter = ROuter;
            float r2 = rOuter - 9 * k, r1 = r2 * 0.70f;
            Rectangle br = BladeRect;
            framesAt = br.Location;
            float cxl = Cx - framesAt.X, cyl = Cy - framesAt.Y;
            int alpha = level < 0 ? 70 / 4 : 70 + 185 * level / 10;

            frames = new Bitmap[Frames];
            for (int f = 0; f < Frames; f++)
            {
                frames[f] = G.Layer(br.Width, br.Height, true);
                using (Graphics g = Graphics.FromImage(frames[f]))
                using (var b = new SolidBrush(G.A(alpha, G.Accent)))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float a0 = f * Period / Frames;
                    for (int i = 0; i < Blades; i++)
                    {
                        float a = a0 + i * Period;
                        var poly = new[]
                        {
                            G.Polar(cxl, cyl, r1, a), G.Polar(cxl, cyl, r2, a + 7f),
                            G.Polar(cxl, cyl, r2, a + 10.5f), G.Polar(cxl, cyl, r1, a + 4f)
                        };
                        g.FillPolygon(b, poly);
                    }
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 10 || Height < 10) return;
            Graphics g = e.Graphics;
            float frac = Frac;
            int level = frac > 0.002f ? (int)Math.Round(frac * 10) : -1;
            string key = Math.Round(rpm) + "|" + sub;

            if (face == null || faceVersion != G.Version || faceKey != key) BuildFace(key);
            if (frames == null || framesVersion != G.Version || framesLevel != level) BuildFrames(level);

            G.Blit(g, face, e.ClipRectangle, 0, 0, true);
            G.Blit(g, frames[FrameIndex(angle)], e.ClipRectangle, framesAt.X, framesAt.Y);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DropLayers();
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Mode tile: icon + title + subtitle, glowing and pulsing when selected.
    //  The tile content is cached; the pulse only redraws the outline glow on top.
    // =====================================================================================
    public sealed class ModeTile : PaintedControl, IAnimated
    {
        public readonly ControlMode Mode;
        private readonly string title, subtitle;
        private bool selected, hover;
        private float glow, pulse;

        private Bitmap layer;
        private int layerVersion = -1, layerGlow = -1;
        private bool layerSelected;

        public event EventHandler Chosen;

        public ModeTile(ControlMode mode, string title, string subtitle)
        {
            Mode = mode;
            this.title = title;
            this.subtitle = subtitle;
            BackColor = G.Back;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Size = new Size(220, 70);
        }

        public bool Selected
        {
            get { return selected; }
            set { if (selected == value) return; selected = value; Anim.Start(this); Invalidate(); }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Anim.Start(this);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref layer);
        }

        public bool Animate(float dt)
        {
            if (!Visible) return false;
            float goal = selected ? 1f : (hover || Focused ? 0.45f : 0f);
            bool busy = false;
            if (Math.Abs(goal - glow) > 0.01f) { glow += (goal - glow) * Math.Min(1f, dt * 10f); busy = true; }
            else { if (glow != goal) busy = true; glow = goal; }
            bool repaint = busy;
            if (selected && Anim.Allowed)
            {
                pulse += dt * 3f;
                busy = true;
                if (PulseLevel != paintedLevel) repaint = true;   // only redraw when the glow step changes
            }
            if (repaint && !G.Minimized(this)) Invalidate();
            return busy && Anim.Allowed;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Anim.Start(this); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Anim.Start(this); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Anim.Start(this); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Anim.Start(this); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left) Choose();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Choose(); e.Handled = true; }
        }

        private void Choose()
        {
            EventHandler h = Chosen;
            if (h != null) h(this, EventArgs.Empty);
        }

        private RectangleF Frame { get { float k = G.K; return new RectangleF(1.5f * k, 1.5f * k, Width - 3f * k, Height - 3f * k); } }

        private void BuildLayer(int glowStep)
        {
            G.Drop(ref layer);
            layerVersion = G.Version;
            layerGlow = glowStep;
            layerSelected = selected;
            float gl = glowStep / 10f;
            float k = G.K;
            layer = G.Layer(Width, Height, false);
            using (Graphics g = Graphics.FromImage(layer))
            {
                g.Clear(ParentBack);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF r = Frame;
                using (GraphicsPath path = G.Chamfer(r, 12 * k, true, false, true, false))
                {
                    if (selected)
                        using (var b = new LinearGradientBrush(r, G.Lerp(G.Panel, G.AccentDeep, 0.9f), G.Panel, LinearGradientMode.Vertical))
                            g.FillPath(b, path);
                    else
                        using (var b = new SolidBrush(G.Lerp(G.Panel, G.PanelHi, gl))) g.FillPath(b, path);
                }

                Color ic = G.Lerp(G.Muted, G.Accent, gl);
                float isz = Math.Min(Height - 24 * k, 36 * k);
                var ir = new RectangleF(16 * k, (Height - isz) / 2f, isz, isz);
                DrawIcon(g, ir, ic, k);
                g.SmoothingMode = SmoothingMode.None;

                int tx = (int)(ir.Right + 14 * k);
                Font tf = G.Head(11.5f);
                Font sf = G.Body(8f);
                int ty = (int)((Height - tf.Height - sf.Height) / 2f);
                G.DrawSpaced(g, title, tf, selected ? G.Text : G.Lerp(G.Muted, G.Text, 0.6f + gl * 0.4f), tx, ty, 2f * k);
                TextRenderer.DrawText(g, subtitle, sf, new Point(tx, ty + tf.Height), selected ? G.Accent : G.Muted, TextFormatFlags.NoPadding);
            }
        }

        private const int PulseLevels = 8;
        private readonly Bitmap[] pulseFrames = new Bitmap[PulseLevels];

        private int PulseLevel
        {
            get
            {
                if (!selected) return 0;
                if (!Anim.Allowed) return PulseLevels / 2;
                float p = 0.5f + 0.5f * (float)Math.Sin(pulse);
                return Math.Min(PulseLevels - 1, (int)Math.Round(p * (PulseLevels - 1)));
            }
        }

        private void DropPulseFrames()
        {
            for (int i = 0; i < PulseLevels; i++) G.Drop(ref pulseFrames[i]);
        }

        /// <summary>Finished tile image for one pulse level: content + outline glow + border.</summary>
        private Bitmap PulseFrame(int level, int glowStep)
        {
            if (pulseFrames[level] != null) return pulseFrames[level];
            float k = G.K;
            var bmp = G.Layer(Width, Height, true);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.DrawImage(layer, new Rectangle(0, 0, Width, Height), new Rectangle(0, 0, Width, Height), GraphicsUnit.Pixel);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = G.Chamfer(Frame, 12 * k, true, false, true, false))
                {
                    if (selected)
                    {
                        float p = level / (float)(PulseLevels - 1);
                        using (var gp = new Pen(G.A(40 + (int)(50 * p), G.Accent), 5 * k)) g.DrawPath(gp, path);
                    }
                    using (var pen = new Pen(G.Lerp(G.Line, G.Accent, glowStep / 10f), (selected ? 1.6f : 1f) * k)) g.DrawPath(pen, path);
                }
            }
            pulseFrames[level] = bmp;
            return bmp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 10 || Height < 10) return;
            int glowStep = (int)Math.Round(glow * 10);
            if (layer == null || layerVersion != G.Version || layerGlow != glowStep || layerSelected != selected)
            {
                BuildLayer(glowStep);
                DropPulseFrames();
            }
            int level = PulseLevel;
            paintedLevel = level;
            G.Blit(e.Graphics, PulseFrame(level, glowStep), e.ClipRectangle, 0, 0, true);
        }

        private int paintedLevel = -1;

        private void DrawIcon(Graphics g, RectangleF r, Color c, float k)
        {
            using (var pen = new Pen(c, 2.2f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                switch (Mode)
                {
                    case ControlMode.Auto:
                        G.DrawFanGlyph(g, x + w * 0.45f, y + h * 0.5f, w * 0.42f, 10f, c);
                        using (var bg = new SolidBrush(G.Panel))
                        {
                            g.FillEllipse(bg, x + w * 0.58f, y + h * 0.56f, w * 0.44f, h * 0.44f);
                            g.DrawEllipse(pen, x + w * 0.6f, y + h * 0.58f, w * 0.4f, h * 0.4f);
                            Font af = G.Head(7.5f);
                            Size asz = TextRenderer.MeasureText(g, "A", af, Size.Empty, TextFormatFlags.NoPadding);
                            TextRenderer.DrawText(g, "A", af, new Point((int)(x + w * 0.8f - asz.Width / 2f), (int)(y + h * 0.78f - asz.Height / 2f)), c, TextFormatFlags.NoPadding);
                        }
                        break;
                    case ControlMode.Max:
                        for (int i = 0; i < 3; i++)
                        {
                            float cy = y + h * (0.22f + 0.26f * i);
                            pen.Color = G.A(255 - i * 70, c);
                            g.DrawLines(pen, new[]
                            {
                                new PointF(x + w * 0.15f, cy + h * 0.2f), new PointF(x + w * 0.5f, cy), new PointF(x + w * 0.85f, cy + h * 0.2f)
                            });
                        }
                        break;
                    case ControlMode.Manual:
                        g.DrawLine(pen, x + w * 0.08f, y + h * 0.32f, x + w * 0.92f, y + h * 0.32f);
                        g.DrawLine(pen, x + w * 0.08f, y + h * 0.72f, x + w * 0.92f, y + h * 0.72f);
                        using (var b = new SolidBrush(c))
                        {
                            float d = w * 0.24f;
                            g.FillEllipse(b, x + w * 0.62f - d / 2, y + h * 0.32f - d / 2, d, d);
                            g.FillEllipse(b, x + w * 0.32f - d / 2, y + h * 0.72f - d / 2, d, d);
                        }
                        break;
                    default:
                        using (var ap = new Pen(G.A(120, c), 1.4f * k))
                            g.DrawLines(ap, new[] { new PointF(x + w * 0.08f, y + h * 0.05f), new PointF(x + w * 0.08f, y + h * 0.92f), new PointF(x + w * 0.95f, y + h * 0.92f) });
                        var pts = new[]
                        {
                            new PointF(x + w * 0.16f, y + h * 0.78f), new PointF(x + w * 0.42f, y + h * 0.7f),
                            new PointF(x + w * 0.64f, y + h * 0.42f), new PointF(x + w * 0.88f, y + h * 0.14f)
                        };
                        g.DrawLines(pen, pts);
                        using (var b = new SolidBrush(c))
                            foreach (PointF p in pts) g.FillEllipse(b, p.X - 2.6f * k, p.Y - 2.6f * k, 5.2f * k, 5.2f * k);
                        break;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { G.Drop(ref layer); DropPulseFrames(); }
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Slider 0..100 with glowing fill (mouse + keyboard)
    // =====================================================================================
    public sealed class NeonSlider : PaintedControl, IAnimated
    {
        private int value;
        private float shown;
        private bool dragging;
        public event EventHandler ValueChanged;

        public NeonSlider()
        {
            BackColor = G.Panel;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(280, 50);
        }

        public int Value
        {
            get { return value; }
            set
            {
                value = Util.Clamp(value, 0, 100);
                if (this.value == value) return;
                this.value = value;
                Anim.Start(this);
            }
        }

        private void SetByUser(int v)
        {
            v = Util.Clamp(v, 0, 100);
            if (v == value) return;
            value = v;
            Anim.Start(this);
            EventHandler h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        public bool Animate(float dt)
        {
            if (!Visible) { shown = value; return false; }
            float d = value - shown;
            bool busy = Math.Abs(d) > 0.05f;
            shown = busy ? shown + d * Math.Min(1f, dt * 14f) : value;
            if (!G.Minimized(this)) Invalidate();
            return busy;
        }

        private RectangleF Track(float k)
        {
            float pad = 12 * k;
            return new RectangleF(pad, 12 * k, Width - 2 * pad, 8 * k);
        }

        private int ValueAt(int x)
        {
            float k = G.K;
            RectangleF t = Track(k);
            return (int)Math.Round((x - t.Left) / t.Width * 100f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF t = Track(k);
            using (GraphicsPath p = G.Rounded(t, t.Height / 2))
            using (var b = new SolidBrush(G.Inset))
            using (var pen = new Pen(G.Line, k))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            float fx = t.Left + t.Width * shown / 100f;
            if (fx > t.Left + 1)
            {
                var fr = new RectangleF(t.Left, t.Top, fx - t.Left, t.Height);
                using (GraphicsPath gp = G.Rounded(new RectangleF(fr.X - 3 * k, fr.Y - 3 * k, fr.Width + 6 * k, fr.Height + 6 * k), fr.Height))
                using (var gb = new SolidBrush(G.A(45, G.Accent)))
                    g.FillPath(gb, gp);
                using (GraphicsPath p = G.Rounded(fr, fr.Height / 2))
                using (var b = new LinearGradientBrush(new RectangleF(t.Left - 1, t.Top, t.Width + 2, t.Height), G.AccentDeep, G.Accent, LinearGradientMode.Horizontal))
                    g.FillPath(b, p);
            }
            float tr = 9 * k;
            float ty = t.Top + t.Height / 2;
            if (Focused || dragging)
                using (var gb = new SolidBrush(G.A(60, G.Accent))) g.FillEllipse(gb, fx - tr * 1.8f, ty - tr * 1.8f, tr * 3.6f, tr * 3.6f);
            using (var b = new SolidBrush(G.Back)) g.FillEllipse(b, fx - tr, ty - tr, 2 * tr, 2 * tr);
            using (var pen = new Pen(G.Accent, 2.5f * k)) g.DrawEllipse(pen, fx - tr, ty - tr, 2 * tr, 2 * tr);
            using (var b = new SolidBrush(G.Accent)) g.FillEllipse(b, fx - tr * 0.35f, ty - tr * 0.35f, tr * 0.7f, tr * 0.7f);
            g.SmoothingMode = SmoothingMode.None;

            Font f = G.Body(7.5f);
            using (var tp = new Pen(G.Dim, k))
            {
                for (int i = 0; i <= 10; i++)
                {
                    float x = t.Left + t.Width * i / 10f;
                    g.DrawLine(tp, x, t.Bottom + 7 * k, x, t.Bottom + (i % 5 == 0 ? 12 : 10) * k);
                    if (i % 5 == 0)
                    {
                        string s = (i * 10).ToString();
                        Size sz = TextRenderer.MeasureText(g, s, f, Size.Empty, TextFormatFlags.NoPadding);
                        TextRenderer.DrawText(g, s, f, new Point((int)(x - sz.Width / 2f), (int)(t.Bottom + 14 * k)), G.Muted, TextFormatFlags.NoPadding);
                    }
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            dragging = true;
            Capture = true;
            SetByUser(ValueAt(e.X));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) SetByUser(ValueAt(e.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SetByUser(value + (e.Delta > 0 ? 1 : -1));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = e.Shift ? 5 : 1;
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: SetByUser(value - step); break;
                case Keys.Right: case Keys.Up: SetByUser(value + step); break;
                case Keys.PageDown: SetByUser(value - 5); break;
                case Keys.PageUp: SetByUser(value + 5); break;
                case Keys.Home: SetByUser(0); break;
                case Keys.End: SetByUser(100); break;
                default: return;
            }
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    // =====================================================================================
    //  Big number entry (typing, Enter, arrow keys)
    // =====================================================================================
    public sealed class NumberBox : Control
    {
        private readonly TextBox box;
        private int value;
        public int Min = 0, Max = 100;
        public string Suffix = "%";
        public event EventHandler ValueCommitted;

        public NumberBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = G.Panel;
            box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = G.Inset,
                ForeColor = G.Text,
                Font = G.Head(26f),
                TextAlign = HorizontalAlignment.Right,
                Text = "0"
            };
            box.KeyDown += BoxKeyDown;
            box.Leave += delegate { Commit(); };
            box.GotFocus += delegate { Invalidate(); box.SelectAll(); };
            box.LostFocus += delegate { Invalidate(); };
            Controls.Add(box);
            Size = new Size(150, 62);
        }

        public int Value
        {
            get { return value; }
            set
            {
                this.value = Util.Clamp(value, Min, Max);
                if (!box.Focused) box.Text = this.value.ToString();
            }
        }

        public void ApplyColors()
        {
            box.BackColor = G.Inset;
            Invalidate();
        }

        // The inner TextBox is positioned by OnLayout; WinForms must not scale it a second time.
        protected override bool ScaleChildren { get { return false; } }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (box == null) return;
            float k = G.K;
            int suffixW = TextRenderer.MeasureText(Suffix, G.Head(16f)).Width + (int)(10 * k);
            int pad = (int)(10 * k);
            box.Width = Math.Max(10, Width - pad - suffixW - pad / 2);
            box.Location = new Point(pad, Math.Max(0, (Height - box.Height) / 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(Parent != null ? Parent.BackColor : G.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(k, k, Width - 2.5f * k, Height - 2.5f * k);
            using (GraphicsPath p = G.Chamfer(r, 10 * k, true, false, true, false))
            {
                using (var b = new SolidBrush(G.Inset)) g.FillPath(b, p);
                bool f = box.Focused;
                if (f) using (var gp = new Pen(G.A(60, G.Accent), 5 * k)) g.DrawPath(gp, p);
                using (var pen = new Pen(f ? G.Accent : G.Line, (f ? 1.6f : 1f) * k)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = SmoothingMode.None;
            Font sf = G.Head(16f);
            Size ssz = TextRenderer.MeasureText(g, Suffix, sf, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Suffix, sf, new Point(Width - ssz.Width - (int)(12 * k), (Height - ssz.Height) / 2 + (int)(2 * k)), G.Accent, TextFormatFlags.NoPadding);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            box.Focus();
        }

        private void BoxKeyDown(object sender, KeyEventArgs e)
        {
            int step = e.Shift ? 5 : 1;
            switch (e.KeyCode)
            {
                case Keys.Enter:
                    Commit();
                    box.SelectAll();
                    break;
                case Keys.Escape:
                    box.Text = value.ToString();
                    box.SelectAll();
                    break;
                case Keys.Up:
                    Commit();
                    SetAndRaise(value + step);
                    break;
                case Keys.Down:
                    Commit();
                    SetAndRaise(value - step);
                    break;
                default:
                    return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void Commit()
        {
            int v;
            if (int.TryParse(box.Text.Replace("%", "").Trim(), out v)) SetAndRaise(v);
            else box.Text = value.ToString();
        }

        private void SetAndRaise(int v)
        {
            v = Util.Clamp(v, Min, Max);
            box.Text = v.ToString();
            box.SelectionStart = box.Text.Length;
            if (v == value) return;
            value = v;
            EventHandler h = ValueCommitted;
            if (h != null) h(this, EventArgs.Empty);
        }
    }

    // =====================================================================================
    //  [-] value [+] stepper with label
    // =====================================================================================
    public sealed class NeonStepper : PaintedControl
    {
        private readonly string label, unit;
        private readonly int min, max;
        private int value, hoverPart;
        private Rectangle minusR, plusR;
        public event EventHandler ValueChanged;

        public NeonStepper(string label, string unit, int min, int max)
        {
            this.label = label;
            this.unit = unit;
            this.min = min;
            this.max = max;
            BackColor = G.Panel;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Height = 32;
            Width = G.LogicalSpacedWidth(label, G.Head(8.5f), 2f) + 12 + 28 + 64 + 28 + 4;
        }

        public int Value
        {
            get { return value; }
            set { this.value = Util.Clamp(value, min, max); Invalidate(); }
        }

        private void Change(int d)
        {
            int nv = Util.Clamp(value + d, min, max);
            if (nv == value) return;
            value = nv;
            Invalidate();
            EventHandler h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(ParentBack);
            Font lf = G.Head(8.5f);
            int lw = G.DrawSpaced(g, label, lf, G.Muted, 0, (Height - lf.Height) / 2, 2f * k);
            int x = lw + (int)(12 * k);
            int h = Height - (int)(2 * k);
            int y = (int)k;
            minusR = new Rectangle(x, y, h, h);
            var valR = new Rectangle(x + h, y, (int)(64 * k), h);
            plusR = new Rectangle(valR.Right, y, h, h);
            using (var b = new SolidBrush(G.Inset)) g.FillRectangle(b, Rectangle.Union(minusR, plusR));
            using (var pen = new Pen(Focused ? G.Accent : G.Line)) g.DrawRectangle(pen, Rectangle.Union(minusR, plusR));
            using (var hb = new SolidBrush(G.PanelHi))
            {
                if (hoverPart == 1) g.FillRectangle(hb, Rectangle.Inflate(minusR, -1, -1));
                if (hoverPart == 2) g.FillRectangle(hb, Rectangle.Inflate(plusR, -1, -1));
            }
            Font bf = G.Head(12f);
            TextRenderer.DrawText(g, "–", bf, minusR, value > min ? G.Accent : G.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "+", bf, plusR, value < max ? G.Accent : G.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, value + " " + unit, G.Head(10.5f), valR, G.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hp = minusR.Contains(e.Location) ? 1 : (plusR.Contains(e.Location) ? 2 : 0);
            if (hp != hoverPart) { hoverPart = hp; Cursor = hp > 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverPart = 0; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int step = (ModifierKeys & Keys.Shift) != 0 ? 5 : 1;
            if (minusR.Contains(e.Location)) Change(-step);
            else if (plusR.Contains(e.Location)) Change(step);
        }

        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Change(e.Delta > 0 ? 1 : -1); }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = e.Shift ? 5 : 1;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Change(-step);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Change(step);
            else return;
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    // =====================================================================================
    //  Segmented choice with a sliding highlight
    // =====================================================================================
    public sealed class Segmented : PaintedControl, IAnimated
    {
        private readonly string label;
        private readonly string[] items;
        private int selected;
        private float hl;
        private Rectangle area;
        public event EventHandler SelectedIndexChanged;

        public Segmented(string label, string[] items, int itemWidth)
        {
            this.label = label;
            this.items = items;
            BackColor = G.Panel;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Height = 32;
            Width = (label.Length > 0 ? G.LogicalSpacedWidth(label, G.Head(8.5f), 2f) + 12 : 0) + items.Length * itemWidth + 2;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                value = Util.Clamp(value, 0, items.Length - 1);
                if (value == selected) return;
                selected = value;
                Anim.Start(this);
            }
        }

        public bool Animate(float dt)
        {
            if (!Visible) { hl = selected; return false; }
            float d = selected - hl;
            bool busy = Math.Abs(d) > 0.01f;
            hl = busy ? hl + d * Math.Min(1f, dt * 14f) : selected;
            if (!G.Minimized(this)) Invalidate();
            return busy;
        }

        private void Pick(int i)
        {
            i = Util.Clamp(i, 0, items.Length - 1);
            if (i == selected) return;
            selected = i;
            Anim.Start(this);
            EventHandler h = SelectedIndexChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(ParentBack);
            int x = 0;
            if (label.Length > 0)
            {
                Font lf = G.Head(8.5f);
                x = G.DrawSpaced(g, label, lf, G.Muted, 0, (Height - lf.Height) / 2, 2f * k) + (int)(12 * k);
            }
            area = new Rectangle(x, (int)k, Width - x - (int)(2 * k), Height - (int)(2 * k));
            using (var b = new SolidBrush(G.Inset)) g.FillRectangle(b, area);
            float sw = area.Width / (float)items.Length;
            var hr = new RectangleF(area.X + hl * sw, area.Y, sw, area.Height);
            using (var b = new SolidBrush(G.AccentDeep)) g.FillRectangle(b, hr);
            using (var b = new SolidBrush(G.Accent)) g.FillRectangle(b, hr.X, hr.Bottom - 2.5f * k, hr.Width, 2.5f * k);
            using (var pen = new Pen(Focused ? G.Accent : G.Line)) g.DrawRectangle(pen, area);
            Font f = G.Head(8.5f);
            for (int i = 0; i < items.Length; i++)
            {
                var r = new Rectangle((int)(area.X + i * sw), area.Y, (int)sw, area.Height);
                TextRenderer.DrawText(g, items[i], f, r, i == selected ? G.Accent : G.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (!area.Contains(e.Location)) return;
            Pick((int)((e.X - area.X) / (area.Width / (float)items.Length)));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode) { case Keys.Left: case Keys.Right: return true; }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Pick(selected - 1);
            else if (e.KeyCode == Keys.Right) Pick(selected + 1);
            else return;
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    // =====================================================================================
    //  Animated on/off switch, dark or light
    // =====================================================================================
    public sealed class ToggleSwitch : PaintedControl, IAnimated
    {
        private readonly bool dark;
        private bool on;
        private float pos;
        public event EventHandler CheckedChanged;

        public ToggleSwitch(bool dark, string text)
        {
            this.dark = dark;
            Text = text;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = dark ? G.Head(8.5f) : new Font("Segoe UI", 9f);
            BackColor = dark ? G.Back : Palette.Back;
            Height = 28;
            int tw = dark ? G.LogicalSpacedWidth(text, Font, 1.5f) : G.LogicalSpacedWidth(text, Font, 0f);
            Width = 38 + 10 + tw + 6;
        }

        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Anim.Start(this); }
        }

        public bool Animate(float dt)
        {
            float goal = on ? 1f : 0f;
            if (!Visible) { pos = goal; return false; }
            bool busy = Math.Abs(goal - pos) > 0.01f;
            pos = busy ? pos + (goal - pos) * Math.Min(1f, dt * 12f) : goal;
            if (!G.Minimized(this)) Invalidate();
            return busy;
        }

        private void Toggle()
        {
            if (!Enabled) return;
            on = !on;
            Anim.Start(this);
            EventHandler h = CheckedChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); Toggle(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Toggle(); e.Handled = true; }
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float tw = 38 * k, th = 20 * k;
            var tr = new RectangleF(1 * k, (Height - th) / 2f, tw, th);
            Color offC = dark ? Color.FromArgb(44, 48, 56) : Color.FromArgb(206, 212, 218);
            Color onC = dark ? G.Accent : Palette.Accent;
            if (!Enabled) { offC = dark ? G.Line : Palette.Border; onC = offC; }
            Color track = G.Lerp(offC, onC, pos);
            if (dark && pos > 0.01f && Enabled)
                using (GraphicsPath gp = G.Rounded(RectangleF.Inflate(tr, 3 * k, 3 * k), th))
                using (var gb = new SolidBrush(G.A((int)(55 * pos), G.Accent)))
                    g.FillPath(gb, gp);
            using (GraphicsPath p = G.Rounded(tr, th / 2))
            using (var b = new SolidBrush(track))
                g.FillPath(b, p);
            if (Focused)
                using (GraphicsPath p = G.Rounded(RectangleF.Inflate(tr, 1.5f * k, 1.5f * k), th))
                using (var pen = new Pen(dark ? G.Text : Palette.Text, k))
                    g.DrawPath(pen, p);
            float kd = th - 6 * k;
            float kx = tr.X + 3 * k + pos * (tw - kd - 6 * k);
            using (var b = new SolidBrush(dark ? G.Lerp(Color.FromArgb(150, 156, 166), G.Back, pos) : Color.White))
                g.FillEllipse(b, kx, tr.Y + 3 * k, kd, kd);
            g.SmoothingMode = SmoothingMode.None;
            int x = (int)(tr.Right + 10 * k);
            Color tc = !Enabled ? (dark ? G.Dim : Palette.Muted) : (dark ? G.Lerp(G.Muted, G.Text, pos) : Palette.Text);
            if (dark) G.DrawSpaced(g, Text, Font, tc, x, (Height - Font.Height) / 2, 1.5f * k);
            else TextRenderer.DrawText(g, Text, Font, new Point(x, (Height - Font.Height) / 2), tc, TextFormatFlags.NoPadding);
        }
    }

    // =====================================================================================
    //  Chamfered button
    // =====================================================================================
    public sealed class NeonButton : PaintedControl
    {
        private bool hover, down;

        public NeonButton(string text)
        {
            Text = text;
            BackColor = G.Panel;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Size = new Size(90, 30);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Focus(); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(k, k, Width - 2.5f * k, Height - 2.5f * k);
            using (GraphicsPath p = G.Chamfer(r, 7 * k, true, false, true, false))
            {
                using (var b = new SolidBrush(down ? G.AccentDeep : (hover ? G.PanelHi : G.Inset))) g.FillPath(b, p);
                using (var pen = new Pen(hover || Focused ? G.Accent : G.Line, k)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = SmoothingMode.None;
            Font f = G.Head(9f);
            int w = G.MeasureSpaced(g, Text, f, 1.5f * k);
            G.DrawSpaced(g, Text, f, hover || Focused ? G.Accent : G.Text, (Width - w) / 2, (Height - f.Height) / 2, 1.5f * k);
        }
    }

    // =====================================================================================
    //  Small stat card (label + value + colour bar)
    // =====================================================================================
    public sealed class MiniStat : PaintedControl
    {
        private readonly string label;
        private string value = "–";
        private Color color = Color.Gray;

        public MiniStat(string label)
        {
            this.label = label;
            BackColor = G.Panel;
            Size = new Size(100, 58);
        }

        public void Set(string v, Color c)
        {
            if (v == value && c == color) return;
            value = v;
            color = c;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = G.Chamfer(r, 8 * k, false, true, false, false))
            {
                using (var b = new SolidBrush(G.Inset)) g.FillPath(b, p);
                using (var pen = new Pen(G.Line)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = SmoothingMode.None;
            using (var b = new SolidBrush(color)) g.FillRectangle(b, 0, Height - 3 * k, Width * 0.45f, 3 * k);
            Font lf = G.Head(7.5f);
            G.DrawSpaced(g, label, lf, G.Muted, (int)(10 * k), (int)(7 * k), 1.5f * k);
            TextRenderer.DrawText(g, value, G.Head(14f), new Point((int)(9 * k), (int)(7 * k) + lf.Height + (int)(1 * k)), G.Text, TextFormatFlags.NoPadding);
        }
    }

    // =====================================================================================
    //  Status line, pulsing red when something needs attention
    // =====================================================================================
    public sealed class StatusLine : PaintedControl, IAnimated
    {
        private string text = "";
        private bool warn;
        private float pulse;

        public StatusLine()
        {
            BackColor = G.Back;
            Height = 24;
        }

        public void Set(string t, bool w)
        {
            if (t == text && w == warn) return;
            text = t ?? "";
            warn = w;
            if (warn) Anim.Start(this);
            Invalidate();
        }

        public bool Animate(float dt)
        {
            if (!warn || !Visible || !Anim.Allowed) { pulse = 0; Invalidate(); return false; }
            pulse += dt * 5f;
            if (!G.Minimized(this)) Invalidate();
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(G.Back);
            Color c = warn ? G.Lerp(G.Hot, G.A(255, G.Back), 0.45f - 0.45f * (float)Math.Sin(pulse)) : G.Accent;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cy = Height / 2f, d = 4f * k;
            using (var b = new SolidBrush(c))
                g.FillPolygon(b, new[] { new PointF(2 * k, cy), new PointF(2 * k + d, cy - d), new PointF(2 * k + 2 * d, cy), new PointF(2 * k + d, cy + d) });
            g.SmoothingMode = SmoothingMode.None;
            Font f = G.Body(9f);
            TextRenderer.DrawText(g, text, f, new Point((int)(18 * k), (Height - f.Height) / 2), warn ? G.Hot : G.Muted, TextFormatFlags.NoPadding);
        }
    }
}
