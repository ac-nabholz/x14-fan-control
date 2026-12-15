using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace X14FanControl
{
    /// <summary>A container that paints a picture behind its children (they draw the matching piece themselves).</summary>
    public interface IBackdrop
    {
        void PaintBackdrop(Graphics g, Control c, Rectangle clip);
    }

    // =====================================================================================
    //  Forest skin: colours, fonts, embedded pictures and drawing helpers
    // =====================================================================================
    public static class Skin
    {
        public static readonly Color Text = Color.FromArgb(241, 227, 189);
        public static readonly Color Muted = Color.FromArgb(198, 174, 128);
        public static readonly Color Gold = Color.FromArgb(255, 214, 135);
        public static readonly Color Amber = Color.FromArgb(255, 178, 70);
        public static readonly Color Green = Color.FromArgb(140, 238, 150);
        public static readonly Color Leaf = Color.FromArgb(120, 205, 98);
        public static readonly Color Hot = Color.FromArgb(255, 96, 66);
        public static readonly Color Wood = Color.FromArgb(107, 74, 40);
        public static readonly Color WoodDark = Color.FromArgb(46, 30, 15);
        public static readonly Color Bar = Color.FromArgb(38, 24, 12);
        public static readonly Color Drop = Color.FromArgb(30, 20, 10);
        public static readonly Color DropHover = Color.FromArgb(74, 50, 24);
        public static readonly Color Inset = Color.FromArgb(9, 22, 13);
        public static readonly Color InsetHi = Color.FromArgb(22, 42, 26);
        public static readonly Color Fill = Color.FromArgb(218, 5, 15, 9);
        public static readonly Color Sys = Color.FromArgb(196, 168, 255);
        public static readonly Color FanLine = Color.FromArgb(120, 200, 225);
        public static readonly Color Shadow = Color.FromArgb(8, 5, 2);

        public const string Family = "Palatino Linotype";

        public static Font Serif(float size) { return G.F(Family, size); }
        public static Font SerifBold(float size) { return G.F(Family, size, FontStyle.Bold); }

        /// <summary>Accent of a temperature gauge: its own colour while cool, turning red when hot.</summary>
        public static Color TempColor(Color cool, float t)
        {
            if (float.IsNaN(t) || t < 75) return cool;
            return G.Lerp(cool, Hot, (t - 75) / 15f);
        }

        public static ChartTheme Chart()
        {
            return new ChartTheme
            {
                Back = Color.Transparent, PlotBack = Color.FromArgb(150, 3, 10, 6), Grid = Color.FromArgb(34, 60, 38),
                Frame = Color.FromArgb(80, 62, 36), Text = Text, Muted = Muted, Accent = Leaf, Live = Amber,
                Cpu = Amber, Gpu = Green, Sys = Sys, Fan = FanLine, LabelBack = Color.FromArgb(30, 20, 10),
                Glow = true, ShowFrame = false, FontFamily = Family, BoldFamily = Family, Uppercase = false, ShortLegend = true
            };
        }

        // ---- pictures (embedded as resources "skin.<file>") ---------------------------------

        private static readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();

        public static Bitmap Image(string name)
        {
            Bitmap b;
            if (images.TryGetValue(name, out b)) return b;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("skin." + name))
            {
                if (s == null) throw new FileNotFoundException("Missing resource skin." + name);
                using (var raw = new Bitmap(s))
                {
                    b = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(b)) g.DrawImage(raw, 0, 0, raw.Width, raw.Height);
                }
            }
            images[name] = b;
            return b;
        }

        /// <summary>High-quality scaled copy (premultiplied, the format GDI+ draws fastest).</summary>
        public static Bitmap Scaled(Bitmap src, int w, int h)
        {
            var b = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (var ia = new ImageAttributes())
            {
                Quality(g);
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(src, new Rectangle(0, 0, b.Width, b.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            return b;
        }

        public static void Quality(Graphics g)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // normal blending: gamma-corrected blending turns soft glows into hard-edged discs on dark ground
            g.CompositingQuality = CompositingQuality.AssumeLinear;
        }

        /// <summary>Draws a picture frame stretched to any size: corners keep their shape, edges stretch.</summary>
        public static void NineSlice(Graphics g, Bitmap img, Rectangle d, int sl, int st, int sr, int sb, int dl, int dt, int dr, int db)
        {
            int[] sx = { 0, sl, img.Width - sr, img.Width };
            int[] sy = { 0, st, img.Height - sb, img.Height };
            int[] dx = { d.Left, d.Left + dl, d.Right - dr, d.Right };
            int[] dy = { d.Top, d.Top + dt, d.Bottom - db, d.Bottom };
            using (var ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                for (int j = 0; j < 3; j++)
                    for (int i = 0; i < 3; i++)
                    {
                        if (i == 1 && j == 1) continue;   // the middle of the frame is empty
                        var dst = Rectangle.FromLTRB(dx[i], dy[j], dx[i + 1], dy[j + 1]);
                        if (dst.Width <= 0 || dst.Height <= 0) continue;
                        g.DrawImage(img, dst, sx[i], sy[j], sx[i + 1] - sx[i], sy[j + 1] - sy[j], GraphicsUnit.Pixel, ia);
                    }
            }
        }

        /// <summary>Soft round light (lanterns, knob, selected point).</summary>
        public static void RadialGlow(Graphics g, float cx, float cy, float r, Color c, int alpha)
        {
            if (r < 1) return;
            // stacked discs: bright in the middle, fading out softly (a path gradient leaves a hard edge)
            int steps = Math.Max(4, Math.Min(32, (int)(r / 3)));
            int a = Math.Max(1, (int)Math.Round(alpha / (double)steps));
            using (var b = new SolidBrush(Color.FromArgb(a, c)))
            {
                for (int i = steps; i >= 1; i--)
                {
                    float t = i / (float)steps;
                    float ri = r * (float)Math.Sqrt(t) * t;
                    g.FillEllipse(b, cx - ri, cy - ri, 2 * ri, 2 * ri);
                }
            }
        }

        /// <summary>Soft light around a rectangle (selected wooden button).</summary>
        public static void Glow(Graphics g, RectangleF r, float spread, Color c, int alpha)
        {
            const int steps = 7;
            for (int i = steps; i >= 1; i--)
            {
                float e = spread * i / steps;
                using (GraphicsPath p = G.Rounded(RectangleF.Inflate(r, e, e), 6 * G.K + e))
                using (var b = new SolidBrush(Color.FromArgb(alpha / steps, c)))
                    g.FillPath(b, p);
            }
        }

        /// <summary>Text with a dark shadow so it stays readable on the picture.</summary>
        public static void Text2(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            int o = Math.Max(1, (int)Math.Round(G.K));
            Rectangle sr = r;
            sr.Offset(o, o);
            TextRenderer.DrawText(g, s, f, sr, Shadow, flags);
            TextRenderer.DrawText(g, s, f, r, c, flags);
        }

        /// <summary>Letter-spaced caption, centred in r, with shadow.</summary>
        public static void Caption(Graphics g, string s, Font f, Rectangle r, Color c, float spacing96)
        {
            float sp = spacing96 * G.K;
            int w = G.MeasureSpaced(g, s, f, sp);
            int x = r.Left + (r.Width - w) / 2, y = r.Top + (r.Height - f.Height) / 2;
            int o = Math.Max(1, (int)Math.Round(G.K));
            G.DrawSpaced(g, s, f, Shadow, x + o, y + o, sp);
            G.DrawSpaced(g, s, f, c, x, y, sp);
        }

        /// <summary>Paints the part of the picture that lies behind control c (or its back colour without a picture).</summary>
        public static void Backdrop(Graphics g, Control c)
        {
            Rectangle clip = Rectangle.Intersect(Rectangle.Ceiling(g.ClipBounds), c.ClientRectangle);
            for (Control p = c.Parent; p != null; p = p.Parent)
            {
                var b = p as IBackdrop;
                if (b != null) { b.PaintBackdrop(g, c, clip); return; }
            }
            g.Clear(c.BackColor);
        }
    }

    // =====================================================================================
    //  The forest layout
    // =====================================================================================
    public sealed class ForestView : Panel, IBackdrop, IAnimated
    {
        private const int Flies = 10;
        private const float FlyStep = 0.12f;   // fireflies move about 8 times per second: slow, and cheap
        private float flyTime;

        private readonly IFanHost host;
        private bool syncing;
        private Bitmap cache;

        private ForestGauge gCpu, gGpu;
        private ForestFan gFan;
        private HistoryGraph graph;
        private ForestButton[] modes;
        private CurveEditor editor;
        private CurveTable table;
        private ForestButton bAdd, bDel, bStd;
        private ForestChoice chSource, chProfile;
        private ForestStatus profileHint;
        private ForestStepper stHyst, stFail;
        private ForestNumber num;
        private ForestSlider slider;
        private ForestButton[] presets;
        private ForestStatus status, hint;

        private Rectangle rTitle, rLanternL, rLanternR, rMon, rModes, rCurve, rManual, rStatus;
        private readonly Rectangle[] rGauge = new Rectangle[3];

        private sealed class Fly
        {
            public float X, Y, Heading, Speed, Phase, Blink, Size;
            public Rectangle Drawn;
        }

        private readonly Fly[] flies = new Fly[Flies];

        public ForestView(IFanHost host)
        {
            this.host = host;
            BackColor = Skin.Inset;
            DoubleBuffered = true;
            var rnd = new Random(14);
            for (int i = 0; i < Flies; i++)
            {
                flies[i] = new Fly
                {
                    X = 0.03f + (float)rnd.NextDouble() * 0.94f,
                    Y = 0.14f + (float)rnd.NextDouble() * 0.84f,
                    Heading = (float)(rnd.NextDouble() * Math.PI * 2),
                    Speed = 0.006f + (float)rnd.NextDouble() * 0.010f,
                    Phase = (float)(rnd.NextDouble() * Math.PI * 2),
                    Blink = 1.2f + (float)rnd.NextDouble() * 1.6f,
                    Size = 0.8f + (float)rnd.NextDouble() * 0.6f
                };
            }
            Build();
        }

        public HistoryGraph Graph { get { return graph; } }

        private void Build()
        {
            gCpu = new ForestGauge("CPU", Skin.Amber);
            gGpu = new ForestGauge("GPU", Skin.Green);
            gFan = new ForestFan(L.TU("Fan"));
            graph = new HistoryGraph { Theme = Skin.Chart() };

            var defs = new[]
            {
                new { M = ControlMode.Auto, T = L.T("Auto"), H = L.T("Laptop controls itself") },
                new { M = ControlMode.Max, T = L.T("Maximum"), H = L.T("Full cooling power") },
                new { M = ControlMode.Manual, T = L.T("Manual"), H = L.T("Fixed speed") },
                new { M = ControlMode.Curve, T = L.T("Curve"), H = L.T("By temperature") }
            };
            modes = new ForestButton[defs.Length];
            var tips = new ToolTip();
            for (int i = 0; i < defs.Length; i++)
            {
                var b = new ForestButton(defs[i].T, false);
                ControlMode m = defs[i].M;
                b.Click += delegate { host.SetMode(m); };
                tips.SetToolTip(b, defs[i].H);
                modes[i] = b;
            }

            editor = new CurveEditor { Theme = Skin.Chart() };
            editor.CurveChanged += delegate { if (!syncing) host.CurveEdited(); };
            editor.SelectedIndexChanged += delegate { if (!syncing) table.SelectedIndex = editor.SelectedIndex; };
            table = new CurveTable(true);
            table.ApplyForest();
            table.CurveChanged += delegate { editor.SelectedIndex = table.SelectedIndex; host.CurveEdited(); };
            table.SelectedIndexChanged += delegate { if (!syncing) editor.SelectedIndex = table.SelectedIndex; };
            table.ValidationError += msg => host.ShowValidationError(msg);
            bAdd = new ForestButton("+", true);
            bDel = new ForestButton("–", true);
            bStd = new ForestButton(L.T("Default"), true);
            bAdd.Click += delegate { editor.AddPoint(); };
            bDel.Click += delegate { editor.RemoveSelected(); };
            bStd.Click += delegate { host.ResetCurve(); };

            chProfile = new ForestChoice(L.T("Curve profile"), new[] { "1", "2", "3", "4" });
            chProfile.SelectedIndexChanged += delegate { if (!syncing) host.SetProfile(chProfile.SelectedIndex); };
            profileHint = new ForestStatus { Hint = true, OneLine = true };
            profileHint.Set(L.T("Choosing a profile switches to the fan curve."), false);
            chSource = new ForestChoice(L.T("Curve follows"), new[] { L.T("Hottest"), "CPU", "GPU" });
            chSource.SelectedIndexChanged += delegate
            {
                if (syncing) return;
                host.Settings.Source = (CurveSource)chSource.SelectedIndex;
                host.OptionsChanged();
            };
            stHyst = new ForestStepper(L.T("Hysteresis"), "°C", 0, 10);
            stHyst.ValueChanged += delegate
            {
                if (syncing) return;
                host.Settings.Hysteresis = stHyst.Value;
                host.OptionsChanged();
            };

            num = new ForestNumber();
            num.ValueCommitted += delegate { if (!syncing) host.SetManual(num.Value); };
            slider = new ForestSlider();
            slider.ValueChanged += delegate { if (!syncing) host.SetManual(slider.Value); };
            int[] pv = { 20, 40, 60, 80, 100 };
            presets = new ForestButton[pv.Length];
            for (int i = 0; i < pv.Length; i++)
            {
                int val = pv[i];
                presets[i] = new ForestButton(val + " %", true);
                presets[i].Click += delegate { host.SetManual(val); };
            }

            stFail = new ForestStepper(L.T("Emergency maximum from"), "°C", 70, 100);
            stFail.ValueChanged += delegate
            {
                if (syncing) return;
                host.Settings.FailsafeTemp = stFail.Value;
                host.OptionsChanged();
            };
            status = new ForestStatus();
            hint = new ForestStatus { Hint = true };
            hint.Set(L.T("Slider: ← / → = ±1 %,  PgUp / PgDn = ±5 %.\nAny change here switches to MANUAL."), false);

            var all = new List<Control> { gCpu, gGpu, gFan, graph, editor, table, bAdd, bDel, bStd, chSource, chProfile, profileHint, stHyst, num, slider, stFail, status, hint };
            all.AddRange(modes);
            all.AddRange(presets);
            Controls.AddRange(all.ToArray());
        }

        // ===================================================================== layout

        private static Rectangle Inner(Rectangle frame)
        {
            float k = G.K;
            return Rectangle.FromLTRB(frame.Left + (int)(30 * k), frame.Top + (int)(36 * k), frame.Right - (int)(30 * k), frame.Bottom - (int)(30 * k));
        }

        private void ComputeRects()
        {
            float k = G.K;
            int W = ClientSize.Width, H = ClientSize.Height;
            int m = (int)(16 * k);
            int cx = W / 2;
            rTitle = new Rectangle(cx - (int)(200 * k), (int)(4 * k), (int)(400 * k), (int)(82 * k));
            int lw = (int)(54 * k), lh = (int)(75 * k);
            rLanternL = new Rectangle(rTitle.Left - (int)(64 * k) - lw, (int)(14 * k), lw, lh);
            rLanternR = new Rectangle(rTitle.Right + (int)(64 * k), (int)(14 * k), lw, lh);

            int y1 = (int)(90 * k);
            int gw = (int)(206 * k), gh = (int)(236 * k), gap = (int)(6 * k);
            for (int i = 0; i < 3; i++) rGauge[i] = new Rectangle(m + i * (gw + gap), y1, gw, gh);
            rMon = Rectangle.FromLTRB(rGauge[2].Right + (int)(10 * k), y1 + (int)(14 * k), W - m, y1 + gh - (int)(4 * k));

            rModes = new Rectangle(m, y1 + gh + (int)(4 * k), W - 2 * m, (int)(58 * k));
            int y3 = rModes.Bottom + (int)(18 * k);
            int yStatus = H - (int)(34 * k);
            int manW = (int)(330 * k);
            rManual = Rectangle.FromLTRB(W - m - manW, y3, W - m, yStatus - (int)(6 * k));
            rCurve = Rectangle.FromLTRB(m, y3, rManual.Left - (int)(12 * k), rManual.Bottom);
            rStatus = Rectangle.FromLTRB(m + (int)(10 * k), yStatus, W - m, H - (int)(4 * k));
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (gCpu == null || ClientSize.Width < 10 || ClientSize.Height < 10) return;
            float k = G.K;
            ComputeRects();
            gCpu.Bounds = rGauge[0];
            gGpu.Bounds = rGauge[1];
            gFan.Bounds = rGauge[2];
            graph.Bounds = Inner(rMon);

            int bgap = (int)(18 * k);
            int bw = (rModes.Width - 3 * bgap) / 4;
            for (int i = 0; i < modes.Length; i++)
                modes[i].Bounds = new Rectangle(rModes.Left + i * (bw + bgap), rModes.Top, bw, rModes.Height);

            // fan curve
            Rectangle c = Inner(rCurve);
            int barH = (int)(30 * k);
            var bar = new Rectangle(c.Left, c.Bottom - barH, c.Width, barH);
            int rightW = (int)(150 * k);
            var right = Rectangle.FromLTRB(c.Right - rightW, c.Top, c.Right, bar.Top - (int)(8 * k));
            var prof = Rectangle.FromLTRB(c.Left, c.Top, right.Left - (int)(10 * k), c.Top + (int)(30 * k));
            chProfile.Bounds = new Rectangle(prof.Left, prof.Top, Math.Min(chProfile.IdealWidth, prof.Width), prof.Height);
            profileHint.Bounds = Rectangle.FromLTRB(Math.Min(chProfile.Right + (int)(14 * k), prof.Right), prof.Top, prof.Right, prof.Bottom);
            editor.Bounds = Rectangle.FromLTRB(c.Left, prof.Bottom + (int)(6 * k), right.Left - (int)(10 * k), bar.Top - (int)(6 * k));
            int btnH = (int)(28 * k), small = (int)(36 * k), sg = (int)(4 * k);
            int by = right.Bottom - btnH;
            bAdd.Bounds = new Rectangle(right.Left, by, small, btnH);
            bDel.Bounds = new Rectangle(right.Left + small + sg, by, small, btnH);
            bStd.Bounds = Rectangle.FromLTRB(right.Left + 2 * (small + sg), by, right.Right, by + btnH);
            table.Bounds = Rectangle.FromLTRB(right.Left, right.Top, right.Right, by - (int)(6 * k));
            chSource.Bounds = new Rectangle(bar.Left, bar.Top, Math.Min(chSource.IdealWidth, bar.Width / 2), bar.Height);
            int hw = Math.Min(stHyst.IdealWidth, bar.Width / 2);
            stHyst.Bounds = new Rectangle(bar.Right - hw, bar.Top, hw, bar.Height);

            // manual
            Rectangle mc = Inner(rManual);
            int nw = (int)(170 * k);
            num.Bounds = new Rectangle(mc.Left + (mc.Width - nw) / 2, mc.Top, nw, (int)(52 * k));
            slider.Bounds = new Rectangle(mc.Left - (int)(6 * k), num.Bottom + (int)(6 * k), mc.Width + (int)(12 * k), (int)(44 * k));
            int pg = (int)(5 * k);
            int pw = (mc.Width - 4 * pg) / 5;
            int py = Math.Min(slider.Bottom + (int)(8 * k), mc.Bottom - btnH);
            for (int i = 0; i < presets.Length; i++)
                presets[i].Bounds = new Rectangle(mc.Left + i * (pw + pg), py, pw, btnH);
            hint.Bounds = Rectangle.FromLTRB(mc.Left, py + btnH + (int)(12 * k), mc.Right, Math.Max(py + btnH + (int)(12 * k), mc.Bottom));

            int fw = Math.Min(stFail.IdealWidth, rStatus.Width / 2);
            stFail.Bounds = new Rectangle(rStatus.Right - fw, rStatus.Top + (rStatus.Height - (int)(28 * k)) / 2, fw, (int)(28 * k));
            status.Bounds = Rectangle.FromLTRB(rStatus.Left, rStatus.Top, stFail.Left - (int)(16 * k), rStatus.Bottom);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref cache);
            Invalidate(true);
        }

        // ===================================================================== picture

        private void EnsureCache()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (cache != null && cache.Width == W && cache.Height == H) return;
            G.Drop(ref cache);
            if (W < 1 || H < 1) return;
            ComputeRects();
            float k = G.K;
            Bitmap rgb = G.Layer(W, H, false);
            using (Graphics g = Graphics.FromImage(rgb))
            {
                Skin.Quality(g);

                // forest picture, filling the window
                Bitmap bg = Skin.Image("bg.jpg");
                float s = Math.Max(W / (float)bg.Width, H / (float)bg.Height);
                int dw = (int)Math.Ceiling(bg.Width * s), dh = (int)Math.Ceiling(bg.Height * s);
                using (var ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(bg, new Rectangle((W - dw) / 2, (H - dh) / 2, dw, dh), 0, 0, bg.Width, bg.Height, GraphicsUnit.Pixel, ia);
                }

                // darker towards the edges, so the panels stand out
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(-W * 0.25f, -H * 0.2f, W * 1.5f, H * 1.5f);
                    using (var b = new PathGradientBrush(p))
                    {
                        b.CenterPoint = new PointF(W / 2f, H * 0.5f);
                        b.CenterColor = Color.FromArgb(70, 2, 8, 4);
                        b.SurroundColors = new[] { Color.FromArgb(215, 2, 7, 3) };
                        g.FillRectangle(b, 0, 0, W, H);
                    }
                }

                // ivy along the top edge
                Bitmap ivy = Skin.Image("garland.png");
                int iw = (int)(330 * k), ih = ivy.Height * iw / ivy.Width;
                g.DrawImage(ivy, new Rectangle(-(int)(14 * k), -(int)(10 * k), iw, ih));
                GraphicsState st = g.Save();
                g.TranslateTransform(W, 0);
                g.ScaleTransform(-1, 1);
                g.DrawImage(ivy, new Rectangle(-(int)(14 * k), -(int)(10 * k), iw, ih));
                g.Restore(st);

                // lanterns
                Bitmap lantern = Skin.Image("lantern.png");
                foreach (Rectangle r in new[] { rLanternL, rLanternR })
                {
                    Skin.RadialGlow(g, r.Left + r.Width / 2f, r.Top + r.Height * 0.64f, 64 * k, Color.FromArgb(255, 160, 60), 120);
                    g.DrawImage(lantern, r);
                }

                // title sign
                g.DrawImage(Skin.Image("plank.png"), rTitle);
                Skin.Text2(g, "X14 Fan Control", Skin.Serif(21f), new Rectangle(rTitle.Left, rTitle.Top + (int)(6 * k), rTitle.Width, rTitle.Height),
                           Skin.Gold, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                // bark frames
                Frame(g, rMon, L.TU("Monitoring") + " · " + L.T("Last 5 min"));
                Frame(g, rCurve, L.TU("Fan curve"));
                Frame(g, rManual, L.TU("Manual"));

                // glowing mushrooms in two corners
                Bitmap mush = Skin.Image("mushrooms.png");
                int mw = (int)(64 * k), mh = mush.Height * mw / mush.Width;
                Skin.RadialGlow(g, rCurve.Right - (int)(14 * k), rCurve.Bottom - (int)(22 * k), 34 * k, Color.FromArgb(255, 150, 60), 70);
                g.DrawImage(mush, new Rectangle(rCurve.Right - mw + (int)(10 * k), rCurve.Bottom - mh + (int)(6 * k), mw, mh));
                st = g.Save();
                g.TranslateTransform(rMon.Right + (int)(4 * k), 0);
                g.ScaleTransform(-1, 1);
                Skin.RadialGlow(g, (int)(20 * k), rMon.Bottom - (int)(22 * k), 30 * k, Color.FromArgb(255, 150, 60), 60);
                g.DrawImage(mush, new Rectangle(0, rMon.Bottom - mh + (int)(4 * k), (int)(54 * k), mush.Height * (int)(54 * k) / mush.Width));
                g.Restore(st);

                // a strip of dark wood behind the status line
                using (var b = new LinearGradientBrush(rStatus, Color.FromArgb(0, 30, 20, 10), Color.FromArgb(200, 30, 20, 10), LinearGradientMode.Horizontal))
                {
                    var blend = new ColorBlend
                    {
                        Positions = new[] { 0f, 0.08f, 0.92f, 1f },
                        Colors = new[] { Color.FromArgb(0, 30, 20, 10), Color.FromArgb(200, 30, 20, 10), Color.FromArgb(200, 30, 20, 10), Color.FromArgb(0, 30, 20, 10) }
                    };
                    b.InterpolationColors = blend;
                    g.FillRectangle(b, Rectangle.Inflate(rStatus, (int)(10 * k), 0));
                }
            }
            cache = G.Finish(rgb);
            if (gFan != null) gFan.BackdropChanged();
        }

        private static void Frame(Graphics g, Rectangle r, string title)
        {
            float k = G.K;
            using (GraphicsPath p = G.Rounded(Rectangle.Inflate(r, -(int)(14 * k), -(int)(14 * k)), 6 * k))
            using (var b = new SolidBrush(Skin.Fill))
                g.FillPath(b, p);
            Bitmap img = Skin.Image("frame.png");
            Skin.NineSlice(g, img, r, 80, 105, 80, 89, (int)(26 * k), (int)(32 * k), (int)(26 * k), (int)(28 * k));

            // name plate on the top edge
            Font f = Skin.Serif(9.5f);
            float sp = 2.5f * k;
            int tw = G.MeasureSpaced(g, title, f, sp);
            var plate = new Rectangle(r.Left + (r.Width - tw) / 2 - (int)(12 * k), r.Top + (int)(4 * k), tw + (int)(24 * k), f.Height + (int)(6 * k));
            using (GraphicsPath p = G.Rounded(plate, 3 * k))
            {
                using (var b = new SolidBrush(Color.FromArgb(235, 22, 14, 6))) g.FillPath(b, p);
                using (var pen = new Pen(Skin.Wood, Math.Max(1f, k))) g.DrawPath(pen, p);
            }
            G.DrawSpaced(g, title, f, Skin.Gold, plate.Left + (int)(12 * k), plate.Top + (int)(3 * k), sp);
        }

        public void PaintBackdrop(Graphics g, Control c, Rectangle clip)
        {
            EnsureCache();
            if (cache == null) { g.Clear(Skin.Inset); return; }
            int x = 0, y = 0;
            for (Control p = c; p != null && p != this; p = p.Parent) { x += p.Left; y += p.Top; }
            G.Blit(g, cache, clip, -x, -y, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            EnsureCache();
            if (cache == null) { e.Graphics.Clear(Skin.Inset); return; }
            G.Blit(e.Graphics, cache, e.ClipRectangle, 0, 0, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Fly f in flies)
            {
                Rectangle r = FlyRect(f);
                if (!r.IntersectsWith(e.ClipRectangle)) continue;
                float b = 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(f.Phase));
                float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f, k = G.K * f.Size;
                Skin.RadialGlow(g, cx, cy, 9 * k, Color.FromArgb(190, 255, 120), (int)(120 * b));
                using (var br = new SolidBrush(Color.FromArgb((int)(235 * b), 236, 255, 170)))
                    g.FillEllipse(br, cx - 1.8f * k, cy - 1.8f * k, 3.6f * k, 3.6f * k);
            }
            g.SmoothingMode = SmoothingMode.None;
        }

        private Rectangle FlyRect(Fly f)
        {
            int r = (int)Math.Ceiling(10 * G.K * f.Size);
            int x = (int)(f.X * ClientSize.Width), y = (int)(f.Y * ClientSize.Height);
            return new Rectangle(x - r, y - r, 2 * r, 2 * r);
        }

        // ===================================================================== fireflies

        public bool Animate(float dt)
        {
            if (dt >= Anim.SnapDt || !Visible || G.Minimized(this)) return false;
            flyTime += dt;
            if (flyTime < FlyStep) return true;
            dt = flyTime;
            flyTime = 0;
            foreach (Fly f in flies)
            {
                f.Phase += dt * f.Blink * 2f;
                f.Heading += (float)Math.Sin(f.Phase * 0.37f) * dt * 1.2f;
                f.X += (float)Math.Cos(f.Heading) * f.Speed * dt;
                f.Y += (float)Math.Sin(f.Heading) * f.Speed * dt * 1.4f;
                if (f.X < 0.02f || f.X > 0.98f) { f.Heading = (float)Math.PI - f.Heading; f.X = Math.Max(0.02f, Math.Min(0.98f, f.X)); }
                if (f.Y < 0.13f || f.Y > 0.985f) { f.Heading = -f.Heading; f.Y = Math.Max(0.13f, Math.Min(0.985f, f.Y)); }
                Rectangle now = FlyRect(f);
                // paint each firefly's small area right away: one invalidation for all of them would
                // repaint the bounding box of all fireflies, which is nearly the whole window
                Invalidate(f.Drawn.IsEmpty ? now : Rectangle.Union(f.Drawn, now), false);
                Update();
                f.Drawn = now;
            }
            return true;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Anim.Start(this);
        }

        // ===================================================================== host -> view

        public void SyncFromSettings()
        {
            AppSettings s = host.Settings;
            syncing = true;
            try
            {
                ControlMode[] order = { ControlMode.Auto, ControlMode.Max, ControlMode.Manual, ControlMode.Curve };
                for (int i = 0; i < modes.Length; i++) modes[i].Selected = order[i] == s.Mode;
                num.Value = s.ManualPct;
                slider.Value = s.ManualPct;
                if (editor.Points != s.Curve) editor.Points = s.Curve; else editor.Invalidate();
                if (table.Points != s.Curve) table.Points = s.Curve; else table.RefreshFromPoints();
                chSource.SelectedIndex = (int)s.Source;
                chProfile.SelectedIndex = s.Profile;
                stHyst.Value = s.Hysteresis;
                stFail.Value = s.FailsafeTemp;
            }
            finally { syncing = false; }
        }

        public void RefreshCurve()
        {
            syncing = true;
            try
            {
                AppSettings s = host.Settings;
                if (editor.Points != s.Curve) editor.Points = s.Curve; else editor.Invalidate();
                if (table.Points != s.Curve) table.Points = s.Curve; else table.RefreshFromPoints();
                if (editor.SelectedIndex >= 0) table.SelectedIndex = editor.SelectedIndex;
            }
            finally { syncing = false; }
        }

        public void ShowSnapshot(Snapshot s, float curveInput)
        {
            if (s.Error != null) return;
            gCpu.SetValue(s.CpuTemp, L.T("Processor"), Fmt.Watts(s.CpuWatts));
            if (s.GpuTemp > 0) gGpu.SetValue(s.GpuTemp, L.T("active"), Fmt.WattsOf(s.GpuWatts, s.GpuLimitWatts, " / "));
            else gGpu.SetValue(float.NaN, L.T("Asleep (power saving)"), null);
            gFan.SetValue(s.Rpm, FanText(s));
            graph.Add(s.CpuTemp, s.GpuTemp, s.SysTemp, s.Rpm);
            editor.SetLive(curveInput, s.Mode == ControlMode.Curve && !s.Failsafe ? s.TargetPct : -1);
            if (Visible) Anim.Start(this);
        }

        public void SetStatus(string text, bool warn)
        {
            status.Set(text, warn);
        }

        private static string FanText(Snapshot s)
        {
            if (s.Failsafe) return L.T("Emergency") + " · " + L.T("Maximum");
            switch (s.Mode)
            {
                case ControlMode.Max: return L.T("Maximum");
                case ControlMode.Manual:
                case ControlMode.Curve: return L.T("target") + " " + s.TargetPct + " %";
                default: return L.T("Automatic");
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) G.Drop(ref cache);
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Temperature in a ring of roots
    // =====================================================================================
    public sealed class ForestGauge : PaintedControl, IAnimated
    {
        private readonly string label;
        private readonly Color cool;
        private float target = float.NaN, shown = 20f;
        private string sub = "", foot;
        private Bitmap layer;

        public ForestGauge(string label, Color cool)
        {
            this.label = label;
            this.cool = cool;
            BackColor = Skin.Inset;
        }

        public void SetValue(float v, string sub, string foot)
        {
            bool same = (v == target || (float.IsNaN(v) && float.IsNaN(target))) && sub == this.sub && foot == this.foot;
            target = v;
            this.sub = sub ?? "";
            this.foot = foot;
            if (!same) Anim.Start(this);
        }

        public bool Animate(float dt)
        {
            float goal = float.IsNaN(target) ? 20f : target;
            float d = goal - shown;
            bool busy = Math.Abs(d) > 0.05f && dt < Anim.SnapDt;
            shown = busy ? shown + d * Math.Min(1f, dt * 5f) : goal;
            if (!G.Minimized(this)) Invalidate();
            return busy;
        }

        private Rectangle Ring()
        {
            float k = G.K;
            int top = (int)(24 * k), bottom = (int)(24 * k);
            int s = Math.Max(10, Math.Min(Width, Height - top - bottom));
            return new Rectangle((Width - s) / 2, top + (Height - top - bottom - s) / 2, s, s);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref layer);
        }

        private void EnsureLayer(Rectangle ring)
        {
            if (layer != null && layer.Width == ring.Width) return;
            G.Drop(ref layer);
            layer = new Bitmap(ring.Width, ring.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(layer))
            {
                Skin.Quality(g);
                float s = ring.Width, c = s / 2f, rd = s * 0.375f;
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(c - rd, c - rd, 2 * rd, 2 * rd);
                    using (var b = new PathGradientBrush(p))
                    {
                        b.CenterColor = Color.FromArgb(235, 8, 22, 13);
                        b.SurroundColors = new[] { Color.FromArgb(240, 3, 9, 5) };
                        g.FillPath(b, p);
                    }
                }
                Bitmap ringImg = Skin.Image("ring.png");
                int rh = (int)(s * ringImg.Height / ringImg.Width);
                g.DrawImage(ringImg, new Rectangle(0, (ring.Height - rh) / 2, ring.Width, rh));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = G.K;
            Skin.Backdrop(g, this);
            Rectangle ring = Ring();
            EnsureLayer(ring);
            g.DrawImage(layer, ring.Location);

            float s = ring.Width, cx = ring.Left + s / 2f, cy = ring.Top + s / 2f, ra = s * 0.30f;
            var arc = new RectangleF(cx - ra, cy - ra, 2 * ra, 2 * ra);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new Pen(Color.FromArgb(200, Skin.WoodDark), s * 0.05f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(track, arc, 135, 270);
            if (!float.IsNaN(target))
            {
                float frac = Math.Max(0.01f, Math.Min(1f, (shown - 20f) / 80f));
                Color c = Skin.TempColor(cool, shown);
                using (var glow = new Pen(Color.FromArgb(70, c), s * 0.085f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(glow, arc, 135, 270 * frac);
                using (var pen = new Pen(c, s * 0.035f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, arc, 135, 270 * frac);
            }
            g.SmoothingMode = SmoothingMode.None;

            const TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            string value = float.IsNaN(target) ? L.T("off") : Math.Round(shown) + "°";
            Font vf = float.IsNaN(target) ? Skin.Serif(15f) : Skin.Serif(25f);
            Skin.Text2(g, value, vf, new Rectangle((int)(cx - ra), (int)(cy - s * 0.17f), (int)(2 * ra), (int)(s * 0.26f)), Skin.Text, center);
            Skin.Text2(g, sub, Skin.Serif(8.5f), new Rectangle((int)(cx - ra * 1.1f), (int)(cy + s * 0.09f), (int)(2.2f * ra), (int)(s * 0.1f)), Skin.Muted,
                       center | TextFormatFlags.EndEllipsis);

            Skin.Caption(g, label, Skin.Serif(11.5f), new Rectangle(0, 0, Width, (int)(24 * k)), Skin.Gold, 3f);
            if (!string.IsNullOrEmpty(foot))
                Skin.Text2(g, foot, Skin.Serif(10.5f), new Rectangle(0, Height - (int)(24 * k), Width, (int)(24 * k)), Skin.Amber, center);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) G.Drop(ref layer);
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Fan: a wheel of leaves that turns with the fan speed
    // =====================================================================================
    public sealed class ForestFan : PaintedControl, IAnimated
    {
        private readonly string label;
        private int rpm;
        private string sub = "";
        private float angle;
        private Bitmap disc, ring, rotor;

        public ForestFan(string label)
        {
            this.label = label;
            BackColor = Skin.Inset;
        }

        public void SetValue(int rpm, string sub)
        {
            bool changed = rpm != this.rpm || sub != this.sub;
            this.rpm = rpm;
            this.sub = sub ?? "";
            if (changed) Invalidate();
            if (rpm > 0) Anim.Start(this);
        }

        public bool Animate(float dt)
        {
            if (dt >= Anim.SnapDt || rpm <= 0 || !Visible) return false;
            // a calm turn that still shows the speed: up to 1.5 turns per second at 6000 rpm
            float old = angle;
            angle = (angle + Math.Min(1f, rpm / 6000f) * 540f * dt) % 360f;
            bool moved = (int)Math.Round((old % 60f) / FrameStep) % Frames != (int)Math.Round((angle % 60f) / FrameStep) % Frames;
            if (moved && !G.Minimized(this)) Invalidate(Hub());
            return true;
        }

        private Rectangle Ring()
        {
            float k = G.K;
            int top = (int)(24 * k), bottom = (int)(24 * k);
            int s = Math.Max(10, Math.Min(Width, Height - top - bottom));
            return new Rectangle((Width - s) / 2, top + (Height - top - bottom - s) / 2, s, s);
        }

        private Rectangle Hub()
        {
            Rectangle r = Ring();
            int d = (int)(r.Width * 0.78f);
            return new Rectangle(r.Left + (r.Width - d) / 2, r.Top + (r.Height - d) / 2, d, d);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref disc);
            G.Drop(ref ring);
            G.Drop(ref rotor);
            DropFrames();
        }

        private void EnsureLayers(Rectangle r)
        {
            if (ring != null && ring.Width == r.Width) return;
            G.Drop(ref disc);
            G.Drop(ref ring);
            G.Drop(ref rotor);
            DropFrames();
            float s = r.Width, c = s / 2f, rd = s * 0.375f;
            disc = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(disc))
            {
                Skin.Quality(g);
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(c - rd, c - rd, 2 * rd, 2 * rd);
                    using (var b = new PathGradientBrush(p))
                    {
                        b.CenterColor = Color.FromArgb(225, 14, 34, 18);
                        b.SurroundColors = new[] { Color.FromArgb(240, 3, 9, 5) };
                        g.FillPath(b, p);
                    }
                }
            }
            Bitmap ringImg = Skin.Image("ring.png");
            ring = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(ring))
            {
                Skin.Quality(g);
                int rh = (int)(s * ringImg.Height / ringImg.Width);
                g.DrawImage(ringImg, new Rectangle(0, (r.Height - rh) / 2, r.Width, rh));
            }
            int rs = (int)(s * 0.68f);
            rotor = Skin.Scaled(Skin.Image("rotor.png"), rs, rs);
        }

        // The wheel has six equal leaves: 24 pictures, 2.5° apart, cover every position. They are made once
        // (backdrop, disc, wheel and ring together), so turning only copies one picture per frame.
        private const int Frames = 24;
        private const float FrameStep = 60f / Frames;
        private Bitmap[] frames;

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            DropFrames();
        }

        /// <summary>The picture behind changed (window resized): the stored wheel pictures contain the old one.</summary>
        public void BackdropChanged()
        {
            DropFrames();
            Invalidate();
        }

        private void DropFrames()
        {
            if (frames == null) return;
            foreach (Bitmap b in frames) if (b != null) b.Dispose();
            frames = null;
        }

        private Bitmap Frame(Rectangle r, Rectangle hub, int i)
        {
            if (frames != null && frames[i] != null) return frames[i];
            var b = new Bitmap(hub.Width, hub.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.TranslateTransform(-hub.Left, -hub.Top);
                g.SetClip(hub);
                Skin.Backdrop(g, this);
                g.DrawImage(disc, r.Location);
                GraphicsState st = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(r.Left + r.Width / 2f, r.Top + r.Height / 2f);
                g.RotateTransform(i * FrameStep);
                g.DrawImage(rotor, -rotor.Width / 2f, -rotor.Height / 2f, rotor.Width, rotor.Height);
                g.Restore(st);
                g.DrawImage(ring, r.Location);
            }
            // painting the backdrop may have rebuilt the picture behind (and dropped the old frames)
            if (frames == null) frames = new Bitmap[Frames];
            frames[i] = b;
            return b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = G.K;
            Rectangle r = Ring();
            EnsureLayers(r);
            Rectangle hub = Hub();
            int idx = (int)Math.Round((angle % 60f) / FrameStep) % Frames;
            Bitmap frame = Frame(r, hub, idx);
            Rectangle clip = Rectangle.Ceiling(g.ClipBounds);
            if (hub.Contains(clip))
            {
                G.Blit(g, frame, clip, hub.Left, hub.Top, true);   // only the turning wheel
                return;
            }

            Skin.Backdrop(g, this);
            g.SetClip(hub, CombineMode.Exclude);
            g.DrawImage(disc, r.Location);
            g.DrawImage(ring, r.Location);
            g.ResetClip();
            G.Blit(g, frame, clip, hub.Left, hub.Top, true);

            const TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            Skin.Caption(g, label, Skin.Serif(11.5f), new Rectangle(0, 0, Width, (int)(24 * k)), Skin.Gold, 3f);
            string foot = rpm.ToString("N0") + " " + L.T("rpm") + (sub.Length > 0 ? " · " + sub : "");
            Skin.Text2(g, foot, Skin.Serif(10.5f), new Rectangle(0, Height - (int)(24 * k), Width, (int)(24 * k)), Skin.Amber, center | TextFormatFlags.EndEllipsis);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { G.Drop(ref disc); G.Drop(ref ring); G.Drop(ref rotor); DropFrames(); }
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Wooden sign button
    // =====================================================================================
    public sealed class ForestButton : PaintedControl
    {
        private readonly bool small;
        private bool selected, hover;
        private Bitmap[] states;

        public ForestButton(string text, bool small)
        {
            Text = text;
            this.small = small;
            BackColor = Skin.Inset;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public bool Selected
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Invalidate(); } }
        }

        private int Margin2 { get { return (int)((small ? 2 : 8) * G.K); } }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            DropStates();
        }

        private void DropStates()
        {
            if (states == null) return;
            foreach (Bitmap b in states) if (b != null) b.Dispose();
            states = null;
        }

        private void EnsureStates()
        {
            if (states != null) return;
            int m = Margin2;
            int w = Math.Max(1, Width - 2 * m), h = Math.Max(1, Height - 2 * m);
            Bitmap plank = Skin.Image("plank.png");
            float[] light = { 0.78f, 0.95f, 1.12f };
            states = new Bitmap[3];
            for (int i = 0; i < 3; i++)
            {
                var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(b))
                using (var ia = new ImageAttributes())
                {
                    Skin.Quality(g);
                    float l = light[i];
                    ia.SetColorMatrix(new ColorMatrix(new[]
                    {
                        new[] { l, 0, 0, 0, 0f }, new[] { 0, l, 0, 0, 0f }, new[] { 0, 0, l, 0, 0f },
                        new[] { 0, 0, 0, 1f, 0 }, new[] { 0, 0, 0, 0, 1f }
                    }));
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(plank, new Rectangle(0, 0, w, h), 0, 0, plank.Width, plank.Height, GraphicsUnit.Pixel, ia);
                }
                states[i] = b;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = G.K;
            Skin.Backdrop(g, this);
            EnsureStates();
            int m = Margin2;
            var r = new Rectangle(m, m, Width - 2 * m, Height - 2 * m);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (selected) Skin.Glow(g, Rectangle.Inflate(r, -(int)(4 * k), -(int)(6 * k)), m + 3 * k, Skin.Amber, 150);
            g.SmoothingMode = SmoothingMode.None;
            g.DrawImage(states[selected ? 2 : hover ? 1 : 0], r.Location);
            if (selected && !small)
            {
                float d = r.Height * 0.16f, cx = r.Left + r.Height * 0.55f, cy = r.Top + r.Height * 0.52f;
                Skin.RadialGlow(g, cx, cy, d * 1.6f, Skin.Amber, 220);
                using (var b = new SolidBrush(Color.FromArgb(255, 244, 200))) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillEllipse(b, cx - d / 3, cy - d / 3, d / 1.5f, d / 1.5f); g.SmoothingMode = SmoothingMode.None; }
            }
            Font f = small ? Skin.Serif(9.5f) : (selected ? Skin.SerifBold(13f) : Skin.Serif(13f));
            Color c = selected ? Color.FromArgb(255, 243, 210) : (hover ? Skin.Text : Color.FromArgb(226, 208, 168));
            var tr = new Rectangle(r.Left, r.Top + (int)((small ? 1 : 3) * k), r.Width, r.Height);
            Skin.Text2(g, Text, f, tr, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Color.FromArgb(170, Skin.Gold)) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(pen, Rectangle.Inflate(r, -(int)(10 * k), -(int)(8 * k)));
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DropStates();
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Branch slider with an amber knob
    // =====================================================================================
    public sealed class ForestSlider : PaintedControl
    {
        private int value;
        private bool drag;
        private Bitmap branch, knob;
        public event EventHandler ValueChanged;

        public ForestSlider()
        {
            BackColor = Skin.Inset;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public int Value
        {
            get { return value; }
            set { value = Util.Clamp(value, 0, 100); if (value != this.value) { this.value = value; Invalidate(); } }
        }

        private int KnobSize { get { return (int)(Height * 0.92f); } }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            G.Drop(ref branch);
            G.Drop(ref knob);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.Backdrop(g, this);
            int d = KnobSize, pad = d / 2;
            if (branch == null)
            {
                Bitmap src = Skin.Image("branch.png");
                int bh = Math.Min(Height, Width * src.Height / src.Width);
                branch = Skin.Scaled(src, Width, bh);
                knob = Skin.Scaled(Skin.Image("knob.png"), d, d);
            }
            g.DrawImage(branch, 0, (Height - branch.Height) / 2, branch.Width, branch.Height);
            float cx = pad + value / 100f * (Width - 2 * pad), cy = Height / 2f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Skin.RadialGlow(g, cx, cy, d * 0.95f, Skin.Amber, Focused ? 150 : 100);
            g.SmoothingMode = SmoothingMode.None;
            g.DrawImage(knob, cx - d / 2f, cy - d / 2f, d, d);
        }

        private void SetFromX(int x)
        {
            int d = KnobSize, pad = d / 2;
            Change((int)Math.Round((x - pad) * 100f / Math.Max(1, Width - 2 * pad)));
        }

        private void Change(int v)
        {
            v = Util.Clamp(v, 0, 100);
            if (v == value) return;
            value = v;
            Invalidate();
            EventHandler h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            drag = true;
            Capture = true;
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) SetFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; Capture = false; }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Change(value + (e.Delta > 0 ? 1 : -1)); }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode) { case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true; }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Change(value - 1); break;
                case Keys.Right: case Keys.Up: Change(value + 1); break;
                case Keys.PageDown: Change(value - 5); break;
                case Keys.PageUp: Change(value + 5); break;
                case Keys.Home: Change(0); break;
                case Keys.End: Change(100); break;
                default: return;
            }
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { G.Drop(ref branch); G.Drop(ref knob); }
            base.Dispose(disposing);
        }
    }

    // =====================================================================================
    //  Big percent entry (typing, Enter, arrow keys)
    // =====================================================================================
    public sealed class ForestNumber : Control
    {
        private readonly TextBox box;
        private int value;
        public event EventHandler ValueCommitted;

        public ForestNumber()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Skin.Inset;
            box = new TextBox
            {
                BorderStyle = BorderStyle.None, BackColor = Skin.Inset, ForeColor = Skin.Text,
                Font = Skin.Serif(24f), TextAlign = HorizontalAlignment.Right, Text = "0"
            };
            box.KeyDown += BoxKeyDown;
            box.Leave += delegate { Commit(); };
            box.GotFocus += delegate { Invalidate(); box.SelectAll(); };
            box.LostFocus += delegate { Invalidate(); };
            Controls.Add(box);
        }

        public int Value
        {
            get { return value; }
            set
            {
                this.value = Util.Clamp(value, 0, 100);
                if (!box.Focused) box.Text = this.value.ToString();
            }
        }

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
            int suffixW = TextRenderer.MeasureText("%", Skin.Serif(15f)).Width + (int)(12 * k);
            int pad = (int)(12 * k);
            box.Width = Math.Max(10, Width - pad - suffixW - pad / 2);
            box.Location = new Point(pad, Math.Max(0, (Height - box.Height) / 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = G.K;
            Skin.Backdrop(g, this);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(k, k, Width - 2.5f * k, Height - 2.5f * k);
            using (GraphicsPath p = G.Rounded(r, 8 * k))
            {
                using (var b = new SolidBrush(Skin.Inset)) g.FillPath(b, p);
                bool f = box.Focused;
                if (f) using (var gp = new Pen(Color.FromArgb(70, Skin.Amber), 5 * k)) g.DrawPath(gp, p);
                using (var pen = new Pen(f ? Skin.Amber : Skin.Wood, (f ? 1.6f : 1.3f) * k)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = SmoothingMode.None;
            Font sf = Skin.Serif(15f);
            Size ssz = TextRenderer.MeasureText(g, "%", sf, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "%", sf, new Point(Width - ssz.Width - (int)(14 * k), (Height - ssz.Height) / 2 + (int)(2 * k)), Skin.Green, TextFormatFlags.NoPadding);
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); box.Focus(); }

        private void BoxKeyDown(object sender, KeyEventArgs e)
        {
            int step = e.Shift ? 5 : 1;
            switch (e.KeyCode)
            {
                case Keys.Enter: Commit(); box.SelectAll(); break;
                case Keys.Escape: box.Text = value.ToString(); box.SelectAll(); break;
                case Keys.Up: Commit(); SetAndRaise(value + step); break;
                case Keys.Down: Commit(); SetAndRaise(value - step); break;
                default: return;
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
            v = Util.Clamp(v, 0, 100);
            box.Text = v.ToString();
            box.SelectionStart = box.Text.Length;
            if (v == value) return;
            value = v;
            EventHandler h = ValueCommitted;
            if (h != null) h(this, EventArgs.Empty);
        }
    }

    // =====================================================================================
    //  [-] value [+] with label
    // =====================================================================================
    public sealed class ForestStepper : PaintedControl
    {
        private readonly string label, unit;
        private readonly int min, max;
        private int value, hoverPart;
        private Rectangle minusR, plusR;
        public event EventHandler ValueChanged;

        public ForestStepper(string label, string unit, int min, int max)
        {
            this.label = label;
            this.unit = unit;
            this.min = min;
            this.max = max;
            BackColor = Skin.Inset;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public int IdealWidth
        {
            get
            {
                float k = G.K;
                return TextRenderer.MeasureText(label, Skin.Serif(10f)).Width + (int)((10 + 26 + 62 + 26 + 4) * k);
            }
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
            float k = G.K;
            Skin.Backdrop(g, this);
            Font lf = Skin.Serif(10f);
            Size ls = TextRenderer.MeasureText(g, label, lf, Size.Empty, TextFormatFlags.NoPadding);
            Skin.Text2(g, label, lf, new Rectangle(0, 0, ls.Width + 2, Height), Skin.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            int h = Math.Min(Height - (int)(2 * k), (int)(26 * k));
            int x = ls.Width + (int)(10 * k), y = (Height - h) / 2;
            minusR = new Rectangle(x, y, h, h);
            var valR = new Rectangle(x + h, y, (int)(62 * k), h);
            plusR = new Rectangle(valR.Right, y, h, h);
            Rectangle all = Rectangle.Union(minusR, plusR);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = G.Rounded(all, 5 * k))
            {
                using (var b = new SolidBrush(Skin.Inset)) g.FillPath(b, p);
                using (var hb = new SolidBrush(Skin.InsetHi))
                {
                    if (hoverPart == 1) g.FillRectangle(hb, Rectangle.Inflate(minusR, -(int)(2 * k), -(int)(2 * k)));
                    if (hoverPart == 2) g.FillRectangle(hb, Rectangle.Inflate(plusR, -(int)(2 * k), -(int)(2 * k)));
                }
                using (var pen = new Pen(Focused ? Skin.Amber : Skin.Wood, 1.2f * k)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = SmoothingMode.None;
            const TextFormatFlags c = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            Font bf = Skin.SerifBold(12f);
            TextRenderer.DrawText(g, "–", bf, minusR, value > min ? Skin.Amber : Skin.Wood, c);
            TextRenderer.DrawText(g, "+", bf, plusR, value < max ? Skin.Amber : Skin.Wood, c);
            TextRenderer.DrawText(g, value + " " + unit, Skin.Serif(10.5f), valR, Skin.Text, c);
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
            switch (keyData & Keys.KeyCode) { case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true; }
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
    //  Choice of a few options
    // =====================================================================================
    public sealed class ForestChoice : PaintedControl
    {
        private readonly string label;
        private readonly string[] items;
        private int selected;
        private Rectangle area;
        public event EventHandler SelectedIndexChanged;

        public ForestChoice(string label, string[] items)
        {
            this.label = label;
            this.items = items;
            BackColor = Skin.Inset;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        private int ItemWidth
        {
            get
            {
                int w = 0;
                foreach (string s in items) w = Math.Max(w, TextRenderer.MeasureText(s, Skin.Serif(9.5f)).Width);
                return w + (int)(16 * G.K);
            }
        }

        public int IdealWidth
        {
            get { return TextRenderer.MeasureText(label, Skin.Serif(10f)).Width + (int)(10 * G.K) + items.Length * ItemWidth + 2; }
        }

        public int SelectedIndex
        {
            get { return selected; }
            set { value = Util.Clamp(value, 0, items.Length - 1); if (value != selected) { selected = value; Invalidate(); } }
        }

        private void Pick(int i)
        {
            i = Util.Clamp(i, 0, items.Length - 1);
            if (i == selected) return;
            selected = i;
            Invalidate();
            EventHandler h = SelectedIndexChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float k = G.K;
            Skin.Backdrop(g, this);
            Font lf = Skin.Serif(10f);
            Size ls = TextRenderer.MeasureText(g, label, lf, Size.Empty, TextFormatFlags.NoPadding);
            Skin.Text2(g, label, lf, new Rectangle(0, 0, ls.Width + 2, Height), Skin.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            int h = Math.Min(Height - (int)(2 * k), (int)(26 * k));
            int x = ls.Width + (int)(10 * k);
            area = new Rectangle(x, (Height - h) / 2, Width - x - (int)(2 * k), h);
            float sw = area.Width / (float)items.Length;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = G.Rounded(area, 5 * k))
            {
                using (var b = new SolidBrush(Skin.Inset)) g.FillPath(b, p);
                var hr = new RectangleF(area.X + selected * sw + 2 * k, area.Y + 2 * k, sw - 4 * k, area.Height - 4 * k);
                using (GraphicsPath hp = G.Rounded(hr, 3 * k))
                using (var b = new SolidBrush(Color.FromArgb(92, 60, 22)))
                    g.FillPath(b, hp);
                using (var pen = new Pen(Focused ? Skin.Amber : Skin.Wood, 1.2f * k)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = SmoothingMode.None;
            Font f = Skin.Serif(9.5f);
            for (int i = 0; i < items.Length; i++)
            {
                var r = new Rectangle((int)(area.X + i * sw), area.Y, (int)sw, area.Height);
                TextRenderer.DrawText(g, items[i], f, r, i == selected ? Skin.Gold : Skin.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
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
    //  Status line
    // =====================================================================================
    public sealed class ForestStatus : PaintedControl
    {
        private bool warn;

        /// <summary>Several lines in a smaller, muted font (hints).</summary>
        public bool Hint;

        /// <summary>With <see cref="Hint"/>: one line, left-aligned and centred vertically.</summary>
        public bool OneLine;

        public ForestStatus()
        {
            BackColor = Skin.Inset;
        }

        public void Set(string text, bool warn)
        {
            if (text == Text && warn == this.warn) return;
            Text = text;
            this.warn = warn;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.Backdrop(g, this);
            if (Hint && OneLine)
                Skin.Text2(g, Text, Skin.Serif(9f), ClientRectangle, Skin.Muted,
                           TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (Hint)
                Skin.Text2(g, Text, Skin.Serif(9f), ClientRectangle, Skin.Muted,
                           TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            else
                Skin.Text2(g, Text, Skin.Serif(10f), ClientRectangle, warn ? Skin.Hot : Skin.Text,
                           TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }
}
