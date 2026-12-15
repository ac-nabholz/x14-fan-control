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

                AppSettings settings;
#if DEVTOOLS
                if (demo)
                {
                    settings = new AppSettings { ReadOnly = true, Mode = ControlMode.Curve, ClassicDark = HasArg(args, "--dark"), Layout = HasArg(args, "--forest") ? ViewLayout.Forest : HasArg(args, "--gaming") ? ViewLayout.Gaming : ViewLayout.Classic, Animations = !HasArg(args, "--noanim") };
                    string lang = ArgValue(args, "--lang");
                    if (lang != null && L.IsSupported(lang)) settings.Language = lang;
                }
                else
#endif
                settings = AppSettings.Load();
                L.Set(settings.Language);

                IFanBackend backend;
                try
                {
                    backend = demo ? (IFanBackend)new DemoBackend() : new AcerWmiBackend();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(L.T("Acer fan control is not available:") + "\n\n" + ex.Message +
                                    "\n\n" + L.T("The app must run as administrator."),
                                    "X14 Fan Control", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }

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
                            int r = ChoiceDialog.Show(
                                "X14 Fan Control – " + L.T("untested model"),
                                L.F("This device has not been tested: {0}\n\nThe app is built for the Acer Swift X 14 (SFX14-71G). On other models, sensors and fan control may work differently.\n\nThe choice is saved for this model.",
                                    model.Length > 0 ? model : L.T("(unknown model)")),
                                new[] { L.T("Only show values (recommended)"), L.T("Control the fan anyway (at your own risk)"), L.T("Exit") });
                            if (r != 0 && r != 1) { backend.Dispose(); return 0; }
                            choice = r == 1;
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
                    MessageBox.Show(L.T("Unexpected error:") + "\n\n" + e.Exception.Message, "X14 Fan Control",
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
                        if (snapshot != null) StartSnapshot(form, snapshot, ArgValue(args, "--switchto"));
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
        private static void StartSnapshot(MainForm form, string snapshot, string switchTo)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-32000, -32000);
            form.ShowInTaskbar = false;
            // Stage 1: classic layout, stage 2: gaming (cyan), stage 3: gaming (red), stage 4: forest.
            // With --switchto xx: stage 4 switches the language at run time, stages 5 and 6 save forest and classic again.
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
                    form.SetDesign(ViewLayout.Classic, false);
                    form.SelectCurvePoint(2);
                    Application.DoEvents();
                    form.SaveSnapshot(snapshot);
                    form.SetDesign(ViewLayout.Classic, true);
                }
                else if (stage == 2)
                {
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_classic_dark.png"));
                    form.SetDesign(ViewLayout.Gaming, false);
                    form.SetProfile(2);
                }
                else if (stage == 3)
                {
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_gaming.png"));
                    form.SetDesign(ViewLayout.Gaming, true);
                }
                else if (stage == 4)
                {
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_gaming_red.png"));
                    form.SetDesign(ViewLayout.Forest, false);
                }
                else if (stage == 5)
                {
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_forest.png"));
                    if (switchTo == null) { t.Stop(); form.ExitApp(); return; }
                    form.SetLanguage(switchTo);
                }
                else if (stage == 6)
                {
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_switched_forest.png"));
                    form.SetDesign(ViewLayout.Classic, true);
                }
                else
                {
                    t.Stop();
                    form.SaveSnapshot(System.IO.Path.Combine(dir, name + "_switched_classic_dark.png"));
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
