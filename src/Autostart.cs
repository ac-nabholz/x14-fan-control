using System;
using System.IO;
using System.Reflection;
using System.Security;
using System.Security.Cryptography;
using System.Security.Principal;

namespace X14FanControl
{
    /// <summary>
    /// Autostart via Task Scheduler: runs elevated at logon without a UAC prompt,
    /// also on battery (the schtasks defaults would stop it on battery).
    ///
    /// Security: a task that starts a program with admin rights must never point to a file that
    /// a normal (non-admin) process could replace, e.g. in Downloads or on the Desktop. Otherwise any
    /// malware running as the user would get admin rights at the next logon. Therefore the task
    /// always runs a protected copy in "C:\Program Files\X14FanControl", which only administrators
    /// can change. The task is registered through the Task Scheduler API directly (no temp file
    /// that could be swapped between writing and reading).
    /// </summary>
    public static class Autostart
    {
        private const string TaskName = "X14FanControl";
        private const int TASK_CREATE_OR_UPDATE = 6;
        private const int TASK_LOGON_INTERACTIVE_TOKEN = 3;

        public static string InstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "X14FanControl"); }
        }

        public static string InstalledExe
        {
            get { return Path.Combine(InstallDir, "X14FanControl.exe"); }
        }

        public static bool IsEnabled()
        {
            try { return GetTaskCommand() != null; }
            catch { return false; }
        }

        /// <summary>Copies the running program to the protected folder and registers the task for that copy.</summary>
        public static void Enable(string currentExe)
        {
            InstallCopy(currentExe);
            Register(InstalledExe);
        }

        public static void Disable()
        {
            object folder = RootFolder();
            try { Call(folder, "DeleteTask", TaskName, 0); }
            catch (TargetInvocationException)
            {
                if (IsEnabled()) throw;
            }
            // Remove the protected copy unless it is the program that is running right now.
            try
            {
                if (!SamePath(CurrentExe(), InstalledExe) && File.Exists(InstalledExe))
                {
                    File.Delete(InstalledExe);
                    if (Directory.GetFileSystemEntries(InstallDir).Length == 0) Directory.Delete(InstallDir);
                }
            }
            catch { }
        }

        /// <summary>
        /// At startup: if autostart is on, make sure the task runs the protected copy (older versions
        /// of this app pointed it to wherever the exe was) and that this copy is the version the user
        /// is running now.
        /// </summary>
        public static void Repair(string currentExe)
        {
            string cmd = GetTaskCommand();
            if (cmd == null) return;
            bool taskOk = SamePath(cmd, InstalledExe);
            bool copyOk = SamePath(currentExe, InstalledExe) ||
                          (File.Exists(InstalledExe) && SameContent(currentExe, InstalledExe));
            if (!copyOk) InstallCopy(currentExe);
            if (!taskOk) Register(InstalledExe);
        }

        // ------------------------------------------------------------------ copy

        private static void InstallCopy(string currentExe)
        {
            if (SamePath(currentExe, InstalledExe)) return;
            byte[] bytes;
            // Deny writes, renames and deletes while reading, so the file cannot change underneath us.
            using (var fs = new FileStream(currentExe, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bytes = new byte[fs.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = fs.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) throw new IOException("Programmdatei konnte nicht gelesen werden.");
                    read += n;
                }
            }
            Directory.CreateDirectory(InstallDir);
            string tmp = InstalledExe + ".new";
            File.WriteAllBytes(tmp, bytes);
            try
            {
                File.Copy(tmp, InstalledExe, true);
            }
            catch (IOException)
            {
                throw new IOException("Die installierte Kopie läuft gerade (" + InstalledExe + "). Bitte diese zuerst beenden.");
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        private static string CurrentExe()
        {
            return Assembly.GetEntryAssembly().Location;
        }

        private static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static bool SameContent(string a, string b)
        {
            using (var sha = SHA256.Create())
            {
                byte[] ha, hb;
                using (var fa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.Read)) ha = sha.ComputeHash(fa);
                using (var fb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.Read)) hb = sha.ComputeHash(fb);
                if (ha.Length != hb.Length) return false;
                for (int i = 0; i < ha.Length; i++) if (ha[i] != hb[i]) return false;
                return true;
            }
        }

        // ------------------------------------------------------------------ Task Scheduler (COM, late bound)

        private static object RootFolder()
        {
            Type t = Type.GetTypeFromProgID("Schedule.Service", true);
            object svc = Activator.CreateInstance(t);
            Call(svc, "Connect", Type.Missing, Type.Missing, Type.Missing, Type.Missing);
            return Call(svc, "GetFolder", "\\");
        }

        private static object Call(object target, string method, params object[] args)
        {
            return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, args);
        }

        private static object Get(object target, string property, params object[] args)
        {
            return target.GetType().InvokeMember(property, BindingFlags.GetProperty, null, target, args);
        }

        /// <summary>Program the task starts, or null when there is no such task.</summary>
        private static string GetTaskCommand()
        {
            object task;
            try { task = Call(RootFolder(), "GetTask", TaskName); }
            catch (TargetInvocationException) { return null; }   // task does not exist
            object def = Get(task, "Definition");
            object actions = Get(def, "Actions");
            int count = Convert.ToInt32(Get(actions, "Count"));
            if (count < 1) return "";
            object action = Get(actions, "Item", 1);
            object path = Get(action, "Path");
            return path == null ? "" : path.ToString();
        }

        private static void Register(string exePath)
        {
            string user = WindowsIdentity.GetCurrent().Name;
            string dir = Path.GetDirectoryName(exePath);
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>X14 Fan Control beim Anmelden im Infobereich starten</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(user) + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>7</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec>" +
                "<Command>" + SecurityElement.Escape(exePath) + "</Command>" +
                "<Arguments>--tray</Arguments>" +
                "<WorkingDirectory>" + SecurityElement.Escape(dir) + "</WorkingDirectory>" +
                "</Exec></Actions>\r\n" +
                "</Task>\r\n";

            try
            {
                Call(RootFolder(), "RegisterTask", TaskName, xml, TASK_CREATE_OR_UPDATE,
                     Type.Missing, Type.Missing, TASK_LOGON_INTERACTIVE_TOKEN, Type.Missing);
            }
            catch (TargetInvocationException ex)
            {
                throw new InvalidOperationException("Aufgabe konnte nicht angelegt werden: " +
                    (ex.InnerException != null ? ex.InnerException.Message : ex.Message));
            }
        }
    }
}
