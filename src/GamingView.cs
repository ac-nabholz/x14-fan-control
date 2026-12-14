using System;
using System.Drawing;
using System.Windows.Forms;

namespace X14FanControl
{
    /// <summary>What a layout may ask the main window to do. The window owns settings, controller and tray.</summary>
    public interface IFanHost
    {
        AppSettings Settings { get; }
        bool AutostartAvailable { get; }
        bool AutostartEnabled { get; }
        void SetMode(ControlMode mode);
        void SetManual(int percent);
        void CurveEdited();
        void ResetCurve();
        void OptionsChanged();
        void SetCloseToTray(bool value);
        bool SetAutostart(bool value);
        void SetLayout(bool gaming);
        void SetAccent(bool red);
        void SetAnimations(bool on);
        void ShowValidationError(string message);
        void ExitApp();
    }

    /// <summary>The dark "gaming" layout: gauges, glowing tiles, animated fan ring.</summary>
    public sealed class GamingView : Panel
    {
        private readonly IFanHost host;
        private bool syncing;

        private GamingHeader header;
        private ToggleSwitch tgLayout, tgTray, tgAuto, tgAnim;
        private Segmented segAccent, segSource;
        private ArcGauge gCpu, gGpu;
        private TurbineGauge gFan;
        private HistoryGraph graph;
        private MiniStat stSys, stMode, stTarget;
        private ModeTile[] tiles;
        private NeonPanel pManual, pCurve;
        private NumberBox numBox;
        private NeonSlider slider;
        private CurveEditor editor;
        private CurveTable table;
        private NeonStepper stHyst, stFail;
        private StatusLine status;

        public GamingView(IFanHost host)
        {
            this.host = host;
            BackColor = G.Back;
            Padding = new Padding(16, 8, 16, 6);
            DoubleBuffered = true;
            Build();
        }

        public HistoryGraph Graph { get { return graph; } }

        private static Panel Gap(DockStyle dock, int size)
        {
            var p = new Panel { Dock = dock, BackColor = Color.Transparent };
            if (dock == DockStyle.Left || dock == DockStyle.Right) p.Width = size; else p.Height = size;
            return p;
        }

        private static Label Hint(string text)
        {
            return new Label
            {
                Text = text, Dock = DockStyle.Fill, ForeColor = G.Muted, BackColor = G.Panel,
                Font = G.Body(8.5f), Padding = new Padding(12, 6, 0, 0)
            };
        }

