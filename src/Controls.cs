using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace X14FanControl
{
    /// <summary>Colours of the classic layout, bright or dark. Set before the classic layout is built.</summary>
    public static class Palette
    {
        public static bool Dark { get; private set; }
        public static Color Accent, Cpu, Gpu, Sys, Fan, Text, Muted, Border, Grid, Danger, Back;
        /// <summary>Tiles, charts, buttons, menu and status bar.</summary>
        public static Color Panel;
        /// <summary>Input fields.</summary>
        public static Color Field;
        public static Color ButtonBorder, Hover, ChartSys;

        static Palette() { SetDark(false); }

        public static void SetDark(bool dark)
        {
            Dark = dark;
            Danger = dark ? Color.FromArgb(240, 92, 92) : Color.FromArgb(201, 42, 42);
            if (dark)
            {
                Accent = Color.FromArgb(77, 157, 232);
                Cpu = Color.FromArgb(247, 131, 62);
                Gpu = Color.FromArgb(81, 196, 106);
                Sys = Color.FromArgb(160, 167, 175);
                Text = Color.FromArgb(226, 230, 235);
                Muted = Color.FromArgb(146, 154, 164);
                Border = Color.FromArgb(56, 61, 69);
                Grid = Color.FromArgb(44, 48, 55);
                Back = Color.FromArgb(22, 24, 28);
                Panel = Color.FromArgb(32, 35, 40);
                Field = Color.FromArgb(42, 46, 53);
                ButtonBorder = Color.FromArgb(72, 78, 88);
                Hover = Color.FromArgb(46, 60, 78);
                ChartSys = Color.FromArgb(168, 142, 240);
            }
            else
            {
                Accent = Color.FromArgb(25, 113, 194);
                Cpu = Color.FromArgb(232, 89, 12);
                Gpu = Color.FromArgb(47, 158, 68);
                Sys = Color.FromArgb(134, 142, 150);
                Text = Color.FromArgb(33, 37, 41);
                Muted = Color.FromArgb(108, 117, 125);
                Border = Color.FromArgb(222, 226, 230);
                Grid = Color.FromArgb(236, 238, 241);
                Back = Color.FromArgb(244, 246, 248);
                Panel = Color.White;
                Field = Color.White;
                ButtonBorder = Color.FromArgb(206, 212, 218);
                Hover = Color.FromArgb(229, 241, 251);
                ChartSys = Color.FromArgb(120, 90, 200);
            }
            Fan = Accent;
        }
    }

    /// <summary>Colours and fonts for the charts, so they work in the light and the gaming layout.</summary>
    public sealed class ChartTheme
    {
        public Color Back, PlotBack, Grid, Frame, Text, Muted, Accent, Live, Cpu, Gpu, Sys, Fan, LabelBack;
        public bool Glow;
        public bool ShowFrame = true;
        public string FontFamily = "Segoe UI";
        public string BoldFamily = "Segoe UI";
        public bool Uppercase;
        /// <summary>Short legend without the time span (the panel title shows it).</summary>
        public bool ShortLegend;

        public static ChartTheme Light()
        {
            return new ChartTheme
            {
                Back = Palette.Panel, PlotBack = Palette.Panel, Grid = Palette.Grid, Frame = Palette.Border,
                Text = Palette.Text, Muted = Palette.Muted, Accent = Palette.Accent, Live = Palette.Danger,
                Cpu = Palette.Cpu, Gpu = Palette.Gpu, Sys = Palette.ChartSys, Fan = Palette.Fan, LabelBack = Palette.Panel
            };
        }

        public static ChartTheme Dark()
        {
            return new ChartTheme
            {
                Back = G.Panel, PlotBack = G.Inset, Grid = Color.FromArgb(34, 37, 44), Frame = G.Line,
                Text = G.Text, Muted = G.Muted, Accent = G.Accent, Live = G.Hot,
                Cpu = G.CpuLine, Gpu = G.GpuLine, Sys = G.SysLine, Fan = G.Accent, LabelBack = G.PanelHi,
                Glow = true, ShowFrame = false, FontFamily = "Bahnschrift", BoldFamily = "Bahnschrift SemiBold", Uppercase = true
            };
        }
    }

    public abstract class PaintedControl : Control
    {
        protected PaintedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected void DrawFrame(Graphics g)
        {
            DrawFrame(g, Palette.Border);
        }

        protected void DrawFrame(Graphics g, Color c)
        {
            using (var p = new Pen(c)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected Color ParentBack
        {
            get { return Parent != null ? Parent.BackColor : BackColor; }
        }
    }

    /// <summary>Card with a title, a big value and a small subtitle (classic layout).</summary>
    public sealed class ValueTile : PaintedControl
    {
        private readonly string title;
        private readonly Color accent;
        private string value = "–", sub = "";
        private readonly Font titleFont = new Font("Segoe UI", 9f);
        private readonly Font valueFont = new Font("Segoe UI Semibold", 20f);
        private readonly Font subFont = new Font("Segoe UI", 8.5f);

        public ValueTile(string title, Color accent)
        {
            this.title = title;
            this.accent = accent;
            BackColor = Palette.Panel;
            Size = new Size(200, 88);
        }

        public void SetValue(string v, string s)
        {
            if (v == value && s == sub) return;
            value = v;
            sub = s;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            g.Clear(BackColor);
            using (var b = new SolidBrush(accent)) g.FillRectangle(b, 0, 0, (int)Math.Ceiling(4 * k), Height);
            int x = (int)(16 * k);
            int y = (int)(8 * k);
            TextRenderer.DrawText(g, title, titleFont, new Point(x, y), Palette.Muted, TextFormatFlags.NoPadding);
            y += titleFont.Height + (int)(1 * k);
            TextRenderer.DrawText(g, value, valueFont, new Point(x - (int)(1 * k), y), Palette.Text, TextFormatFlags.NoPadding);
            y += valueFont.Height + (int)(1 * k);
            TextRenderer.DrawText(g, sub, subFont, new Point(x, y), Palette.Muted, TextFormatFlags.NoPadding);
            DrawFrame(g);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); valueFont.Dispose(); subFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// <summary>Line chart of CPU/GPU/system temperature and fan rpm over the last 5 minutes.</summary>
    public sealed class HistoryGraph : PaintedControl
    {
        public const int Capacity = 300;
        private const float TMin = 20f, TMax = 100f, RMax = 6000f;
        private readonly float[] cpu = new float[Capacity];
        private readonly float[] gpu = new float[Capacity];
        private readonly float[] sys = new float[Capacity];
        private readonly float[] rpm = new float[Capacity];
        private int head, count;
        private ChartTheme theme;
        private Font font;

        public HistoryGraph()
        {
            Size = new Size(600, 170);
            Theme = ChartTheme.Light();
        }

        public ChartTheme Theme
        {
            get { return theme; }
            set
            {
                theme = value;
                if (font != null) font.Dispose();
                font = new Font(theme.FontFamily, 8.5f);
                BackColor = theme.Back.A == 255 ? theme.Back : theme.LabelBack;
                Invalidate();
            }
        }

        public void Add(int c, int g, int s, int r)
        {
            cpu[head] = c > 0 ? c : float.NaN;
            gpu[head] = g > 0 ? g : float.NaN;
            sys[head] = s > 0 ? s : float.NaN;
            rpm[head] = r >= 0 ? r : float.NaN;
            head = (head + 1) % Capacity;
            if (count < Capacity) count++;
            Invalidate();
        }

        /// <summary>Takes over the history of another graph (the window is rebuilt when the language changes).</summary>
        public void CopyFrom(HistoryGraph other)
        {
            if (other == null) return;
            Array.Copy(other.cpu, cpu, Capacity);
            Array.Copy(other.gpu, gpu, Capacity);
            Array.Copy(other.sys, sys, Capacity);
            Array.Copy(other.rpm, rpm, Capacity);
            head = other.head;
            count = other.count;
            Invalidate();
        }

        private float At(float[] a, int i)
        {
            return a[(head - count + i + Capacity) % Capacity];
        }

        private string T(string s) { return theme.Uppercase ? L.Up(s) : s; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = g.DpiX / 96f;
            if (theme.Back.A == 255) g.Clear(theme.Back); else Skin.Backdrop(g, this);
            int left = TextRenderer.MeasureText("100 °C", font).Width + (int)(6 * k);
            int right = TextRenderer.MeasureText("6000", font).Width + (int)(8 * k);
            int top = font.Height + (int)(14 * k);
            int bottom = (int)(10 * k);
            var plot = new Rectangle(left, top, Width - left - right, Height - top - bottom);
            if (plot.Width < 20 || plot.Height < 20) { if (theme.ShowFrame) DrawFrame(g, theme.Frame); return; }

            if (theme.PlotBack != theme.Back)
                using (var b = new SolidBrush(theme.PlotBack)) g.FillRectangle(b, plot);

            using (var gridPen = new Pen(theme.Grid))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)Math.Round(i * plot.Height / 4.0);
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                    string tl = (20 + i * 20) + " °C";
                    Size tsz = TextRenderer.MeasureText(tl, font);
                    TextRenderer.DrawText(g, tl, font, new Point(plot.Left - tsz.Width - (int)(2 * k), y - tsz.Height / 2), theme.Muted);
                    TextRenderer.DrawText(g, (i * 1500).ToString(), font, new Point(plot.Right + (int)(4 * k), y - tsz.Height / 2), theme.Fan);
                }
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawSeries(g, plot, rpm, theme.Fan, 0, RMax, true, k);
            DrawSeries(g, plot, sys, theme.Sys, TMin, TMax, false, k);
            DrawSeries(g, plot, gpu, theme.Gpu, TMin, TMax, false, k);
            DrawSeries(g, plot, cpu, theme.Cpu, TMin, TMax, false, k);
            g.SmoothingMode = SmoothingMode.None;

            int x = left;
            int ly = (int)(7 * k);
            x = Legend(g, x, ly, theme.Cpu, "CPU", k);
            x = Legend(g, x, ly, theme.Gpu, "GPU", k);
            x = Legend(g, x, ly, theme.Sys, T(L.T("System")), k);
            Legend(g, x, ly, theme.Fan, theme.Uppercase ? L.TU("Fan") : theme.ShortLegend ? L.T("Fan") : L.T("Fan (rpm, right)"), k);
            if (!theme.Uppercase && !theme.ShortLegend)
            {
                string span = L.T("last 5 minutes");
                Size ssz = TextRenderer.MeasureText(span, font);
                TextRenderer.DrawText(g, span, font, new Point(plot.Right - ssz.Width, ly), theme.Muted);
            }
            if (theme.ShowFrame) DrawFrame(g, theme.Frame);
        }

        private int Legend(Graphics g, int x, int y, Color c, string text, float k)
        {
            int sw = (int)(10 * k);
            int cy = y + font.Height / 2;
            using (var b = new SolidBrush(c)) g.FillRectangle(b, x, cy - sw / 2, sw, theme.Glow ? Math.Max(2, sw / 3) : sw);
            x += sw + (int)(5 * k);
            TextRenderer.DrawText(g, text, font, new Point(x, y), theme.Text);
            return x + TextRenderer.MeasureText(text, font).Width + (int)(14 * k);
        }

        private void DrawSeries(Graphics g, Rectangle plot, float[] a, Color c, float min, float max, bool fill, float k)
        {
            var pts = new List<PointF>();
            using (var pen = new Pen(c, (fill ? 1.4f : 2f) * k))
            using (var glow = new Pen(Color.FromArgb(50, c), 6f * k))
            using (var brush = new SolidBrush(Color.FromArgb(theme.Glow ? 40 : 28, c)))
            {
                glow.LineJoin = LineJoin.Round;
                for (int i = 0; i < count; i++)
                {
                    float v = At(a, i);
                    if (float.IsNaN(v)) { Flush(g, pts, pen, theme.Glow && !fill ? glow : null, fill ? brush : null, plot); continue; }
                    float x = plot.Left + plot.Width * (Capacity - count + i) / (float)(Capacity - 1);
                    float t = Math.Max(0f, Math.Min(1f, (v - min) / (max - min)));
                    pts.Add(new PointF(x, plot.Bottom - t * plot.Height));
                }
                Flush(g, pts, pen, theme.Glow && !fill ? glow : null, fill ? brush : null, plot);
            }
        }

        private static void Flush(Graphics g, List<PointF> pts, Pen pen, Pen glow, Brush fill, Rectangle plot)
        {
            if (pts.Count >= 2)
            {
                if (fill != null)
                {
                    var poly = new List<PointF>(pts);
                    poly.Add(new PointF(pts[pts.Count - 1].X, plot.Bottom));
                    poly.Add(new PointF(pts[0].X, plot.Bottom));
                    g.FillPolygon(fill, poly.ToArray());
                }
                PointF[] arr = pts.ToArray();
                if (glow != null) g.DrawLines(glow, arr);
                g.DrawLines(pen, arr);
            }
            pts.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && font != null) font.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Interactive fan curve: drag points with the mouse, double-click to add, right-click to remove.
    /// Keyboard: arrows move the selected point by 1 (Shift: 5), Ctrl+Left/Right selects, Del removes, Ins adds.
    /// </summary>
    public sealed class CurveEditor : PaintedControl
    {
        private List<CurvePoint> points = FanCurve.Default();
        private int selected = -1, dragging = -1;
        private float liveTemp = float.NaN;
        private int livePct = -1;
        private float k = 1f;
        private ChartTheme theme;
        private Font font, boldFont;

        public event EventHandler CurveChanged;
        public event EventHandler SelectedIndexChanged;

        public CurveEditor()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(400, 250);
            Theme = ChartTheme.Light();
        }

        public ChartTheme Theme
        {
            get { return theme; }
            set
            {
                theme = value;
                if (font != null) font.Dispose();
                if (boldFont != null) boldFont.Dispose();
                font = new Font(theme.FontFamily, 8.5f);
                boldFont = new Font(theme.BoldFamily, 9f, theme.BoldFamily == theme.FontFamily ? FontStyle.Bold : FontStyle.Regular);
                BackColor = theme.Back.A == 255 ? theme.Back : theme.LabelBack;
                Invalidate();
            }
        }

        public List<CurvePoint> Points
        {
            get { return points; }
            set
            {
                points = value;
                if (selected >= points.Count) selected = points.Count - 1;
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get { return selected; }
            set { SetSelection(value, false); }
        }

        private void SetSelection(int v, bool force)
        {
            if (v < -1 || v >= points.Count) v = -1;
            if (v == selected && !force) return;
            selected = v;
            Invalidate();
            EventHandler h = SelectedIndexChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        public void SetLive(float temp, int pct)
        {
            liveTemp = temp;
            livePct = pct;
            Invalidate();
        }

        private void OnCurveChanged()
        {
            Invalidate();
            EventHandler h = CurveChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        // ---- geometry -------------------------------------------------------

        private Rectangle Plot()
        {
            int left = TextRenderer.MeasureText("100 %", font).Width + (int)(8 * k);
            int bottom = font.Height + (int)(10 * k);
            int top = (int)(14 * k);
            int right = (int)(18 * k);
            return new Rectangle(left, top, Math.Max(1, Width - left - right), Math.Max(1, Height - top - bottom));
        }

        private static float X(Rectangle r, float t)
        {
            return r.Left + (t - FanCurve.MinTemp) / (float)(FanCurve.MaxTemp - FanCurve.MinTemp) * r.Width;
        }

        private static float Y(Rectangle r, float p)
        {
            return r.Bottom - p / 100f * r.Height;
        }

        private static int TempAt(Rectangle r, int x)
        {
            return (int)Math.Round(FanCurve.MinTemp + (x - r.Left) / (float)r.Width * (FanCurve.MaxTemp - FanCurve.MinTemp));
        }

        private static int PctAt(Rectangle r, int y)
        {
            return (int)Math.Round((r.Bottom - y) / (float)r.Height * 100f);
        }

        // ---- painting -------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            k = g.DpiX / 96f;
            if (theme.Back.A == 255) g.Clear(theme.Back); else Skin.Backdrop(g, this);
            Rectangle r = Plot();
            if (theme.PlotBack != theme.Back)
                using (var b = new SolidBrush(theme.PlotBack)) g.FillRectangle(b, r);

            using (var gridPen = new Pen(theme.Grid))
            {
                for (int t = FanCurve.MinTemp; t <= FanCurve.MaxTemp; t += 10)
                {
                    int x = (int)Math.Round(X(r, t));
                    g.DrawLine(gridPen, x, r.Top, x, r.Bottom);
                    string s = t + " °C";
                    Size sz = TextRenderer.MeasureText(s, font);
                    TextRenderer.DrawText(g, s, font, new Point(x - sz.Width / 2, r.Bottom + (int)(4 * k)), theme.Muted);
                }
                for (int p = 0; p <= 100; p += 20)
                {
                    int y = (int)Math.Round(Y(r, p));
                    g.DrawLine(gridPen, r.Left, y, r.Right, y);
                    string s = p + " %";
                    Size sz = TextRenderer.MeasureText(s, font);
                    TextRenderer.DrawText(g, s, font, new Point(r.Left - sz.Width - (int)(2 * k), y - sz.Height / 2), theme.Muted);
                }
            }
            using (var axis = new Pen(theme.Frame)) g.DrawRectangle(axis, r);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (points.Count > 0)
            {
                var line = new List<PointF>();
                line.Add(new PointF(r.Left, Y(r, points[0].Pct)));
                foreach (CurvePoint p in points) line.Add(new PointF(X(r, p.Temp), Y(r, p.Pct)));
                line.Add(new PointF(r.Right, Y(r, points[points.Count - 1].Pct)));
                var area = new List<PointF>(line);
                area.Add(new PointF(r.Right, r.Bottom));
                area.Add(new PointF(r.Left, r.Bottom));
                if (theme.Glow)
                {
                    using (var b = new LinearGradientBrush(new Rectangle(r.Left, r.Top - 1, r.Width, r.Height + 2),
                        Color.FromArgb(70, theme.Accent), Color.FromArgb(5, theme.Accent), LinearGradientMode.Vertical))
                        g.FillPolygon(b, area.ToArray());
                    using (var glow = new Pen(Color.FromArgb(60, theme.Accent), 7f * k) { LineJoin = LineJoin.Round })
                        g.DrawLines(glow, line.ToArray());
                }
                else
                {
                    using (var b = new SolidBrush(Color.FromArgb(30, theme.Accent))) g.FillPolygon(b, area.ToArray());
                }
                using (var pen = new Pen(theme.Accent, 2f * k)) g.DrawLines(pen, line.ToArray());
            }

            if (!float.IsNaN(liveTemp))
            {
                float lt = Math.Max(FanCurve.MinTemp, Math.Min(FanCurve.MaxTemp, liveTemp));
                float x = X(r, lt);
                using (var pen = new Pen(theme.Live, 1.2f * k))
                {
                    pen.DashStyle = DashStyle.Dash;
                    g.DrawLine(pen, x, r.Top, x, r.Bottom);
                }
                if (livePct >= 0)
                {
                    float y = Y(r, livePct);
                    float d = 4.5f * k;
                    if (theme.Glow)
                        using (var gb = new SolidBrush(Color.FromArgb(70, theme.Live))) g.FillEllipse(gb, x - 2 * d, y - 2 * d, 4 * d, 4 * d);
                    using (var b = new SolidBrush(theme.Live)) g.FillEllipse(b, x - d, y - d, 2 * d, 2 * d);
                }
            }

            for (int i = 0; i < points.Count; i++)
            {
                float px = X(r, points[i].Temp), py = Y(r, points[i].Pct);
                bool sel = i == selected;
                float rad = (sel ? 6.5f : 5f) * k;
                if (sel && theme.Glow)
                    using (var gb = new SolidBrush(Color.FromArgb(70, theme.Accent))) g.FillEllipse(gb, px - rad * 2, py - rad * 2, rad * 4, rad * 4);
                using (var b = new SolidBrush(sel ? theme.Accent : theme.PlotBack)) g.FillEllipse(b, px - rad, py - rad, 2 * rad, 2 * rad);
                using (var pen = new Pen(theme.Accent, 2f * k)) g.DrawEllipse(pen, px - rad, py - rad, 2 * rad, 2 * rad);
            }
            g.SmoothingMode = SmoothingMode.None;

            if (!float.IsNaN(liveTemp))
            {
                float x = X(r, Math.Max(FanCurve.MinTemp, Math.Min(FanCurve.MaxTemp, liveTemp)));
                string s = (theme.Uppercase ? L.TU("now") : L.T("now")) + " " + Math.Round(liveTemp) + " °C" + (livePct >= 0 ? " → " + livePct + " %" : "");
                Size sz = TextRenderer.MeasureText(s, font);
                int tx = (int)x + (int)(5 * k);
                if (tx + sz.Width > r.Right) tx = (int)x - sz.Width - (int)(5 * k);
                TextRenderer.DrawText(g, s, font, new Point(tx, r.Top + (int)(3 * k)), theme.Live);
            }

            if (selected >= 0 && selected < points.Count)
            {
                CurvePoint p = points[selected];
                string s = p.Temp + " °C  →  " + p.Pct + " %";
                Size sz = TextRenderer.MeasureText(s, boldFont);
                float px = X(r, p.Temp), py = Y(r, p.Pct);
                int bx = Math.Max(r.Left + (int)(4 * k), Math.Min(r.Right - sz.Width - (int)(4 * k), (int)px - sz.Width / 2));
                int by = (int)(py - 12 * k) - sz.Height;
                if (by < r.Top + (int)(2 * k)) by = (int)(py + 12 * k);
                var box = new Rectangle(bx - (int)(4 * k), by - (int)(2 * k), sz.Width + (int)(8 * k), sz.Height + (int)(4 * k));
                using (var b = new SolidBrush(Color.FromArgb(240, theme.LabelBack))) g.FillRectangle(b, box);
                using (var pen = new Pen(theme.Accent)) g.DrawRectangle(pen, box);
                TextRenderer.DrawText(g, s, boldFont, new Point(bx, by), theme.Accent);
            }

            if (theme.ShowFrame) DrawFrame(g, theme.Frame);
            if (Focused)
            {
                using (var pen = new Pen(theme.Accent)) g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
            }
        }

        // ---- editing --------------------------------------------------------

        private int HitTest(Point pt)
        {
            Rectangle r = Plot();
            float best = 10f * k;
            int idx = -1;
            for (int i = 0; i < points.Count; i++)
            {
                float dx = X(r, points[i].Temp) - pt.X, dy = Y(r, points[i].Pct) - pt.Y;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d <= best) { best = d; idx = i; }
            }
            return idx;
        }

        private void MovePoint(int i, int temp, int pct)
        {
            if (i < 0 || i >= points.Count) return;
            int lo = i > 0 ? points[i - 1].Temp + 1 : FanCurve.MinTemp;
            int hi = i < points.Count - 1 ? points[i + 1].Temp - 1 : FanCurve.MaxTemp;
            temp = Util.Clamp(temp, lo, hi);
            pct = Util.Clamp(pct, 0, 100);
            if (points[i].Temp == temp && points[i].Pct == pct) return;
            points[i].Temp = temp;
            points[i].Pct = pct;
            OnCurveChanged();
        }

        private void AddAt(int temp, int pct)
        {
            if (points.Count >= FanCurve.MaxPoints) return;
            temp = Util.Clamp(temp, FanCurve.MinTemp, FanCurve.MaxTemp);
            pct = Util.Clamp(pct, 0, 100);
            foreach (CurvePoint p in points) if (p.Temp == temp) return;
            int idx = 0;
            while (idx < points.Count && points[idx].Temp < temp) idx++;
            points.Insert(idx, new CurvePoint(temp, pct));
            SetSelection(idx, true);
            OnCurveChanged();
        }

        /// <summary>Adds a point in the middle of the largest gap.</summary>
        public void AddPoint()
        {
            if (points.Count >= FanCurve.MaxPoints || points.Count == 0) return;
            int bestGap = 0, at = -1;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                int gap = points[i + 1].Temp - points[i].Temp;
                if (gap > bestGap) { bestGap = gap; at = i; }
            }
            int lastGap = FanCurve.MaxTemp - points[points.Count - 1].Temp;
            int t;
            if (lastGap > bestGap) t = points[points.Count - 1].Temp + lastGap / 2;
            else if (bestGap >= 2) t = points[at].Temp + bestGap / 2;
            else return;
            AddAt(t, (int)Math.Round(FanCurve.Evaluate(points, t)));
        }

        public void RemoveSelected()
        {
            if (selected >= 0) RemoveAt(selected);
        }

        private void RemoveAt(int i)
        {
            if (points.Count <= FanCurve.MinPoints || i < 0 || i >= points.Count) return;
            points.RemoveAt(i);
            SetSelection(Math.Min(i, points.Count - 1), true);
            OnCurveChanged();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int hit = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && hit >= 0)
            {
                SetSelection(hit, false);
                dragging = hit;
                Capture = true;
            }
            else if (e.Button == MouseButtons.Right && hit >= 0)
            {
                RemoveAt(hit);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left || HitTest(e.Location) >= 0) return;
            Rectangle r = Plot();
            AddAt(TempAt(r, e.X), PctAt(r, e.Y));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging >= 0)
            {
                Rectangle r = Plot();
                MovePoint(dragging, TempAt(r, e.X), PctAt(r, e.Y));
            }
            else
            {
                Cursor = HitTest(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = -1;
            Capture = false;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (points.Count == 0) return;
            if (selected < 0) SetSelection(0, false);
            int step = e.Shift ? 5 : 1;
            CurvePoint p = points[selected];
            switch (e.KeyCode)
            {
                case Keys.Left:
                    if (e.Control) SetSelection(Math.Max(0, selected - 1), false);
                    else MovePoint(selected, p.Temp - step, p.Pct);
                    break;
                case Keys.Right:
                    if (e.Control) SetSelection(Math.Min(points.Count - 1, selected + 1), false);
                    else MovePoint(selected, p.Temp + step, p.Pct);
                    break;
                case Keys.Up: MovePoint(selected, p.Temp, p.Pct + step); break;
                case Keys.Down: MovePoint(selected, p.Temp, p.Pct - step); break;
                case Keys.Delete: RemoveSelected(); break;
                case Keys.Insert:
                case Keys.Add:
                case Keys.Oemplus:
                    AddPoint();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (font != null) font.Dispose();
                if (boldFont != null) boldFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
