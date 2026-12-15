using System;
using System.Collections.Generic;
using System.Threading;

namespace X14FanControl
{
    public sealed class Snapshot
    {
        public int CpuTemp = -1, GpuTemp = -1, SysTemp = -1, Rpm = -1;
        public ControlMode Mode;
        public int TargetPct = -1;          // percent sent to the EC (Custom), 100 for Max, -1 for Auto
        public double CurveInput = double.NaN;
        public double CpuWatts = double.NaN, GpuWatts = double.NaN, GpuLimitWatts = double.NaN;
        public bool Failsafe;
        public bool Untouched;              // Auto and this app never changed the fan -> Acer's own control
        public string Error;
    }

    /// <summary>
    /// Background loop: reads sensors once per interval, computes the wanted fan state and
    /// applies it. All hardware calls happen on this one thread.
    /// </summary>
    public sealed class FanController : IDisposable
    {
        private const int FailsafeRelease = 8;     // failsafe ends when temp fell this far below the limit
        private const int HardLimit = 100;         // emergency maximum at the latest here, whatever the settings say
        private const double FailsafeMinSeconds = 10;   // and then for at least this long after the last hot reading
        private const int VerifySeconds = 5;       // re-check that nobody (Acer Quick Access) overrode us

        private readonly IFanBackend backend;
        private readonly IPowerSource power;
        private readonly object sync = new object();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private Thread thread;
        private volatile bool running;
        private bool stopped;

        // configuration, guarded by sync
        private ControlMode mode = ControlMode.Auto;
        private int manualPct = 50;
        private List<CurvePoint> curve = FanCurve.Default();
        private CurveSource source = CurveSource.Hottest;
        private int hysteresis = 3;
        private int failsafeTemp = 90;
        private bool configChanged;

        // worker state
        private volatile bool touched;
        private int appliedMode = -1, appliedPct = -1, curvePct = -1;
        private bool failsafeActive;
        private DateTime failsafeSince = DateTime.MinValue;
        private DateTime lastVerify = DateTime.MinValue;
        private volatile bool forceReapply;
        private int errorCount;

        public int IntervalMs = 1000;

        /// <summary>Untested laptop model: read sensors only, never write to the fan controller.</summary>
        public bool ViewOnly;
        public event Action<Snapshot> Updated;

        public FanController(IFanBackend backend, IPowerSource power)
        {
            this.backend = backend;
            this.power = power;
        }

        public void Configure(AppSettings s)
        {
            lock (sync)
            {
                mode = s.Mode;
                manualPct = s.ManualPct;
                curve = FanCurve.Copy(s.Curve);
                source = s.Source;
                hysteresis = s.Hysteresis;
                failsafeTemp = s.FailsafeTemp;
                configChanged = true;
            }
            wake.Set();
        }

        public void Start()
        {
            running = true;
            thread = new Thread(Loop) { IsBackground = true, Name = "FanController" };
            thread.Start();
        }

        /// <summary>Re-send the current state, e.g. after resume from sleep.</summary>
        public void ForceReapply()
        {
            forceReapply = true;
            wake.Set();
        }

        private void Loop()
        {
            while (running)
            {
                var snap = new Snapshot();
                try
                {
                    Tick(snap);
                    errorCount = 0;
                }
                catch (Exception ex)
                {
                    errorCount++;
                    snap.Error = ex.Message;
                    appliedMode = -1;
                    appliedPct = -1;
                    if (errorCount >= 3 && touched)
                    {
                        try { backend.SetFanMode(FanMode.Auto); } catch { }
                    }
                }
                Action<Snapshot> h = Updated;
                if (h != null)
                {
                    try { h(snap); } catch { }
                }
                wake.WaitOne(IntervalMs);
            }
        }

