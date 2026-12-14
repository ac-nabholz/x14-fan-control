using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace X14FanControl
{
    /// <summary>Power draw of CPU and dGPU in watts (NaN = not available).</summary>
    public interface IPowerSource : IDisposable
    {
        /// <summary>Called once per controller tick. gpuAwake: the EC reports a GPU temperature (dGPU powered).</summary>
        void Update(bool gpuAwake, int cpuTemp, int gpuTemp);
        double CpuWatts { get; }
        double GpuWatts { get; }
        double GpuLimitWatts { get; }
    }

    /// <summary>
    /// CPU package power from the Windows "Energy Meter" counters (Intel RAPL, no driver needed).
    /// GPU power and its power limit from NVIDIA's NVML (nvml.dll, part of the driver).
    /// The dGPU is only queried while it is awake anyway: a query would otherwise wake it from
    /// its power-saving state and cost battery.
    /// </summary>
    public sealed class PowerMonitor : IPowerSource
    {
        // ------------------------------------------------------------------ PDH (CPU)
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern int PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")]
        private static extern int PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")]
        private static extern int PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out PdhValue value);
        [DllImport("pdh.dll")]
        private static extern int PdhCloseQuery(IntPtr query);

        [StructLayout(LayoutKind.Explicit)]
        private struct PdhValue
        {
            [FieldOffset(0)] public uint CStatus;
            [FieldOffset(8)] public double Double;
        }

        private const uint PDH_FMT_DOUBLE = 0x200;

        // ------------------------------------------------------------------ NVML (GPU)
        [DllImport("nvml.dll")] private static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] private static extern int nvmlShutdown();
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatts);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr device, out uint milliwatts);

        private const int GpuPollMs = 2000;
        private const double GpuMaxPlausible = 250;   // a sleeping GPU can report nonsense (seen: 590 W)

        private IntPtr query, cpuCounter;
        private bool cpuOk;
        private double cpuW = double.NaN;

        private readonly Thread gpuThread;
        private readonly AutoResetEvent gpuWake = new AutoResetEvent(false);
        private volatile bool running = true, gpuAwake, nvmlBroken;
        private bool nvmlOpen;
        private IntPtr nvDevice;
        private double gpuW = double.NaN, gpuLimitW = double.NaN;   // written by gpuThread
        private readonly object gpuSync = new object();

        public PowerMonitor()
        {
            try
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out query) == 0 &&
                    PdhAddEnglishCounter(query, @"\Energy Meter(RAPL_Package0_PKG)\Power", IntPtr.Zero, out cpuCounter) == 0)
                {
                    PdhCollectQueryData(query);
                    cpuOk = true;
                }
            }
            catch { cpuOk = false; }

            gpuThread = new Thread(GpuLoop) { IsBackground = true, Name = "GpuPower", Priority = ThreadPriority.BelowNormal };
            gpuThread.Start();
        }

        public double CpuWatts { get { return cpuW; } }
        public double GpuWatts { get { lock (gpuSync) return gpuW; } }
        public double GpuLimitWatts { get { lock (gpuSync) return gpuLimitW; } }

        public void Update(bool awake, int cpuTemp, int gpuTemp)
        {
            if (cpuOk)
            {
                try
                {
                    PdhValue v;
                    if (PdhCollectQueryData(query) == 0 &&
                        PdhGetFormattedCounterValue(cpuCounter, PDH_FMT_DOUBLE, IntPtr.Zero, out v) == 0 &&
                        v.Double >= 0 && v.Double < 400000)
                        cpuW = v.Double / 1000.0;            // counter is in milliwatts
                    else
                        cpuW = double.NaN;
                }
                catch { cpuW = double.NaN; }
            }

            bool was = gpuAwake;
            gpuAwake = awake;
            if (!awake)
            {
                lock (gpuSync) gpuW = double.NaN;
            }
            if (awake != was) gpuWake.Set();
        }

        private void GpuLoop()
        {
            while (running)
            {
                if (gpuAwake && !nvmlBroken)
                {
                    try { ReadGpu(); }
                    catch { nvmlBroken = true; CloseNvml(); }   // e.g. nvml.dll missing
                }
                else if (nvmlOpen)
                {
                    CloseNvml();
                }
                gpuWake.WaitOne(GpuPollMs);
            }
            CloseNvml();
        }

        private void ReadGpu()
        {
            if (!nvmlOpen)
            {
                if (nvmlInit_v2() != 0) { nvmlBroken = true; return; }
                nvmlOpen = true;
                if (nvmlDeviceGetHandleByIndex_v2(0, out nvDevice) != 0) { CloseNvml(); nvmlBroken = true; return; }
            }
            if (!gpuAwake) return;   // went to sleep while we were opening

            uint mw, lim;
            double w = double.NaN, l = double.NaN;
            if (nvmlDeviceGetPowerUsage(nvDevice, out mw) == 0 && mw / 1000.0 <= GpuMaxPlausible) w = mw / 1000.0;
            if (nvmlDeviceGetEnforcedPowerLimit(nvDevice, out lim) == 0 && lim / 1000.0 <= GpuMaxPlausible) l = lim / 1000.0;
            lock (gpuSync)
            {
                gpuW = gpuAwake ? w : double.NaN;
                if (!double.IsNaN(l)) gpuLimitW = l;
            }
        }

        private void CloseNvml()
        {
            if (!nvmlOpen) return;
            try { nvmlShutdown(); } catch { }
            nvmlOpen = false;
            nvDevice = IntPtr.Zero;
        }

        public void Dispose()
        {
            running = false;
            gpuWake.Set();
            gpuThread.Join(3000);
            if (query != IntPtr.Zero) { PdhCloseQuery(query); query = IntPtr.Zero; }
            cpuOk = false;
        }
    }

    public static class Fmt
    {
        /// <summary>"8,4 W" / "23 W", or null when not available.</summary>
        public static string Watts(double w)
        {
            if (double.IsNaN(w)) return null;
            return w.ToString(w < 10 ? "0.0" : "0") + " W";
        }

        /// <summary>"13 W / 50 W" or just "13 W" without a known limit.</summary>
        public static string WattsOf(double w, double limit, string sep)
        {
            string a = Watts(w);
            if (a == null) return null;
            return double.IsNaN(limit) ? a : a + sep + limit.ToString("0") + " W";
        }
    }

    /// <summary>Simulated power values for the demo mode.</summary>
    public sealed class DemoPower : IPowerSource
    {
        private readonly Random rnd = new Random(7);
        private double cpu = double.NaN, gpu = double.NaN;

        public void Update(bool gpuAwake, int cpuTemp, int gpuTemp)
        {
            cpu = Math.Max(2.5, 4 + (cpuTemp - 35) * 1.05 + rnd.NextDouble() * 2);
            gpu = gpuAwake ? Math.Max(6, 9 + (gpuTemp - 40) * 0.95 + rnd.NextDouble() * 2) : double.NaN;
        }

        public double CpuWatts { get { return cpu; } }
        public double GpuWatts { get { return gpu; } }
        public double GpuLimitWatts { get { return 50; } }
        public void Dispose() { }
    }
}