        private void Build()
        {
            // ---------------------------------------------------------------- header
            header = new GamingHeader { Dock = DockStyle.Top };
            var headerRight = new Panel { Dock = DockStyle.Right, Width = 640, Padding = new Padding(0, 12, 0, 14), BackColor = G.Back };
            tgLayout = new ToggleSwitch(true, L.TU("Gaming layout")) { Dock = DockStyle.Right };
            tgLayout.CheckedChanged += delegate { if (!syncing) host.SetLayout(tgLayout.Checked); };
            segAccent = new Segmented(L.TU("Accent"), new[] { L.TU("Cyan"), L.TU("Red") }, 72) { Dock = DockStyle.Right, BackColor = G.Back };
            segAccent.SelectedIndexChanged += delegate { if (!syncing) host.SetAccent(segAccent.SelectedIndex == 1); };
            tgAnim = new ToggleSwitch(true, L.TU("Animations")) { Dock = DockStyle.Right };
            tgAnim.CheckedChanged += delegate { if (!syncing) host.SetAnimations(tgAnim.Checked); };
            headerRight.Controls.Add(tgAnim);
            headerRight.Controls.Add(Gap(DockStyle.Right, 24));
            headerRight.Controls.Add(segAccent);
            headerRight.Controls.Add(Gap(DockStyle.Right, 24));
            headerRight.Controls.Add(tgLayout);
            // as wide as the switches need in the current language (all sizes still in 96-dpi units here)
            headerRight.Width = tgAnim.Width + 24 + segAccent.Width + 24 + tgLayout.Width + 8;
            header.Controls.Add(headerRight);

            // ---------------------------------------------------------------- gauges + monitoring
            var gaugeRow = new Panel { Dock = DockStyle.Top, Height = 232 };
            var pCpu = new NeonPanel("CPU") { Hint = "i7-13700H", Dock = DockStyle.Left, Width = 222, Padding = new Padding(8, 32, 8, 6) };
            var pGpu = new NeonPanel("GPU") { Hint = "RTX 4050", Dock = DockStyle.Left, Width = 222, Padding = new Padding(8, 32, 8, 6) };
            var pFan = new NeonPanel(L.TU("Fan")) { Dock = DockStyle.Left, Width = 222, Padding = new Padding(8, 32, 8, 6) };
            gCpu = new ArcGauge { Dock = DockStyle.Fill, Label = L.TU("Temp"), Unit = "°C" };
            gGpu = new ArcGauge { Dock = DockStyle.Fill, Label = L.TU("Temp"), Unit = "°C" };
            gFan = new TurbineGauge { Dock = DockStyle.Fill, Label = L.TU("Speed") };
            pCpu.Controls.Add(gCpu);
            pGpu.Controls.Add(gGpu);
            pFan.Controls.Add(gFan);

            var pMon = new NeonPanel(L.TU("Monitoring")) { Dock = DockStyle.Fill, Hint = L.TU("Last 5 min"), Padding = new Padding(6, 34, 10, 10) };
            graph = new HistoryGraph { Dock = DockStyle.Fill, Theme = ChartTheme.Dark() };
            var stats = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 56, ColumnCount = 3, RowCount = 1, BackColor = G.Panel };
            for (int i = 0; i < 3; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            stSys = new MiniStat(L.TU("System")) { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 0) };
            stMode = new MiniStat(L.TU("Mode")) { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 0) };
            stTarget = new MiniStat(L.TU("Power")) { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 0, 0) };
            stats.Controls.Add(stSys, 0, 0);
            stats.Controls.Add(stMode, 1, 0);
            stats.Controls.Add(stTarget, 2, 0);
            pMon.Controls.Add(graph);
            pMon.Controls.Add(Gap(DockStyle.Bottom, 8));
            pMon.Controls.Add(stats);

            gaugeRow.Controls.Add(pMon);
            gaugeRow.Controls.Add(Gap(DockStyle.Left, 10));
            gaugeRow.Controls.Add(pFan);
            gaugeRow.Controls.Add(Gap(DockStyle.Left, 10));
            gaugeRow.Controls.Add(pGpu);
            gaugeRow.Controls.Add(Gap(DockStyle.Left, 10));
            gaugeRow.Controls.Add(pCpu);

            // ---------------------------------------------------------------- mode tiles
            var tilesRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 70, ColumnCount = 4, RowCount = 1, BackColor = G.Back };
            for (int i = 0; i < 4; i++) tilesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            tilesRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            tiles = new[]
            {
                new ModeTile(ControlMode.Auto, L.TU("Auto"), L.T("Laptop controls itself")),
                new ModeTile(ControlMode.Max, L.TU("Maximum"), L.T("Full cooling power")),
                new ModeTile(ControlMode.Manual, L.TU("Manual"), L.T("Fixed speed")),
                new ModeTile(ControlMode.Curve, L.TU("Curve"), L.T("By temperature"))
            };
            for (int i = 0; i < tiles.Length; i++)
            {
                ModeTile t = tiles[i];
                t.Dock = DockStyle.Fill;
                t.Margin = new Padding(i == 0 ? 0 : 5, 0, i == tiles.Length - 1 ? 0 : 5, 0);
                t.Chosen += delegate { host.SetMode(t.Mode); };
                tilesRow.Controls.Add(t, i, 0);
            }

            // ---------------------------------------------------------------- manual panel
            pManual = new NeonPanel(L.TU("Manual")) { Dock = DockStyle.Left, Width = 330 };
            var numRow = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = G.Panel };
            numBox = new NumberBox { Dock = DockStyle.Left, Width = 150 };
            numBox.ValueCommitted += delegate { if (!syncing) host.SetManual(numBox.Value); };
            numRow.Controls.Add(Hint(L.T("Type percent + Enter\n↑ / ↓  = ±1 %\nShift + ↑ / ↓  = ±5 %")));
            numRow.Controls.Add(numBox);

            var presets = new TableLayoutPanel { Dock = DockStyle.Top, Height = 30, ColumnCount = 5, RowCount = 1, BackColor = G.Panel };
            presets.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            int[] pv = { 20, 40, 60, 80, 100 };
            for (int i = 0; i < pv.Length; i++)
            {
                presets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
                int val = pv[i];
                var b = new NeonButton(val + "%") { Dock = DockStyle.Fill, Margin = new Padding(i == 0 ? 0 : 3, 0, i == pv.Length - 1 ? 0 : 3, 0) };
                b.Click += delegate { host.SetManual(val); };
                presets.Controls.Add(b, i, 0);
            }

            slider = new NeonSlider { Dock = DockStyle.Top, Height = 50 };
            slider.ValueChanged += delegate { if (!syncing) host.SetManual(slider.Value); };

            pManual.Controls.Add(Hint(L.T("Slider: ← / → = ±1 %,  PgUp / PgDn = ±5 %.\nAny change here switches to MANUAL.")));
            pManual.Controls.Add(slider);
            pManual.Controls.Add(Gap(DockStyle.Top, 12));
            pManual.Controls.Add(presets);
            pManual.Controls.Add(Gap(DockStyle.Top, 10));
            pManual.Controls.Add(numRow);

            // ---------------------------------------------------------------- curve panel
            pCurve = new NeonPanel(L.TU("Fan curve")) { Dock = DockStyle.Fill, Hint = L.T("Drag · double-click = new · right-click = delete · arrow keys (Shift ±5)") };
            editor = new CurveEditor { Dock = DockStyle.Fill, Theme = ChartTheme.Dark() };
            editor.CurveChanged += delegate { if (!syncing) host.CurveEdited(); };
            editor.SelectedIndexChanged += delegate { if (!syncing) table.SelectedIndex = editor.SelectedIndex; };

            var right = new Panel { Dock = DockStyle.Right, Width = 176, BackColor = G.Panel };
            table = new CurveTable(true) { Dock = DockStyle.Fill };
            table.CurveChanged += delegate { editor.SelectedIndex = table.SelectedIndex; host.CurveEdited(); };
            table.SelectedIndexChanged += delegate { if (!syncing) editor.SelectedIndex = table.SelectedIndex; };
            table.ValidationError += msg => host.ShowValidationError(msg);
            var btns = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 30, ColumnCount = 3, RowCount = 1, BackColor = G.Panel };
            btns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            btns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            btns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            btns.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            var bAdd = new NeonButton("+") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 3, 0) };
            var bDel = new NeonButton("–") { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
            var bStd = new NeonButton(L.TU("Default")) { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 0, 0) };
            bAdd.Click += delegate { editor.AddPoint(); };
            bDel.Click += delegate { editor.RemoveSelected(); };
            bStd.Click += delegate { host.ResetCurve(); };
            btns.Controls.Add(bAdd, 0, 0);
            btns.Controls.Add(bDel, 1, 0);
            btns.Controls.Add(bStd, 2, 0);
            right.Controls.Add(table);
            right.Controls.Add(Gap(DockStyle.Bottom, 8));
            right.Controls.Add(btns);

            var curveBar = new Panel { Dock = DockStyle.Bottom, Height = 32, BackColor = G.Panel };
            segSource = new Segmented(L.TU("Curve follows"), new[] { L.TU("Hottest"), "CPU", "GPU" }, 86) { Dock = DockStyle.Left };
            segSource.SelectedIndexChanged += delegate
            {
                if (syncing) return;
                host.Settings.Source = (CurveSource)segSource.SelectedIndex;
                host.OptionsChanged();
            };
            stHyst = new NeonStepper(L.TU("Hysteresis"), "°C", 0, 10) { Dock = DockStyle.Right };
            stHyst.ValueChanged += delegate
            {
                if (syncing) return;
                host.Settings.Hysteresis = stHyst.Value;
                host.OptionsChanged();
            };
            curveBar.Controls.Add(segSource);
            curveBar.Controls.Add(stHyst);

            pCurve.Controls.Add(editor);
            pCurve.Controls.Add(Gap(DockStyle.Right, 12));
            pCurve.Controls.Add(right);
            pCurve.Controls.Add(Gap(DockStyle.Bottom, 10));
            pCurve.Controls.Add(curveBar);

            var content = new Panel { Dock = DockStyle.Fill, BackColor = G.Back };
            content.Controls.Add(pCurve);
            content.Controls.Add(Gap(DockStyle.Left, 10));
            content.Controls.Add(pManual);

            // ---------------------------------------------------------------- options + status
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = G.Back };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = G.Back };
            stFail = new NeonStepper(L.TU("Emergency maximum from"), "°C", 70, 100) { BackColor = G.Back, Margin = new Padding(0, 1, 28, 0) };
            stFail.ValueChanged += delegate
            {
                if (syncing) return;
                host.Settings.FailsafeTemp = stFail.Value;
                host.OptionsChanged();
            };
            tgTray = new ToggleSwitch(true, L.TU("Close → notification area")) { Margin = new Padding(0, 3, 24, 0) };
            tgTray.CheckedChanged += delegate { if (!syncing) host.SetCloseToTray(tgTray.Checked); };
            tgAuto = new ToggleSwitch(true, L.TU("Start with Windows")) { Margin = new Padding(0, 3, 0, 0) };
            tgAuto.CheckedChanged += delegate
            {
                if (syncing) return;
                if (!host.SetAutostart(tgAuto.Checked)) SyncFromSettings();
            };
            flow.Controls.AddRange(new Control[] { stFail, tgTray, tgAuto });
            var exit = new NeonButton(L.TU("Exit")) { Dock = DockStyle.Right, Width = 110, BackColor = G.Back };
            exit.Click += delegate { host.ExitApp(); };
            bottom.Controls.Add(flow);
            bottom.Controls.Add(exit);

            status = new StatusLine { Dock = DockStyle.Bottom };

            // Dock order: Fill first, then bottom items (bottom-most last), then top items (top-most last).
            Controls.Add(content);
            Controls.Add(Gap(DockStyle.Bottom, 10));
            Controls.Add(bottom);
            Controls.Add(Gap(DockStyle.Bottom, 4));
            Controls.Add(status);
            Controls.Add(Gap(DockStyle.Top, 10));
            Controls.Add(tilesRow);
            Controls.Add(Gap(DockStyle.Top, 10));
            Controls.Add(gaugeRow);
            Controls.Add(Gap(DockStyle.Top, 8));
            Controls.Add(header);
        }

        // ===================================================================== host -> view

        public void SyncFromSettings()
        {
            AppSettings s = host.Settings;
            syncing = true;
            try
            {
                foreach (ModeTile t in tiles) t.Selected = t.Mode == s.Mode;
                pManual.Active = s.Mode == ControlMode.Manual;
                pCurve.Active = s.Mode == ControlMode.Curve;
                numBox.Value = s.ManualPct;
                slider.Value = s.ManualPct;
                if (editor.Points != s.Curve) editor.Points = s.Curve; else editor.Invalidate();
                if (table.Points != s.Curve) table.Points = s.Curve; else table.RefreshFromPoints();
                segSource.SelectedIndex = (int)s.Source;
                stHyst.Value = s.Hysteresis;
                stFail.Value = s.FailsafeTemp;
                tgTray.Checked = s.CloseToTray;
                tgAuto.Checked = host.AutostartEnabled;
                tgAuto.Enabled = host.AutostartAvailable;
                tgLayout.Checked = s.GamingLayout;
                segAccent.SelectedIndex = s.AccentRed ? 1 : 0;
                tgAnim.Checked = s.Animations;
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

        /// <summary>Re-reads the accent colour from G after it changed.</summary>
        public void ApplyAccent()
        {
            graph.Theme = ChartTheme.Dark();
            editor.Theme = ChartTheme.Dark();
            table.ApplyDark();
            numBox.ApplyColors();
            Invalidate(true);
        }

        public void ShowSnapshot(Snapshot s, float curveInput)
        {
            if (s.Error != null) return;
            gCpu.SetValue(s.CpuTemp, L.TU("Processor"));
            gCpu.SetPower(Fmt.Watts(s.CpuWatts));
            if (s.GpuTemp > 0) gGpu.SetValue(s.GpuTemp, L.TU("active"));
            else gGpu.SetValue(float.NaN, L.TU("Asleep (power saving)"));
            gGpu.SetPower(s.GpuTemp > 0 ? Fmt.WattsOf(s.GpuWatts, s.GpuLimitWatts, " / ") : null);
            gFan.SetValue(s.Rpm, FanSub(s));
            graph.Add(s.CpuTemp, s.GpuTemp, s.SysTemp, s.Rpm);
            stSys.Set(s.SysTemp + " °C", G.TempColor(s.SysTemp));
            stMode.Set(ModeName(s), s.Failsafe ? G.Hot : G.Accent);
            double total = double.IsNaN(s.CpuWatts) ? double.NaN : s.CpuWatts + (double.IsNaN(s.GpuWatts) ? 0 : s.GpuWatts);
            stTarget.Set(Fmt.Watts(total) ?? "–", G.Accent);
            editor.SetLive(curveInput, s.Mode == ControlMode.Curve && !s.Failsafe ? s.TargetPct : -1);
        }

        public void SetStatus(string text, bool warn)
        {
            status.Set(text, warn);
        }

        private static string ModeName(Snapshot s)
        {
            if (s.Failsafe) return L.TU("Emergency");
            switch (s.Mode)
            {
                case ControlMode.Max: return L.TU("Maximum");
                case ControlMode.Manual: return L.TU("Manual");
                case ControlMode.Curve: return L.TU("Curve");
                default: return s.Untouched ? "ACER" : L.TU("Auto");
            }
        }

        private static string FanSub(Snapshot s)
        {
            if (s.Failsafe) return L.TU("Emergency") + " · MAX";
            switch (s.Mode)
            {
                case ControlMode.Max: return L.TU("Maximum");
                case ControlMode.Manual:
                case ControlMode.Curve: return L.TU("target") + " " + s.TargetPct + " %";
                default: return L.TU("Automatic");
            }
        }
    }
}
