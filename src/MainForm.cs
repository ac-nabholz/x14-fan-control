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

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        private readonly FanController controller;
        private readonly AppSettings settings;
        private readonly bool demo;
        private bool allowVisible, exiting, balloonShown, syncing, autostartOn;

        public const string ProjectUrl = "https://github.com/ac-nabholz/x14-fan-control";

        private NotifyIcon tray;
        private ToolStripMenuItem miAuto, miMax, miManual, miCurve;
        private ToolStripMenuItem[] miProfiles, mProfiles;
        private RadioButton[] rbProfiles;

        // menu bar (both layouts)
        private MenuStrip menuBar;
        private ToolStripMenuItem mAuto, mMax, mManual, mCurve, mClassicBright, mClassicDark, mGamingBlue, mGamingRed, mFantasy, mAnim, mAutostart, mTray;
        private ToolStripMenuItem[] mLangs;
        private Icon appIcon, trayIcon;
        private IntPtr appIconHandle, trayIconHandle;
        private string lastIconKey;

        // classic layout
        private Panel classicHost;
        private ValueTile tileCpu, tileGpu, tileSys, tileFan;
        private HistoryGraph graph;
        private RadioButton rbAuto, rbMax, rbManual, rbCurve;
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

        // forest layout
        private ForestView forestView;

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
            Palette.SetDark(settings.ClassicDark);

            appIcon = RenderAppIcon(32, out appIconHandle);

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9F);
            Text = WindowTitle();
            Icon = appIcon;
            BackColor = Palette.Back;
            ClientSize = new Size(1100, 814);
            MinimumSize = new Size(960, 744);
            StartPosition = FormStartPosition.CenterScreen;

            BuildViews();
            AddViews();
            BuildTray();

            ResumeLayout(false);
            PerformLayout();
            FixNumericMargins();

            applyTimer = new System.Windows.Forms.Timer { Interval = 250 };
            applyTimer.Tick += delegate { applyTimer.Stop(); Commit(); };

            ShowLayout(settings.Layout);
            SyncAll();

            controller.Updated += OnSnapshot;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionEnding += OnSessionEnding;

            if (!IsHandleCreated) CreateHandle();
        }

        private string WindowTitle()
        {
            return "X14 Fan Control – Swift X 14" + (demo ? "  (" + L.T("Demo mode, simulated values") + ")" : "");
        }

        /// <summary>Creates both layouts and the menu bar in the current language (not yet added to the window).</summary>
        private void BuildViews()
        {
            classicHost = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Back };
            BuildClassicLayout();
            gamingView = new GamingView(this) { Dock = DockStyle.Fill, Visible = false };
            forestView = new ForestView(this) { Dock = DockStyle.Fill, Visible = false };
            menuBar = BuildMenu();
        }

        private void AddViews()
        {
            // Docking order: the control added last is placed first (the menu bar on top).
            Controls.Add(forestView);
            Controls.Add(gamingView);
            Controls.Add(classicHost);
            Controls.Add(menuBar);
            MainMenuStrip = menuBar;
        }

        /// <summary>
        /// WinForms (.NET Framework) scales NumericUpDown margins several times on high-DPI screens:
        /// reset them after auto-scaling.
        /// </summary>
        private void FixNumericMargins()
        {
            float k = CurrentAutoScaleDimensions.Width / 96f;
            numManual.Margin = new Padding((int)(3 * k), (int)(2 * k), (int)(3 * k), 0);
            numHyst.Margin = new Padding((int)(3 * k), (int)(4 * k), (int)(3 * k), 0);
            numFailsafe.Margin = new Padding((int)(3 * k), (int)(4 * k), (int)(3 * k), 0);
        }

        // ===================================================================== language

        public void SetLanguage(string code)
        {
            if (!L.IsSupported(code) || code == L.Code) return;
            // Rebuild after the menu that was clicked has closed (it is replaced as well).
            BeginInvoke(new Action(delegate { ApplyLanguage(code); }));
        }

        /// <summary>Switches the language without a restart: both layouts and the menus are built again.</summary>
        private void ApplyLanguage(string code)
        {
            settings.Language = code;
            settings.Save();
            L.Set(code);
            RebuildViews();
        }

        /// <summary>Builds all layouts and the menus again (new language or new classic colours).</summary>
        private void RebuildViews()
        {
            Panel oldClassic = classicHost;
            GamingView oldGaming = gamingView;
            ForestView oldForest = forestView;
            MenuStrip oldMenu = menuBar;
            HistoryGraph oldGraph = graph;

            SuspendLayout();
            BuildViews();
            graph.CopyFrom(oldGraph);
            gamingView.Graph.CopyFrom(oldGaming.Graph);
            forestView.Graph.CopyFrom(oldForest.Graph);

            // Controls added after the window was auto-scaled are not scaled by WinForms.
            float k = CurrentAutoScaleDimensions.Width / 96f;
            if (Math.Abs(k - 1f) > 0.01f)
            {
                var f = new SizeF(k, k);
                classicHost.Scale(f);
                gamingView.Scale(f);
                menuBar.Scale(f);
                // the forest view places its children itself, in screen pixels
            }

            Controls.Remove(oldMenu);
            Controls.Remove(oldClassic);
            Controls.Remove(oldGaming);
            Controls.Remove(oldForest);
            AddViews();
            ResumeLayout(true);
            FixNumericMargins();

            oldMenu.Dispose();
            oldClassic.Dispose();
            oldGaming.Dispose();
            oldForest.Dispose();
            Anim.Prune();

            ContextMenuStrip oldTrayMenu = tray.ContextMenuStrip;
            tray.ContextMenuStrip = BuildTrayMenu();
            if (oldTrayMenu != null) oldTrayMenu.Dispose();

            Text = WindowTitle();
            statusHoldUntil = DateTime.MinValue;
            statusLabel.Text = L.T("Starting…");
            ShowLayout(settings.Layout);
            SyncAll();
        }

        // ===================================================================== menu bar

        private static ToolStripMenuItem Item(string text, EventHandler click)
        {
            return new ToolStripMenuItem(text, null, click);
        }

        /// <summary>"Curve profile ▸ Profile 1–4" for the menu bar and the tray menu.</summary>
        private ToolStripMenuItem ProfileMenu(out ToolStripMenuItem[] items)
        {
            var menu = new ToolStripMenuItem(L.T("Curve profile"));
            items = new ToolStripMenuItem[FanCurve.Profiles];
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                items[i] = new ToolStripMenuItem(L.T("Profile") + " " + (i + 1), null, delegate { SetProfile(index); });
                menu.DropDownItems.Add(items[i]);
            }
            return menu;
        }

        private MenuStrip BuildMenu()
        {
            var ms = new MenuStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(8, 2, 0, 2) };

            var file = new ToolStripMenuItem(L.T("File"));
            file.DropDownItems.AddRange(new ToolStripItem[]
            {
                Item(L.T("Hide to notification area"), delegate { allowVisible = false; Hide(); }),
                new ToolStripSeparator(),
                Item(L.T("Exit"), delegate { ExitApp(); })
            });

            var fan = new ToolStripMenuItem(L.T("Fan"));
            mAuto = Item(L.T("Automatic (Acer)"), delegate { SetMode(ControlMode.Auto); });
            mMax = Item(L.T("Maximum"), delegate { SetMode(ControlMode.Max); });
            mManual = Item(L.T("Manual"), delegate { SetMode(ControlMode.Manual); });
            mCurve = Item(L.T("Fan curve"), delegate { SetMode(ControlMode.Curve); });
            fan.DropDownItems.AddRange(new ToolStripItem[]
            {
                mAuto, mMax, mManual, mCurve, ProfileMenu(out mProfiles), new ToolStripSeparator(),
                Item(L.T("Reset curve to default"), delegate { ResetCurve(); })
            });

            var view = new ToolStripMenuItem(L.T("Layout"));
            mClassicBright = Item(L.T("Classic Bright"), delegate { SetDesign(ViewLayout.Classic, false); });
            mClassicDark = Item(L.T("Classic Dark"), delegate { SetDesign(ViewLayout.Classic, true); });
            mGamingBlue = Item(L.T("Gaming Blue"), delegate { SetDesign(ViewLayout.Gaming, false); });
            mGamingRed = Item(L.T("Gaming Red"), delegate { SetDesign(ViewLayout.Gaming, true); });
            mFantasy = Item(L.T("Fantasy"), delegate { SetDesign(ViewLayout.Forest, false); });
            view.DropDownItems.AddRange(new ToolStripItem[] { mClassicBright, mClassicDark, mGamingBlue, mGamingRed, mFantasy });
            mAnim = Item(L.T("Animations"), delegate { SetAnimations(!settings.Animations); });

            var options = new ToolStripMenuItem(L.T("Settings"));
            var lang = new ToolStripMenuItem(L.T("Language"));
            mLangs = new ToolStripMenuItem[L.Codes.Length];
            for (int i = 0; i < L.Codes.Length; i++)
            {
                string code = L.Codes[i];
                mLangs[i] = Item(L.NativeNames[i], delegate { SetLanguage(code); });
                mLangs[i].Checked = code == L.Code;
                lang.DropDownItems.Add(mLangs[i]);
            }
            mAutostart = Item(L.T("Start with Windows"), delegate { SetAutostart(!autostartOn); });
            mTray = Item(L.T("Close → notification area"), delegate { SetCloseToTray(!settings.CloseToTray); });
            options.DropDownItems.AddRange(new ToolStripItem[] { lang, new ToolStripSeparator(), mAutostart, mTray, mAnim });

            var help = new ToolStripMenuItem(L.T("Help"));
            help.DropDownItems.AddRange(new ToolStripItem[]
            {
                Item(L.T("Project page on GitHub"), delegate { OpenUrl(ProjectUrl); }),
                Item(L.T("Check for updates"), delegate { OpenUrl(ProjectUrl + "/releases"); }),
                Item(L.T("Report a problem"), delegate { OpenUrl(ProjectUrl + "/issues"); }),
                new ToolStripSeparator(),
                Item(L.T("About X14 Fan Control"), delegate { ShowAbout(); })
            });

            ms.Items.AddRange(new ToolStripItem[] { file, fan, view, options, help });
            return ms;
        }

        /// <summary>
        /// Opens a web page. This program runs as administrator; starting the browser directly would give it
        /// admin rights too. explorer.exe hands the address to the user's normal (unelevated) desktop instead.
        /// </summary>
        private static void OpenUrl(string url)
        {
            if (!url.StartsWith(ProjectUrl, StringComparison.Ordinal)) return;
            try
            {
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                System.Diagnostics.Process.Start(explorer, "\"" + url + "\"");
            }
            catch { }
        }

        private void ShowAbout()
        {
            MessageBox.Show(this, L.F("Version {0}\n\nFan control and temperature monitor for the Acer Swift X 14 (SFX14-71G).\nFree and open source (MIT License). Not affiliated with Acer.\n\nUse at your own risk.",
                                      Application.ProductVersion) + "\n\n" + ProjectUrl,
                            L.T("About X14 Fan Control"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ApplyMenuTheme()
        {
            if (menuBar == null) return;
            ViewLayout v = settings.Layout;
            menuBar.Renderer = new MenuRenderer(v);
            menuBar.BackColor = v == ViewLayout.Forest ? Skin.Bar : v == ViewLayout.Gaming ? G.Back : Palette.Panel;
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
            tileSys = new ValueTile(L.T("System"), Palette.Sys);
            tileFan = new ValueTile(L.T("Fan"), Palette.Fan);
            ValueTile[] all = { tileCpu, tileGpu, tileSys, tileFan };
            for (int i = 0; i < all.Length; i++)
            {
                all[i].Dock = DockStyle.Fill;
                all[i].Margin = new Padding(i == 0 ? 0 : 5, 0, i == all.Length - 1 ? 0 : 5, 0);
                tiles.Controls.Add(all[i], i, 0);
            }

            // ---- history graph
            graph = new HistoryGraph { Dock = DockStyle.Top, Height = 170 };

            // ---- mode buttons
            var modeRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
            var modeLabel = MakeLabel(L.Colon("Fan mode"), 9);
            modeLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            modeRow.Controls.Add(modeLabel);
            rbAuto = MakeModeButton(L.T("Automatic (Acer)"), ControlMode.Auto);
            rbMax = MakeModeButton(L.T("Maximum"), ControlMode.Max);
            rbManual = MakeModeButton(L.T("Manual (fixed %)"), ControlMode.Manual);
            rbCurve = MakeModeButton(L.T("Fan curve"), ControlMode.Curve);
            modeRow.Controls.AddRange(new Control[] { rbAuto, rbMax, rbManual, rbCurve });

            // ---- settings row (bottom)
            var settingsRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            cbSource = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            cbSource.Items.AddRange(new object[] { L.T("Hottest value (CPU / GPU)"), L.T("CPU only"), L.T("GPU only") });
            cbSource.SelectedIndexChanged += delegate { if (syncing) return; settings.Source = (CurveSource)cbSource.SelectedIndex; OptionsChanged(); };
            numHyst = new NumericUpDown { Minimum = 0, Maximum = 10, Width = 48 };
            numHyst.ValueChanged += delegate { if (syncing) return; settings.Hysteresis = (int)numHyst.Value; OptionsChanged(); };
            numFailsafe = new NumericUpDown { Minimum = 70, Maximum = 100, Width = 54 };
            numFailsafe.ValueChanged += delegate { if (syncing) return; settings.FailsafeTemp = (int)numFailsafe.Value; OptionsChanged(); };
            chkTray = new CheckBox { Text = L.T("Close → notification area"), AutoSize = true, Margin = new Padding(18, 6, 3, 0) };
            chkTray.CheckedChanged += delegate { if (!syncing) SetCloseToTray(chkTray.Checked); };
            chkAutostart = new CheckBox { Text = L.T("Start with Windows"), AutoSize = true, Margin = new Padding(12, 6, 3, 0) };
            chkAutostart.CheckedChanged += delegate { if (!syncing) SetAutostart(chkAutostart.Checked); };
            var btnExit = new Button { Text = L.T("Exit"), AutoSize = true, MinimumSize = new Size(90, 27), Height = 27, Margin = new Padding(18, 2, 0, 0) };
            btnExit.Click += delegate { ExitApp(); };

            var lblHyst = MakeLabel(L.Colon("Hysteresis"), 6); lblHyst.Margin = new Padding(16, 6, 3, 0);
            var lblFail = MakeLabel(L.Colon("Emergency maximum from"), 6); lblFail.Margin = new Padding(16, 6, 3, 0);
            settingsRow.Controls.AddRange(new Control[]
            {
                MakeLabel(L.Colon("Curve follows"), 6), cbSource,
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

            var status = new StatusStrip { SizingGrip = false, BackColor = Palette.Panel };
            if (Palette.Dark) status.RenderMode = ToolStripRenderMode.System;   // plain BackColor, no light gradient
            statusLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft, Text = L.T("Starting…") };
            status.Items.Add(statusLabel);

            classicHost.Controls.Add(body);
            classicHost.Controls.Add(status);
            if (Palette.Dark) DarkenClassic(classicHost);
        }

        /// <summary>Classic Dark: standard Windows controls in the dark colours.</summary>
        private static void DarkenClassic(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c is NumericUpDown || c is TextBox)
                {
                    c.BackColor = Palette.Field;
                    c.ForeColor = Palette.Text;
                    if (c is NumericUpDown) ((NumericUpDown)c).BorderStyle = BorderStyle.FixedSingle;
                }
                else if (c is ComboBox)
                {
                    // the dark Windows style for combo boxes (as in the file dialogs); the list uses BackColor
                    var cb = (ComboBox)c;
                    cb.BackColor = Palette.Field;
                    cb.ForeColor = Palette.Text;
                    cb.HandleCreated += delegate { try { SetWindowTheme(cb.Handle, "DarkMode_CFD", null); } catch { } };
                }
                else if (c is Button)
                {
                    var b = (Button)c;
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = Palette.Field;
                    b.ForeColor = Palette.Text;
                    b.FlatAppearance.BorderColor = Palette.ButtonBorder;
                    b.FlatAppearance.MouseOverBackColor = Palette.Hover;
                }
                else if (c is CheckBox)
                    c.ForeColor = Palette.Text;
                else if (c is TrackBar)
                    c.BackColor = Palette.Back;
                DarkenClassic(c);
            }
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
                AutoSize = true,
                MinimumSize = new Size(150, 34),
                Padding = new Padding(8, 0, 8, 0),
                Margin = new Padding(8, 0, 0, 0),
                BackColor = Palette.Panel,
                ForeColor = Palette.Text,
                Cursor = Cursors.Hand
            };
            rb.FlatAppearance.BorderColor = Palette.ButtonBorder;
            rb.FlatAppearance.MouseOverBackColor = Palette.Hover;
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

            flow.Controls.Add(MakeLabel(L.Colon("Fan speed in percent"), 6));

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
                AutoSize = false, Width = 268, Height = 112, ForeColor = Palette.Muted, Margin = new Padding(3, 10, 0, 0),
                Text = L.T("Keyboard: type a number + Enter, ↑/↓ in the field = ±1 %.\nOn the slider: ←/→ = ±1 %, PgUp/PgDn = ±5 %.\nAny change here switches to “Manual”.")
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
            var bAdd = new Button { Text = L.T("+ Point"), AutoSize = true, MinimumSize = new Size(64, 27), Height = 27, Margin = new Padding(0, 0, 4, 4) };
            var bDel = new Button { Text = L.T("– Point"), AutoSize = true, MinimumSize = new Size(64, 27), Height = 27, Margin = new Padding(0, 0, 4, 4) };
            var bDef = new Button { Text = L.T("Default"), AutoSize = true, MinimumSize = new Size(68, 27), Height = 27, Margin = new Padding(0, 0, 0, 4) };
            bAdd.Click += delegate { curveEditor.AddPoint(); };
            bDel.Click += delegate { curveEditor.RemoveSelected(); };
            bDef.Click += delegate { ResetCurve(); };
            buttons.Controls.AddRange(new Control[] { bAdd, bDel, bDef });

            var gridHint = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 44, ForeColor = Palette.Muted, Padding = new Padding(0, 6, 0, 0),
                Text = L.T("Type values, Enter applies.")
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
                Dock = DockStyle.Bottom, AutoSize = false, Height = 72, ForeColor = Palette.Muted, Padding = new Padding(0, 6, 0, 0),
                Text = L.T("Mouse: drag a point · double-click = new point · right-click = delete\nKeyboard (click the chart first): ←/→ = °C, ↑/↓ = % (Shift: ±5) · Ctrl+←/→ = select point · Del / Ins")
            };
            editorPanel.Controls.Add(curveEditor);
            editorPanel.Controls.Add(editorHint);

            inner.Controls.Add(editorPanel);
            inner.Controls.Add(right);

            // ---- profile choice (top, over the whole width)
            var profileRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(0, 2, 0, 8) };
            profileRow.Controls.Add(MakeLabel(L.Colon("Curve profile"), 5));
            rbProfiles = new RadioButton[FanCurve.Profiles];
            for (int i = 0; i < rbProfiles.Length; i++)
            {
                int index = i;
                var rb = new RadioButton
                {
                    Text = (i + 1).ToString(), Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleCenter, Size = new Size(40, 26), Margin = new Padding(i == 0 ? 6 : 4, 0, 0, 0),
                    BackColor = Palette.Panel, ForeColor = Palette.Text, Cursor = Cursors.Hand
                };
                rb.FlatAppearance.BorderColor = Palette.ButtonBorder;
                rb.FlatAppearance.CheckedBackColor = Palette.Accent;
                rb.FlatAppearance.MouseOverBackColor = Palette.Hover;
                rb.CheckedChanged += delegate
                {
                    rb.ForeColor = rb.Checked ? Color.White : Palette.Text;
                    if (!syncing && rb.Checked) SetProfile(index);
                };
                rbProfiles[i] = rb;
                profileRow.Controls.Add(rb);
            }
            // the chart column is too narrow for the hint in some languages: show it as a tooltip
            var profileTip = new ToolTip();
            classicHost.Disposed += delegate { profileTip.Dispose(); };   // the layout is rebuilt on a language change
            foreach (RadioButton rb in rbProfiles) profileTip.SetToolTip(rb, L.T("Choosing a profile switches to the fan curve."));
            editorPanel.Controls.Add(profileRow);   // over the chart only: the table keeps its height
            grpCurve.Controls.Add(inner);
        }

        private void BuildTray()
        {
            tray = new NotifyIcon { ContextMenuStrip = BuildTrayMenu(), Text = "X14 Fan Control", Icon = appIcon, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        }

        private ContextMenuStrip BuildTrayMenu()
        {
            var menu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem(L.T("Open"), null, delegate { ShowFromTray(); });
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miAuto = new ToolStripMenuItem(L.T("Automatic (Acer)"), null, delegate { SetMode(ControlMode.Auto); });
            miMax = new ToolStripMenuItem(L.T("Maximum"), null, delegate { SetMode(ControlMode.Max); });
            miManual = new ToolStripMenuItem(L.T("Manual"), null, delegate { SetMode(ControlMode.Manual); });
            miCurve = new ToolStripMenuItem(L.T("Fan curve"), null, delegate { SetMode(ControlMode.Curve); });
            var miExit = new ToolStripMenuItem(L.T("Exit"), null, delegate { ExitApp(); });
            menu.Items.AddRange(new ToolStripItem[]
            {
                miOpen, new ToolStripSeparator(), miAuto, miMax, miManual, miCurve, ProfileMenu(out miProfiles), new ToolStripSeparator(), miExit
            });
            return menu;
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
                SetStatus(L.T("View-only mode: on this (untested) model the app does not control the fan."), Palette.Danger, 5);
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
            forestView.RefreshCurve();
            ScheduleApply();
        }

        public void ResetCurve()
        {
            settings.Curve = FanCurve.Default(settings.Profile);
            SyncAll();
            ScheduleApply();
        }

        /// <summary>Switches to another curve profile (0–3) and turns the fan curve on.</summary>
        public void SetProfile(int index)
        {
            if (index < 0 || index >= FanCurve.Profiles) return;
            settings.Profile = index;
            if (settings.Mode != ControlMode.Curve) SetMode(ControlMode.Curve);
            else ApplyNow();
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
                    ? L.F("Autostart set up: the protected copy in {0} starts when you sign in.", Autostart.InstallDir)
                    : L.T("Autostart removed."), Palette.Text, 5);
            }
            catch (Exception ex)
            {
                ok = false;
                MessageBox.Show(this, L.T("Could not change autostart:") + "\n\n" + ex.Message, "X14 Fan Control",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            SyncAll();
            return ok;
        }

        /// <summary>Shows a layout in its current colours.</summary>
        public void SetView(ViewLayout layout)
        {
            SetDesign(layout, layout == ViewLayout.Classic ? settings.ClassicDark : layout == ViewLayout.Gaming && settings.AccentRed);
        }

        /// <summary>
        /// The five designs of the Layout menu. alt = dark colours (classic) or red accent (gaming).
        /// </summary>
        public void SetDesign(ViewLayout layout, bool alt)
        {
            bool newClassic = layout == ViewLayout.Classic && alt != settings.ClassicDark;
            bool newAccent = layout == ViewLayout.Gaming && alt != settings.AccentRed;
            if (layout == ViewLayout.Classic) settings.ClassicDark = alt;
            if (layout == ViewLayout.Gaming) settings.AccentRed = alt;
            settings.Layout = layout;
            settings.Save();

            if (newAccent)
            {
                G.SetAccent(alt);
                gamingView.ApplyAccent();
            }
            if (newClassic)
            {
                // the classic layout takes its colours when it is built: build it again,
                // after the menu that was clicked has closed (the menu is replaced as well)
                Palette.SetDark(alt);
                BeginInvoke(new Action(RebuildViews));
                return;
            }
            ShowLayout(layout);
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

        private void ShowLayout(ViewLayout layout)
        {
            SuspendLayout();
            gamingView.Visible = layout == ViewLayout.Gaming;
            forestView.Visible = layout == ViewLayout.Forest;
            classicHost.Visible = layout == ViewLayout.Classic;
            BackColor = layout == ViewLayout.Forest ? Skin.Inset : layout == ViewLayout.Gaming ? G.Back : Palette.Back;
            ApplyMenuTheme();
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

                rbAuto.Checked = settings.Mode == ControlMode.Auto;
                rbMax.Checked = settings.Mode == ControlMode.Max;
                rbManual.Checked = settings.Mode == ControlMode.Manual;
                rbCurve.Checked = settings.Mode == ControlMode.Curve;
                for (int i = 0; i < rbProfiles.Length; i++) rbProfiles[i].Checked = settings.Profile == i;
            }
            finally { syncing = false; }

            grpManual.Text = L.T("Manual") + (settings.Mode == ControlMode.Manual ? "  ● " + L.T("active") : "");
            grpCurve.Text = L.T("Fan curve") + (settings.Mode == ControlMode.Curve
                ? "  ● " + L.T("active")
                : "  (" + L.T("inactive – choose “Fan curve” above") + ")");
            grpManual.ForeColor = settings.Mode == ControlMode.Manual ? Palette.Accent : Palette.Text;
            grpCurve.ForeColor = settings.Mode == ControlMode.Curve ? Palette.Accent : Palette.Text;

            miAuto.Checked = settings.Mode == ControlMode.Auto;
            miMax.Checked = settings.Mode == ControlMode.Max;
            miManual.Checked = settings.Mode == ControlMode.Manual;
            miCurve.Checked = settings.Mode == ControlMode.Curve;
            miManual.Text = L.F("Manual ({0} %)", settings.ManualPct);
            mManual.Text = L.F("Manual ({0} %)", settings.ManualPct);
            mAuto.Checked = settings.Mode == ControlMode.Auto;
            mMax.Checked = settings.Mode == ControlMode.Max;
            mManual.Checked = settings.Mode == ControlMode.Manual;
            mCurve.Checked = settings.Mode == ControlMode.Curve;
            for (int i = 0; i < FanCurve.Profiles; i++)
            {
                mProfiles[i].Checked = miProfiles[i].Checked = settings.Profile == i;
            }
            mClassicBright.Checked = settings.Layout == ViewLayout.Classic && !settings.ClassicDark;
            mClassicDark.Checked = settings.Layout == ViewLayout.Classic && settings.ClassicDark;
            mGamingBlue.Checked = settings.Layout == ViewLayout.Gaming && !settings.AccentRed;
            mGamingRed.Checked = settings.Layout == ViewLayout.Gaming && settings.AccentRed;
            mFantasy.Checked = settings.Layout == ViewLayout.Forest;
            mAnim.Checked = settings.Animations;
            mAutostart.Checked = autostartOn;
            mAutostart.Enabled = !demo;
            mTray.Checked = settings.CloseToTray;

            gamingView.SyncFromSettings();
            forestView.SyncFromSettings();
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
            bool forest = settings.Layout == ViewLayout.Forest;
            bool gaming = settings.Layout == ViewLayout.Gaming;
            bool classicDark = settings.Layout == ViewLayout.Classic && Palette.Dark;
            try
            {
                int v = forest || gaming || classicDark ? 1 : 0;
                DwmSetWindowAttribute(Handle, 20, ref v, 4);                      // immersive dark mode
                int caption = forest ? ColorRef(Skin.Bar) : gaming ? ColorRef(Color.FromArgb(14, 15, 18))
                            : classicDark ? ColorRef(Palette.Panel) : -1;      // -1 = system default
                DwmSetWindowAttribute(Handle, 35, ref caption, 4);
                int border = forest ? ColorRef(Skin.Wood) : gaming ? ColorRef(G.AccentDeep) : classicDark ? ColorRef(Palette.Border) : -1;
                DwmSetWindowAttribute(Handle, 34, ref border, 4);
                int text = forest ? ColorRef(Skin.Text) : gaming ? ColorRef(G.Text) : classicDark ? ColorRef(Palette.Text) : -1;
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
                SetStatus(L.T("Error accessing the fan controller:") + " " + s.Error, Palette.Danger, 0);
                UpdateTray(s);
                return;
            }

            string cpuW = Fmt.Watts(s.CpuWatts);
            tileCpu.SetValue(s.CpuTemp + " °C", cpuW != null ? L.T("Processor") + " · " + L.T("Power") + " " + cpuW : L.T("Processor"));
            string gpuW = Fmt.WattsOf(s.GpuWatts, s.GpuLimitWatts, " " + L.T("of") + " ");
            tileGpu.SetValue(s.GpuTemp > 0 ? s.GpuTemp + " °C" : L.T("off"),
                s.GpuTemp <= 0 ? L.T("Graphics card asleep (saving power)")
                : gpuW != null ? L.T("active") + " · " + L.T("Power") + " " + gpuW : L.T("Graphics card active"));
            tileSys.SetValue(s.SysTemp + " °C", L.T("Mainboard / case"));
            tileFan.SetValue(s.Rpm.ToString("N0") + " " + L.T("rpm"), FanShort(s));
            graph.Add(s.CpuTemp, s.GpuTemp, s.SysTemp, s.Rpm);

            float input;
            if (!double.IsNaN(s.CurveInput)) input = (float)s.CurveInput;
            else if (settings.Source == CurveSource.Cpu || s.GpuTemp <= 0) input = s.CpuTemp;
            else if (settings.Source == CurveSource.Gpu) input = s.GpuTemp;
            else input = Math.Max(s.CpuTemp, s.GpuTemp);
            curveEditor.SetLive(input, s.Mode == ControlMode.Curve && !s.Failsafe ? s.TargetPct : -1);
            gamingView.ShowSnapshot(s, input);
            forestView.ShowSnapshot(s, input);

            if (s.Failsafe)
                SetStatus(L.F("⚠ Emergency maximum active: limit of {0} °C reached. The fan runs at maximum until the temperature is 8 °C lower.", settings.FailsafeTemp), Palette.Danger, 0);
            else
                SetStatus((ViewOnly ? L.T("View-only mode (untested model)") + " · " : "") + StatusText(s), Palette.Text, 0);
            UpdateTray(s);
        }

        private static string FanShort(Snapshot s)
        {
            if (s.Failsafe) return L.TU("Emergency") + ": " + L.T("Maximum");
            switch (s.Mode)
            {
                case ControlMode.Max: return L.T("Maximum");
                case ControlMode.Manual: return L.T("Manual") + " · " + L.T("target") + " " + s.TargetPct + " %";
                case ControlMode.Curve: return L.T("Curve") + " · " + L.T("target") + " " + s.TargetPct + " %";
                default: return s.Untouched ? L.T("Acer control") : L.T("Automatic");
            }
        }

        private static string StatusText(Snapshot s)
        {
            switch (s.Mode)
            {
                case ControlMode.Max: return L.T("The fan runs at maximum.");
                case ControlMode.Manual: return L.F("Manual: fan fixed at {0} %.", s.TargetPct);
                case ControlMode.Curve:
                    return L.F("Fan curve: {0} °C → {1} %.", Math.Round(s.CurveInput), s.TargetPct);
                default:
                    return s.Untouched
                        ? L.T("Automatic: the laptop controls the fan (Acer profile, unchanged by this app).")
                        : L.T("Automatic: the laptop controls the fan itself.");
            }
        }

        private void SetStatus(string text, Color color, int holdSeconds)
        {
            if (holdSeconds == 0 && DateTime.UtcNow < statusHoldUntil) return;
            statusLabel.Text = text;
            statusLabel.ForeColor = color;
            gamingView.SetStatus(text, color == Palette.Danger);
            forestView.SetStatus(text, color == Palette.Danger);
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
            if (s.Error != null) tip = "X14 Fan Control – " + L.T("Error");
            else
            {
                string mode = s.Failsafe ? L.TU("Emergency") :
                              s.Mode == ControlMode.Curve ? L.T("Curve") + " " + s.TargetPct + "%" :
                              s.Mode == ControlMode.Manual ? L.T("Manual") + " " + s.TargetPct + "%" :
                              s.Mode == ControlMode.Max ? "Max" : "Auto";
                tip = "CPU " + s.CpuTemp + "°C · GPU " + (s.GpuTemp > 0 ? s.GpuTemp + "°C" : L.T("off")) + "\n" +
                      s.Rpm + " " + L.T("rpm") + " · " + mode;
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
                    tray.ShowBalloonTip(4000, L.T("X14 Fan Control keeps running"),
                        L.T("Fan control stays active in the notification area. Right-click the icon → Exit."), ToolTipIcon.Info);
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
