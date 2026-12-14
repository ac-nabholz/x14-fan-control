using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace X14FanControl
{
    public sealed class MainForm : Form, IFanHost
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        private readonly FanController controller;
        private readonly AppSettings settings;
        private readonly bool demo;
        private bool allowVisible, exiting, balloonShown, syncing, autostartOn;

        private NotifyIcon tray;
        private ToolStripMenuItem miAuto, miMax, miManual, miCurve;
        private Icon appIcon, trayIcon;
        private IntPtr appIconHandle, trayIconHandle;
        private string lastIconKey;

        // classic layout
        private Panel classicHost;
        private ValueTile tileCpu, tileGpu, tileSys, tileFan;
        private HistoryGraph graph;
        private RadioButton rbAuto, rbMax, rbManual, rbCurve;
        private ToggleSwitch tgClassicLayout;
        private GroupBox grpManual, grpCurve;
        private TrackBar trackManual;
        private NumericUpDown numManual, numHyst, numFailsafe;
        private CurveEditor curveEditor;
        private CurveTable curveTable;
        private ComboBox cbSource;
        private CheckBox chkTray, chkAutostart;
        private ToolStripStatusLabel statusLabel;

        // gaming layout
        private GamingView gamingView;

        private DateTime statusHoldUntil = DateTime.MinValue;
        private readonly System.Windows.Forms.Timer applyTimer;

        public MainForm(FanController controller, AppSettings settings, bool startHidden, bool demo)
        {
            this.controller = controller;
            this.settings = settings;
            this.demo = demo;
            allowVisible = !startHidden;
            autostartOn = !demo && Autostart.IsEnabled();
            G.SetAccent(settings.AccentRed);

            appIcon = RenderAppIcon(32, out appIconHandle);

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9F);
            Text = "X14 Fan Control – Swift X 14" + (demo ? "  (Demo-Modus, simulierte Werte)" : "");
            Icon = appIcon;
            BackColor = Palette.Back;
            ClientSize = new Size(1100, 790);
            MinimumSize = new Size(960, 720);
            StartPosition = FormStartPosition.CenterScreen;

            classicHost = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Back };
            BuildClassicLayout();
            gamingView = new GamingView(this) { Dock = DockStyle.Fill, Visible = false };
            Controls.Add(gamingView);
            Controls.Add(classicHost);
            BuildTray();

            ResumeLayout(false);
            PerformLayout();

            // WinForms (.NET Framework) scales NumericUpDown margins several times on high-DPI screens:
            // reset them after auto-scaling.
            float k = CurrentAutoScaleDimensions.Width / 96f;
            numManual.Margin = new Padding((int)(3 * k), (int)(2 * k), (int)(3 * k), 0);
            numHyst.Margin = new Padding((int)(3 * k), (int)(4 * k), (int)(3 * k), 0);
            numFailsafe.Margin = new Padding((int)(3 * k), (int)(4 * k), (int)(3 * k), 0);

            applyTimer = new System.Windows.Forms.Timer { Interval = 250 };
            applyTimer.Tick += delegate { applyTimer.Stop(); Commit(); };

            ShowLayout(settings.GamingLayout);
            SyncAll();

            controller.Updated += OnSnapshot;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionEnding += OnSessionEnding;

            if (!IsHandleCreated) CreateHandle();
        }

        // ===================================================================== classic layout

        private static Label MakeLabel(string text, int topMargin)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(3, topMargin, 3, 0), ForeColor = Palette.Text };
        }

        private static Panel Gap(DockStyle dock, int size)
        {
            var p = new Panel { Dock = dock };
            if (dock == DockStyle.Left || dock == DockStyle.Right) p.Width = size; else p.Height = size;
            return p;
        }

        private void BuildClassicLayout()
        {
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 14, 14, 8) };

            // ---- tiles
            var tiles = new TableLayoutPanel { Dock = DockStyle.Top, Height = 88, ColumnCount = 4, RowCount = 1 };
            tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 4; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            tileCpu = new ValueTile("CPU", Palette.Cpu);
            tileGpu = new ValueTile("GPU  (RTX 4050)", Palette.Gpu);
            tileSys = new ValueTile("System", Palette.Sys);
            tileFan = new ValueTile("Lüfter", Palette.Fan);
            ValueTile[] all = { tileCpu, tileGpu, tileSys, tileFan };
            for (int i = 0; i < all.Length; i++)
            {
                all[i].Dock = DockStyle.Fill;
                all[i].Margin = new Padding(i == 0 ? 0 : 5, 0, i == all.Length - 1 ? 0 : 5, 0);
                tiles.Controls.Add(all[i], i, 0);
            }

            // ---- history graph
            graph = new HistoryGraph { Dock = DockStyle.Top, Height = 170 };

            // ---- mode buttons + layout switch
            var modeRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
            var modeLabel = MakeLabel("Lüftermodus:", 9);
            modeLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            modeRow.Controls.Add(modeLabel);
            rbAuto = MakeModeButton("Automatisch (Acer)", ControlMode.Auto);
            rbMax = MakeModeButton("Maximum", ControlMode.Max);
            rbManual = MakeModeButton("Manuell (feste %)", ControlMode.Manual);
            rbCurve = MakeModeButton("Lüfterkurve", ControlMode.Curve);
            modeRow.Controls.AddRange(new Control[] { rbAuto, rbMax, rbManual, rbCurve });
            tgClassicLayout = new ToggleSwitch(false, "Gaming-Layout") { Margin = new Padding(36, 3, 0, 0) };
            tgClassicLayout.CheckedChanged += delegate { if (!syncing) SetLayout(tgClassicLayout.Checked); };
            modeRow.Controls.Add(tgClassicLayout);

            // ---- settings row (bottom)
            var settingsRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            cbSource = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
            cbSource.Items.AddRange(new object[] { "heißester Wert (CPU / GPU)", "nur CPU", "nur GPU" });
            cbSource.SelectedIndexChanged += delegate { if (syncing) return; settings.Source = (CurveSource)cbSource.SelectedIndex; OptionsChanged(); };
            numHyst = new NumericUpDown { Minimum = 0, Maximum = 10, Width = 48 };
            numHyst.ValueChanged += delegate { if (syncing) return; settings.Hysteresis = (int)numHyst.Value; OptionsChanged(); };
            numFailsafe = new NumericUpDown { Minimum = 70, Maximum = 100, Width = 54 };
            numFailsafe.ValueChanged += delegate { if (syncing) return; settings.FailsafeTemp = (int)numFailsafe.Value; OptionsChanged(); };
            chkTray = new CheckBox { Text = "Schließen → Infobereich", AutoSize = true, Margin = new Padding(18, 6, 3, 0) };
            chkTray.CheckedChanged += delegate { if (!syncing) SetCloseToTray(chkTray.Checked); };
            chkAutostart = new CheckBox { Text = "Mit Windows starten", AutoSize = true, Margin = new Padding(12, 6, 3, 0) };
            chkAutostart.CheckedChanged += delegate { if (!syncing) SetAutostart(chkAutostart.Checked); };
            var btnExit = new Button { Text = "Beenden", Width = 90, Height = 27, Margin = new Padding(18, 2, 0, 0) };
            btnExit.Click += delegate { ExitApp(); };

            var lblHyst = MakeLabel("Hysterese:", 6); lblHyst.Margin = new Padding(16, 6, 3, 0);
            var lblFail = MakeLabel("Notfall-Maximum ab:", 6); lblFail.Margin = new Padding(16, 6, 3, 0);
            settingsRow.Controls.AddRange(new Control[]
            {
                MakeLabel("Kurve folgt:", 6), cbSource,
                lblHyst, numHyst, MakeLabel("°C", 6),
                lblFail, numFailsafe, MakeLabel("°C", 6),
                chkTray, chkAutostart, btnExit
            });

            // ---- content: manual (left) + curve (fill)
            var content = new Panel { Dock = DockStyle.Fill };
            grpManual = new GroupBox { Dock = DockStyle.Left, Width = 300, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Padding = new Padding(8) };
            grpCurve = new GroupBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Padding = new Padding(8) };
            BuildManualGroup();
            BuildCurveGroup();
            content.Controls.Add(grpCurve);
            content.Controls.Add(Gap(DockStyle.Left, 12));
            content.Controls.Add(grpManual);

            // Dock order: Fill first, then bottom items, then top items bottom-up.
            body.Controls.Add(content);
            body.Controls.Add(Gap(DockStyle.Bottom, 8));
            body.Controls.Add(settingsRow);
            body.Controls.Add(Gap(DockStyle.Top, 10));
            body.Controls.Add(modeRow);
            body.Controls.Add(Gap(DockStyle.Top, 10));
            body.Controls.Add(graph);
            body.Controls.Add(Gap(DockStyle.Top, 10));
            body.Controls.Add(tiles);

            var status = new StatusStrip { SizingGrip = false, BackColor = Color.White };
            statusLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft, Text = "Starte…" };
            status.Items.Add(statusLabel);

            classicHost.Controls.Add(body);
            classicHost.Controls.Add(status);
        }

        private RadioButton MakeModeButton(string text, ControlMode mode)
        {
            var rb = new RadioButton
            {
                Text = text,
                Tag = mode,
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(170, 34),
                Margin = new Padding(8, 0, 0, 0),
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };
            rb.FlatAppearance.BorderColor = Color.FromArgb(206, 212, 218);
            rb.FlatAppearance.CheckedBackColor = Palette.Accent;
            rb.CheckedChanged += ModeButtonChanged;
            return rb;
        }

        private void BuildManualGroup()
        {
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false,
                Font = new Font("Segoe UI", 9f)
            };

            flow.Controls.Add(MakeLabel("Lüfterdrehzahl in Prozent:", 6));

            var numRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
            numManual = new NumericUpDown
            {
                Minimum = 0, Maximum = 100, Increment = 1, Width = 96,
                Font = new Font("Segoe UI Semibold", 18f), TextAlign = HorizontalAlignment.Right
            };
            numManual.ValueChanged += delegate { if (!syncing) SetManual((int)numManual.Value); };
            var pct = new Label { Text = "%", AutoSize = true, Font = new Font("Segoe UI Semibold", 18f), Margin = new Padding(2, 2, 0, 0) };
            numRow.Controls.Add(numManual);
            numRow.Controls.Add(pct);
            flow.Controls.Add(numRow);

            trackManual = new TrackBar
            {
                Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 1, LargeChange = 5,
                Width = 268, Margin = new Padding(0, 6, 0, 0)
            };
            trackManual.ValueChanged += delegate { if (!syncing) SetManual(trackManual.Value); };
            flow.Controls.Add(trackManual);

            var presets = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 0) };
            foreach (int v in new[] { 20, 40, 60, 80, 100 })
            {
                int val = v;
                var b = new Button { Text = val + " %", Width = 50, Height = 27, Margin = new Padding(0, 0, 4, 0), FlatStyle = FlatStyle.System };
                b.Click += delegate { SetManual(val); };
                presets.Controls.Add(b);
            }
            flow.Controls.Add(presets);

            var hint = new Label
            {
                AutoSize = false, Width = 268, Height = 84, ForeColor = Palette.Muted, Margin = new Padding(3, 10, 0, 0),
                Text = "Tastatur: Zahl tippen + Enter, im Feld ↑/↓ = ±1 %.\n" +
                       "Am Regler: ←/→ = ±1 %, Bild↑/↓ = ±5 %.\n" +
                       "Jede Änderung hier schaltet auf „Manuell“."
            };
            flow.Controls.Add(hint);

            grpManual.Controls.Add(flow);
        }

        private void BuildCurveGroup()
        {
            var inner = new Panel { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9f) };

            var right = new Panel { Dock = DockStyle.Right, Width = 220, Padding = new Padding(12, 4, 0, 0) };
            curveTable = new CurveTable(false) { Dock = DockStyle.Fill };
            curveTable.CurveChanged += delegate { curveEditor.SelectedIndex = curveTable.SelectedIndex; CurveEdited(); };
            curveTable.SelectedIndexChanged += delegate { if (!syncing) curveEditor.SelectedIndex = curveTable.SelectedIndex; };
            curveTable.ValidationError += ShowValidationError;

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(0, 6, 0, 0) };
            var bAdd = new Button { Text = "+ Punkt", Width = 64, Height = 27, Margin = new Padding(0, 0, 4, 0) };
            var bDel = new Button { Text = "– Punkt", Width = 64, Height = 27, Margin = new Padding(0, 0, 4, 0) };
            var bDef = new Button { Text = "Standard", Width = 68, Height = 27, Margin = new Padding(0) };
            bAdd.Click += delegate { curveEditor.AddPoint(); };
            bDel.Click += delegate { curveEditor.RemoveSelected(); };
            bDef.Click += delegate { ResetCurve(); };
            buttons.Controls.AddRange(new Control[] { bAdd, bDel, bDef });

            var gridHint = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 30, ForeColor = Palette.Muted, Padding = new Padding(0, 6, 0, 0),
                Text = "Werte eintippen, Enter übernimmt."
            };
            right.Controls.Add(curveTable);
            right.Controls.Add(buttons);
            right.Controls.Add(gridHint);

            var editorPanel = new Panel { Dock = DockStyle.Fill };
            curveEditor = new CurveEditor { Dock = DockStyle.Fill };
            curveEditor.CurveChanged += delegate { if (!syncing) CurveEdited(); };
            curveEditor.SelectedIndexChanged += delegate { if (!syncing) curveTable.SelectedIndex = curveEditor.SelectedIndex; };
            var editorHint = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 54, ForeColor = Palette.Muted, Padding = new Padding(0, 6, 0, 0),
                Text = "Maus: Punkt ziehen · Doppelklick = neuer Punkt · Rechtsklick = löschen\n" +
                       "Tastatur (Diagramm anklicken): ←/→ = °C, ↑/↓ = % (Shift: ±5) · Strg+←/→ = Punkt wählen · Entf / Einfg"
            };
            editorPanel.Controls.Add(curveEditor);
            editorPanel.Controls.Add(editorHint);

            inner.Controls.Add(editorPanel);
            inner.Controls.Add(right);
            grpCurve.Controls.Add(inner);
        }

        private void BuildTray()
        {
            var menu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem("Öffnen", null, delegate { ShowFromTray(); });
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miAuto = new ToolStripMenuItem("Automatisch (Acer)", null, delegate { SetMode(ControlMode.Auto); });
            miMax = new ToolStripMenuItem("Maximum", null, delegate { SetMode(ControlMode.Max); });
            miManual = new ToolStripMenuItem("Manuell", null, delegate { SetMode(ControlMode.Manual); });
            miCurve = new ToolStripMenuItem("Lüfterkurve", null, delegate { SetMode(ControlMode.Curve); });
            var miExit = new ToolStripMenuItem("Beenden", null, delegate { ExitApp(); });
            menu.Items.AddRange(new ToolStripItem[]
            {
                miOpen, new ToolStripSeparator(), miAuto, miMax, miManual, miCurve, new ToolStripSeparator(), miExit
            });
            tray = new NotifyIcon { ContextMenuStrip = menu, Text = "X14 Fan Control", Icon = appIcon, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        }

        // ===================================================================== IFanHost

        public AppSettings Settings { get { return settings; } }
        public bool AutostartAvailable { get { return !demo; } }
        public bool AutostartEnabled { get { return autostartOn; } }

        /// <summary>Untested laptop model: the user chose to only show values, the fan is never controlled.</summary>
        public bool ViewOnly;

        public void SetMode(ControlMode m)
        {
            if (ViewOnly && m != ControlMode.Auto)
            {
                SetStatus("Nur-Anzeige-Modus: Auf diesem (nicht getesteten) Modell steuert die App den Lüfter nicht.", Palette.Danger, 5);
                SyncAll();
                return;
            }
            settings.Mode = m;
            ApplyNow();
        }

        public void SetManual(int v)
        {
            settings.ManualPct = Util.Clamp(v, 0, 100);
            if (settings.Mode != ControlMode.Manual) SetMode(ControlMode.Manual);
            else { SyncAll(); ScheduleApply(); }
        }

        public void CurveEdited()
        {
            syncing = true;
            try
            {
                curveEditor.Invalidate();
                curveTable.RefreshFromPoints();
                if (curveEditor.SelectedIndex >= 0) curveTable.SelectedIndex = curveEditor.SelectedIndex;
            }
            finally { syncing = false; }
            gamingView.RefreshCurve();
            ScheduleApply();
        }

        public void ResetCurve()
        {
            settings.Curve = FanCurve.Default();
            SyncAll();
            ScheduleApply();
        }

        public void OptionsChanged()
        {
            SyncAll();
            ScheduleApply();
        }

        public void SetCloseToTray(bool value)
        {
            settings.CloseToTray = value;
            settings.Save();
            SyncAll();
        }

        public bool SetAutostart(bool value)
        {
            bool ok = true;
            try
            {
                if (value) Autostart.Enable(Application.ExecutablePath);
                else Autostart.Disable();
                autostartOn = value;
                SetStatus(value
                    ? "Autostart eingerichtet: startet die geschützte Kopie in " + Autostart.InstallDir + " bei der Anmeldung."
                    : "Autostart entfernt.", Palette.Text, 5);
            }
            catch (Exception ex)
            {
                ok = false;
                MessageBox.Show(this, "Autostart konnte nicht geändert werden:\n\n" + ex.Message, "X14 Fan Control",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            SyncAll();
            return ok;
        }

        public void SetLayout(bool gaming)
        {
            settings.GamingLayout = gaming;
            settings.Save();
            ShowLayout(gaming);
            SyncAll();
        }

        public void SetAccent(bool red)
        {
            settings.AccentRed = red;
            settings.Save();
            G.SetAccent(red);
            gamingView.ApplyAccent();
            ApplyWindowTheme();
            SyncAll();
        }

        public void SetAnimations(bool on)
        {
            settings.Animations = on;
            settings.Save();
            UpdateAnimationState();
            SyncAll();
        }

        /// <summary>Animations run only when switched on, the window is in front and the laptop is on mains power.</summary>
        private bool ignoreFocus;

        /// <summary>Demo/benchmark only: animations do not wait for window focus.</summary>
        public bool IgnoreFocus
        {
            get { return ignoreFocus; }
            set { ignoreFocus = value; UpdateAnimationState(); }
        }

        private void UpdateAnimationState()
        {
            bool onBattery = false;
            try { onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; }
            catch { }
            bool front = Visible && WindowState != FormWindowState.Minimized && (IgnoreFocus || Form.ActiveForm == this);
            Anim.SetAllowed(settings.Animations && front && !onBattery);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            UpdateAnimationState();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            UpdateAnimationState();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateAnimationState();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateAnimationState();
        }

        public void ShowValidationError(string message)
        {
            SetStatus(message, Palette.Danger, 5);
        }

        public void ExitApp()
        {
            exiting = true;
            Application.Exit();
        }

        // ===================================================================== sync

        private void ShowLayout(bool gaming)
        {
            SuspendLayout();
            gamingView.Visible = gaming;
            classicHost.Visible = !gaming;
            BackColor = gaming ? G.Back : Palette.Back;
            ResumeLayout(true);
            ApplyWindowTheme();
        }

        private void ScheduleApply()
        {
            applyTimer.Stop();
            applyTimer.Start();
        }

        private void Commit()
        {
            applyTimer.Stop();
            settings.Save();
            controller.Configure(settings);
        }

        private void ApplyNow()
        {
            Commit();
            SyncAll();
        }

        private void SyncAll()
        {
            syncing = true;
            try
            {
                trackManual.Value = settings.ManualPct;
                numManual.Value = settings.ManualPct;
                if (curveEditor.Points != settings.Curve) curveEditor.Points = settings.Curve; else curveEditor.Invalidate();
                if (curveTable.Points != settings.Curve) curveTable.Points = settings.Curve; else curveTable.RefreshFromPoints();
                cbSource.SelectedIndex = (int)settings.Source;
                numHyst.Value = settings.Hysteresis;
                numFailsafe.Value = settings.FailsafeTemp;
                chkTray.Checked = settings.CloseToTray;
                chkAutostart.Checked = autostartOn;
                chkAutostart.Enabled = !demo;
                tgClassicLayout.Checked = settings.GamingLayout;

                rbAuto.Checked = settings.Mode == ControlMode.Auto;
                rbMax.Checked = settings.Mode == ControlMode.Max;
                rbManual.Checked = settings.Mode == ControlMode.Manual;
                rbCurve.Checked = settings.Mode == ControlMode.Curve;
            }
            finally { syncing = false; }

            grpManual.Text = settings.Mode == ControlMode.Manual ? "Manuell  ● aktiv" : "Manuell";
            grpCurve.Text = settings.Mode == ControlMode.Curve
                ? "Lüfterkurve  ● aktiv"
                : "Lüfterkurve  (inaktiv – oben „Lüfterkurve“ wählen)";
            grpManual.ForeColor = settings.Mode == ControlMode.Manual ? Palette.Accent : Palette.Text;
            grpCurve.ForeColor = settings.Mode == ControlMode.Curve ? Palette.Accent : Palette.Text;

            miAuto.Checked = settings.Mode == ControlMode.Auto;
            miMax.Checked = settings.Mode == ControlMode.Max;
            miManual.Checked = settings.Mode == ControlMode.Manual;
            miCurve.Checked = settings.Mode == ControlMode.Curve;
            miManual.Text = "Manuell (" + settings.ManualPct + " %)";

            gamingView.SyncFromSettings();
        }

        private void ModeButtonChanged(object sender, EventArgs e)
        {
            var rb = (RadioButton)sender;
            rb.ForeColor = rb.Checked ? Color.White : Palette.Text;
            if (syncing || !rb.Checked) return;
            SetMode((ControlMode)rb.Tag);
        }

        // ===================================================================== window theme (dark title bar)

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWindowTheme();
        }

        private static int ColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        private void ApplyWindowTheme()
        {
            if (!IsHandleCreated) return;
            bool dark = settings.GamingLayout;
            try
            {
                int v = dark ? 1 : 0;
                DwmSetWindowAttribute(Handle, 20, ref v, 4);                      // immersive dark mode
                int caption = dark ? ColorRef(Color.FromArgb(14, 15, 18)) : -1;   // -1 = system default
                DwmSetWindowAttribute(Handle, 35, ref caption, 4);
                int border = dark ? ColorRef(G.AccentDeep) : -1;
                DwmSetWindowAttribute(Handle, 34, ref border, 4);
                int text = dark ? ColorRef(G.Text) : -1;
                DwmSetWindowAttribute(Handle, 36, ref text, 4);
                SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37);              // redraw the frame
            }
            catch { }
        }

        // ===================================================================== live data

        private void OnSnapshot(Snapshot s)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action<Snapshot>(ShowSnapshot), s); }
            catch (InvalidOperationException) { }   // includes ObjectDisposedException
        }

        private void ShowSnapshot(Snapshot s)
        {
            if (IsDisposed) return;
            if (s.Error != null)
            {
                SetStatus("Fehler beim Zugriff auf den Lüfter-Controller: " + s.Error, Palette.Danger, 0);
                UpdateTray(s);
                return;
            }

            string cpuW = Fmt.Watts(s.CpuWatts);
            tileCpu.SetValue(s.CpuTemp + " °C", cpuW != null ? "Prozessor · Leistung " + cpuW : "Prozessor");
            string gpuW = Fmt.WattsOf(s.GpuWatts, s.GpuLimitWatts, " von ");
            tileGpu.SetValue(s.GpuTemp > 0 ? s.GpuTemp + " °C" : "aus",
                s.GpuTemp <= 0 ? "Grafikkarte schläft (spart Strom)" : gpuW != null ? "aktiv · Leistung " + gpuW : "Grafikkarte aktiv");
            tileSys.SetValue(s.SysTemp + " °C", "Mainboard / Gehäuse");
            tileFan.SetValue(s.Rpm.ToString("N0") + " U/min", FanShort(s));
            graph.Add(s.CpuTemp, s.GpuTemp, s.SysTemp, s.Rpm);

            float input;
            if (!double.IsNaN(s.CurveInput)) input = (float)s.CurveInput;
            else if (settings.Source == CurveSource.Cpu || s.GpuTemp <= 0) input = s.CpuTemp;
            else if (settings.Source == CurveSource.Gpu) input = s.GpuTemp;
            else input = Math.Max(s.CpuTemp, s.GpuTemp);
            curveEditor.SetLive(input, s.Mode == ControlMode.Curve && !s.Failsafe ? s.TargetPct : -1);
            gamingView.ShowSnapshot(s, input);

            if (s.Failsafe)
                SetStatus("⚠ Notfall-Maximum aktiv: Grenze von " + settings.FailsafeTemp + " °C erreicht. Lüfter läuft auf Maximum, bis die Temperatur 8 °C darunter liegt.", Palette.Danger, 0);
            else
                SetStatus((ViewOnly ? "Nur-Anzeige-Modus (nicht getestetes Modell) · " : "") + StatusText(s), Palette.Text, 0);
            UpdateTray(s);
        }

        private static string FanShort(Snapshot s)
        {
            if (s.Failsafe) return "NOTFALL: Maximum";
            switch (s.Mode)
            {
                case ControlMode.Max: return "Maximum";
                case ControlMode.Manual: return "Manuell · Ziel " + s.TargetPct + " %";
                case ControlMode.Curve: return "Kurve · Ziel " + s.TargetPct + " %";
                default: return s.Untouched ? "Acer-Steuerung" : "Automatik";
            }
        }

        private static string StatusText(Snapshot s)
        {
            switch (s.Mode)
            {
                case ControlMode.Max: return "Lüfter läuft auf Maximum.";
                case ControlMode.Manual: return "Manuell: Lüfter fest auf " + s.TargetPct + " %.";
                case ControlMode.Curve:
                    return "Lüfterkurve: " + Math.Round(s.CurveInput) + " °C → " + s.TargetPct + " %.";
                default:
                    return s.Untouched
                        ? "Automatisch: Der Laptop regelt den Lüfter (Acer-Profil, von dieser App unverändert)."
                        : "Automatisch: Der Laptop regelt den Lüfter selbst.";
            }
        }

        private void SetStatus(string text, Color color, int holdSeconds)
        {
            if (holdSeconds == 0 && DateTime.UtcNow < statusHoldUntil) return;
            statusLabel.Text = text;
            statusLabel.ForeColor = color;
            gamingView.SetStatus(text, color == Palette.Danger);
            if (holdSeconds > 0) statusHoldUntil = DateTime.UtcNow.AddSeconds(holdSeconds);
        }

        // ===================================================================== tray icon

        private void UpdateTray(Snapshot s)
        {
            int t = s.Error != null ? -1 : s.CpuTemp;
            string key = t + "|" + s.Failsafe;
            if (key != lastIconKey)
            {
                lastIconKey = key;
                IntPtr oldHandle = trayIconHandle;
                IntPtr newHandle;
                trayIcon = RenderTrayIcon(t, s.Failsafe, out newHandle);
                trayIconHandle = newHandle;
                tray.Icon = trayIcon;
                if (oldHandle != IntPtr.Zero) DestroyIcon(oldHandle);
            }

            string tip;
            if (s.Error != null) tip = "X14 Fan Control – Fehler";
            else
            {
                string mode = s.Failsafe ? "NOTFALL" :
                              s.Mode == ControlMode.Curve ? "Kurve " + s.TargetPct + "%" :
                              s.Mode == ControlMode.Manual ? "Manuell " + s.TargetPct + "%" :
                              s.Mode == ControlMode.Max ? "Max" : "Auto";
                tip = "CPU " + s.CpuTemp + "°C · GPU " + (s.GpuTemp > 0 ? s.GpuTemp + "°C" : "aus") + "\n" +
                      s.Rpm + " U/min · " + mode;
            }
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            tray.Text = tip;
        }

        private static Color TempColor(int t, bool alarm)
        {
            if (alarm || t >= 85) return Palette.Danger;
            if (t < 0) return Palette.Sys;
            if (t < 60) return Palette.Gpu;
            if (t < 75) return Color.FromArgb(230, 150, 0);
            return Palette.Cpu;
        }

        private static GraphicsPath RoundedRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static Font FitFont(Graphics g, string text, float maxW, float px)
        {
            while (px > 6f)
            {
                var f = new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel);
                if (g.MeasureString(text, f, PointF.Empty, StringFormat.GenericTypographic).Width <= maxW) return f;
                f.Dispose();
                px -= 0.5f;
            }
            return new Font("Segoe UI", 6f, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public static Icon RenderTrayIcon(int temp, bool alarm, out IntPtr handle)
        {
            Size sz = SystemInformation.SmallIconSize;
            using (var bmp = new Bitmap(sz.Width, sz.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);
                    using (GraphicsPath path = RoundedRect(new RectangleF(0, 0, sz.Width, sz.Height), sz.Width * 0.2f))
                    using (var b = new SolidBrush(TempColor(temp, alarm)))
                        g.FillPath(b, path);
                    string text = temp < 0 ? "?" : Math.Min(temp, 99).ToString();
                    using (Font f = FitFont(g, text, sz.Width * 0.98f, sz.Height * 0.84f))
                    using (var sf = new StringFormat(StringFormat.GenericTypographic))
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(text, f, Brushes.White, new RectangleF(0, sz.Height * 0.03f, sz.Width, sz.Height), sf);
                    }
                }
                handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        private static Icon RenderAppIcon(int size, out IntPtr handle)
        {
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (GraphicsPath path = RoundedRect(new RectangleF(0, 0, size, size), size * 0.22f))
                    using (var b = new SolidBrush(Palette.Accent))
                        g.FillPath(b, path);
                    float c = size / 2f;
                    using (var w = new SolidBrush(Color.White))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            GraphicsState st = g.Save();
                            g.TranslateTransform(c, c);
                            g.RotateTransform(i * 120f + 15f);
                            g.FillEllipse(w, -size * 0.13f, -size * 0.42f, size * 0.26f, size * 0.38f);
                            g.Restore(st);
                        }
                        float hub = size * 0.11f;
                        using (var hb = new SolidBrush(Palette.Accent)) g.FillEllipse(hb, c - hub, c - hub, hub * 2, hub * 2);
                    }
                }
                handle = bmp.GetHicon();
                return Icon.FromHandle(handle);
            }
        }

        // ===================================================================== window / lifetime

        protected override void SetVisibleCore(bool value)
        {
            if (!allowVisible)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        public void ShowFromTray()
        {
            allowVisible = true;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing && settings.CloseToTray)
            {
                e.Cancel = true;
                Hide();
                if (!balloonShown)
                {
                    balloonShown = true;
                    tray.ShowBalloonTip(4000, "X14 Fan Control läuft weiter",
                        "Die Lüftersteuerung bleibt im Infobereich aktiv. Rechtsklick auf das Symbol → Beenden.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) controller.ForceReapply();
            if (e.Mode == PowerModes.StatusChange) BeginInvoke(new Action(UpdateAnimationState));
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            controller.Shutdown();
        }

        /// <summary>Demo/test helper: renders the window and tray icon to PNG files.</summary>
        public void SaveSnapshot(string path)
        {
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(path, ImageFormat.Png);
            }
            var sb = new System.Text.StringBuilder();
            DumpBounds(this, 0, sb);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_layout.txt"), sb.ToString());
            if (trayIcon != null)
            {
                using (Bitmap b = trayIcon.ToBitmap())
                    b.Save(Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_tray.png"), ImageFormat.Png);
            }
        }

        private static void DumpBounds(Control c, int depth, System.Text.StringBuilder sb)
        {
            if (!c.Visible && depth > 0) return;
            sb.Append(new string(' ', depth * 2)).Append(c.GetType().Name).Append(" '").Append(c.Text.Replace("\n", " "))
              .Append("' ").Append(c.Bounds).AppendLine();
            foreach (Control child in c.Controls) DumpBounds(child, depth + 1, sb);
        }

        public void SelectCurvePoint(int i)
        {
            curveEditor.SelectedIndex = i;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                controller.Updated -= OnSnapshot;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                SystemEvents.SessionEnding -= OnSessionEnding;
                if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
                applyTimer.Dispose();
                if (trayIconHandle != IntPtr.Zero) { DestroyIcon(trayIconHandle); trayIconHandle = IntPtr.Zero; }
                if (appIconHandle != IntPtr.Zero) { DestroyIcon(appIconHandle); appIconHandle = IntPtr.Zero; }
            }
            base.Dispose(disposing);
        }
    }
}
