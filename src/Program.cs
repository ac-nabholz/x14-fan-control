using System;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Security: this program runs with admin rights. Native DLLs it imports (nvml, pdh, dwmapi, ...)
// must only come from System32, never from the program's own folder (e.g. Downloads), where
// anyone could place a fake DLL.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace X14FanControl
{
    internal static class Program
    {
        private const string ShowEventName = "Local\\X14FanControl_Show";

        /// <summary>The model this app was built and tested for.</summary>
        private const string SupportedModel = "SFX14-71";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string path);

        [STAThread]
        private static int Main(string[] args)
        {
            // Remove the current directory from the DLL search path.
            try { SetDllDirectory(""); } catch { }

            bool tray = HasArg(args, "--tray");
            bool demo = false;
#if DEVTOOLS
            // Test helpers, only in developer builds (build.ps1 -AsInvoker / -Dev).
            demo = HasArg(args, "--demo");
            string snapshot = ArgValue(args, "--snapshot");
            if (snapshot != null) demo = true;
#endif

            bool created;
            using (var mutex = new Mutex(true, demo ? "Local\\X14FanControl_Demo" : "Local\\X14FanControl", out created))
            {
                if (!created)
                {
                    // Already running: bring the existing window to front.
                    try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                // WinForms keeps one reusable paint buffer, by default only 225x96 px: every larger
                // double-buffered paint (gauges at 200 % scaling) would allocate a new bitmap.
                try { BufferedGraphicsManager.Current.MaximumBuffer = SystemInformation.VirtualScreen.Size; } catch { }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

                IFanBackend backend;
                try
                {
                    backend = demo ? (IFanBackend)new DemoBackend() : new AcerWmiBackend();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Die Acer-Lüftersteuerung ist nicht verfügbar:\n\n" + ex.Message +
                                    "\n\nDie App muss als Administrator laufen.",
                                    "X14 Fan Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }

                AppSettings settings;
#if DEVTOOLS
                if (demo) settings = new AppSettings { ReadOnly = true, Mode = ControlMode.Curve, GamingLayout = HasArg(args, "--gaming"), Animations = !HasArg(args, "--noanim") };
                else
#endif
                settings = AppSettings.Load();

                // Unknown model: ask once whether to only show values or to control the fan anyway.
                bool viewOnly = false;
                if (!demo)
                {
                    string model = ReadModel();
                    if (model.IndexOf(SupportedModel, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        bool? choice = settings.ModelChoiceFor(model);
                        if (choice == null)
                        {
                            DialogResult r = MessageBox.Show(
                                "Dieses Gerät wurde nicht getestet: " + (model.Length > 0 ? model : "(unbekanntes Modell)") + "\n\n" +
                                "Die App ist für das Acer Swift X 14 (SFX14-71G) gebaut. Auf anderen Modellen können " +
                                "Sensoren und Lüftersteuerung anders funktionieren.\n\n" +
                                "Ja\t= nur Temperaturen anzeigen, Lüfter nicht steuern (empfohlen)\n" +
                                "Nein\t= Lüfter trotzdem steuern (auf eigene Gefahr)\n" +
                                "Abbrechen\t= beenden\n\n" +
                                "Die Wahl wird für dieses Modell gespeichert.",
                                "X14 Fan Control – nicht getestetes Modell",
                                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
                            if (r == DialogResult.Cancel) { backend.Dispose(); return 0; }
                            choice = r == DialogResult.No;
                            settings.SetModelChoice(model, choice.Value);
                            settings.Save();
                        }
                        viewOnly = !choice.Value;
                    }

                    // Autostart must run the protected copy in Program Files (see Autostart).
                    try { Autostart.Repair(Application.ExecutablePath); } catch { }
                }
                if (viewOnly) settings.Mode = ControlMode.Auto;

                IPowerSource power = null;
                try { power = demo ? (IPowerSource)new DemoPower() : new PowerMonitor(); }
                catch { power = null; }   // power readings are optional
                var controller = new FanController(backend, power) { ViewOnly = viewOnly };
#if DEVTOOLS
                if (snapshot != null) controller.IntervalMs = 15;
#endif

                // Hand the fan back to the laptop if anything goes badly wrong.
                AppDomain.CurrentDomain.UnhandledException += delegate { controller.Shutdown(); };
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    MessageBox.Show("Unerwarteter Fehler:\n\n" + e.Exception.Message, "X14 Fan Control",
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                };

                EventWaitHandle showEvent = null;
                RegisteredWaitHandle showWait = null;
                try
                {
                    using (var form = new MainForm(controller, settings, tray, demo))
                    {
                        form.ViewOnly = viewOnly;
#if DEVTOOLS
                        // demo/benchmark only: keep animations running without window focus
                        if (demo && HasArg(args, "--bench")) form.IgnoreFocus = true;
#endif
                        if (!demo)
                        {
                            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
                            showWait = ThreadPool.RegisterWaitForSingleObject(showEvent, delegate
                            {
                                try { form.BeginInvoke(new Action(form.ShowFromTray)); } catch { }
                            }, null, -1, false);
                        }

#if DEVTOOLS
                        if (snapshot != null) StartSnapshot(form, snapshot);
#endif

                        controller.Configure(settings);
                        controller.Start();
                        Application.Run(form);
                    }
                }
                finally
                {
                    if (showWait != null) showWait.Unregister(null);
                    if (showEvent != null) showEvent.Dispose();
                    controller.Dispose();   // stops the loop and restores automatic fan control
                }
                return 0;
            }
        }

        private static string ReadModel()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        using (mo)
                        {
                            string man = Convert.ToString(mo["Manufacturer"]).Trim();
                            string model = Convert.ToString(mo["Model"]).Trim();
                            return (man + " " + model).Trim();
                        }
                    }
                }
            }
            catch { }
            return "";
        }

#if DEVTOOLS
        private static void StartSnapshot(MainForm form, string snapshot)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-32000, -32000);
            form.ShowInTaskbar = false;
            // Stage 1: classic layout, stage 2: gaming (cyan), stage 3: gaming (red).
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(snapshot));
            string name = System.IO.Path.GetFileNameWithoutExtension(snapshot);
            int stage = 0;
            var t = new System.Windows.Forms.Timer { Interval = 7000 };
            t.Tick += delegate
            {
                stage++;
                t.Interval = 2500;
                if (stage == 1)
                {
                    form.SetLayout(false);
                    form.SelectCurvePoint(2);
                    Application.DoEvents();
                    form.SaveSnapshot(snapshot);
                    form.SetLayout(true);
                }
                else if (stage == 2)
                {
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_gaming.png"));
                    form.SetAccent(true);
                }
                else
                {
                    t.Stop();
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_gaming_red.png"));
                    form.ExitApp();
                }
            };
            t.Start();
        }

        private static string ArgValue(string[] args, string name)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
#endif

        private static bool HasArg(string[] args, string name)
        {
            foreach (string a in args) if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