        private void Tick(Snapshot s)
        {
            s.CpuTemp = backend.ReadSensor(Sensors.CpuTemp);
            s.GpuTemp = backend.ReadSensor(Sensors.GpuTemp);
            s.SysTemp = backend.ReadSensor(Sensors.SysTemp);
            s.Rpm = backend.ReadSensor(Sensors.FanRpm);
            ReadPower(s);

            if (ViewOnly)
            {
                s.Mode = ControlMode.Auto;
                s.Untouched = true;
                return;
            }

            ControlMode m; int mp; List<CurvePoint> c; CurveSource src; int hyst, fs; bool changed;
            lock (sync)
            {
                m = mode; mp = manualPct; c = curve; src = source; hyst = hysteresis; fs = failsafeTemp;
                changed = configChanged; configChanged = false;
            }
            if (changed || m != ControlMode.Curve) curvePct = -1;

            int gpu = s.GpuTemp > 0 ? s.GpuTemp : -1;     // 0 = dGPU powered down
            int hottest = Math.Max(s.CpuTemp, gpu);
            bool sensorBad = s.CpuTemp <= 0 || s.CpuTemp > 120;
            bool controlled = m == ControlMode.Manual || m == ControlMode.Curve;

            fs = Math.Min(fs, HardLimit);
            if (!controlled) failsafeActive = false;
            else if (sensorBad || hottest >= fs)
            {
                failsafeActive = true;
                failsafeSince = DateTime.UtcNow;
            }
            else if (failsafeActive && hottest <= fs - FailsafeRelease
                     && (DateTime.UtcNow - failsafeSince).TotalSeconds >= FailsafeMinSeconds)
                failsafeActive = false;

            FanMode want;
            int wantPct = -1;
            if (failsafeActive)
            {
                want = FanMode.Max;
            }
            else
            {
                switch (m)
                {
                    case ControlMode.Max:
                        want = FanMode.Max;
                        break;
                    case ControlMode.Manual:
                        want = FanMode.Custom;
                        wantPct = mp;
                        break;
                    case ControlMode.Curve:
                        want = FanMode.Custom;
                        double input = src == CurveSource.Cpu ? s.CpuTemp
                                     : src == CurveSource.Gpu ? (gpu > 0 ? gpu : s.CpuTemp)
                                     : hottest;
                        s.CurveInput = input;
                        // Rise immediately, fall only once the temperature dropped by the hysteresis.
                        int up = (int)Math.Round(FanCurve.Evaluate(c, input));
                        int down = (int)Math.Round(FanCurve.Evaluate(c, input + hyst));
                        if (curvePct < 0 || up > curvePct) curvePct = up;
                        else if (down < curvePct) curvePct = down;
                        wantPct = curvePct;
                        break;
                    default:
                        want = FanMode.Auto;
                        break;
                }
            }

            Apply(want, wantPct);

            s.Mode = m;
            s.Failsafe = failsafeActive;
            s.TargetPct = want == FanMode.Custom ? wantPct : (want == FanMode.Max ? 100 : -1);
            s.Untouched = want == FanMode.Auto && !touched;
        }

private void ReadPower(Snapshot s)
        {
            if (power == null) return;
            try
            {
                power.Update(s.GpuTemp > 0, s.CpuTemp, s.GpuTemp);
                s.CpuWatts = power.CpuWatts;
                s.GpuWatts = s.GpuTemp > 0 ? power.GpuWatts : double.NaN;
                s.GpuLimitWatts = power.GpuLimitWatts;
            }
            catch { }   // power readings are optional; never let them stop the fan control
        }

        private void Apply(FanMode want, int wantPct)
        {
            if (forceReapply)
            {
                forceReapply = false;
                appliedMode = -1;
                appliedPct = -1;
            }

            if (want == FanMode.Auto)
            {
                // Never touch the fan unless this app changed it before: leave Acer's own control alone.
                if (touched && appliedMode != (int)FanMode.Auto)
                {
                    backend.SetFanMode(FanMode.Auto);
                    appliedMode = (int)FanMode.Auto;
                    appliedPct = -1;
                }
                return;
            }

            if (appliedMode == (int)want && (DateTime.UtcNow - lastVerify).TotalSeconds >= VerifySeconds)
            {
                lastVerify = DateTime.UtcNow;
                if (backend.ReadFanMode() != (int)want) appliedMode = -1;
                else if (want == FanMode.Custom && backend.ReadFanSpeed() != wantPct) appliedPct = -1;
            }

            if (appliedMode != (int)want)
            {
                backend.SetFanMode(want);
                touched = true;
                appliedMode = (int)want;
                appliedPct = -1;
                lastVerify = DateTime.UtcNow;
            }
            if (want == FanMode.Custom && appliedPct != wantPct)
            {
                backend.SetFanSpeed(wantPct);
                appliedPct = wantPct;
            }
        }

        /// <summary>Stops the loop and hands the fan back to the laptop's automatic control.</summary>
        public void Shutdown()
        {
            lock (sync)
            {
                if (stopped) return;
                stopped = true;
            }
            running = false;
            wake.Set();
            if (thread != null) thread.Join(3000);
            if (touched)
            {
                try { backend.SetFanMode(FanMode.Auto); } catch { }
            }
        }

        public void Dispose()
        {
            Shutdown();
            if (power != null) power.Dispose();
            backend.Dispose();
        }
    }
}
