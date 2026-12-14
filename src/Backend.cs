using System;
using System.Management;

namespace X14FanControl
{
    public enum FanMode { Auto = 1, Max = 2, Custom = 3 }

    public static class Sensors
    {
        public const int CpuTemp = 0x01;
        public const int FanRpm = 0x02;
        public const int SysTemp = 0x03;
        public const int GpuTemp = 0x0A;
    }

    public interface IFanBackend : IDisposable
    {
        int ReadSensor(int id);
        int ReadFanMode();
        int ReadFanSpeed();
        void SetFanMode(FanMode mode);
        void SetFanSpeed(int percent);
    }

    /// <summary>
    /// Talks to the Acer embedded controller through the AcerGamingFunction WMI class
    /// (same interface NitroSense/PredatorSense use). Verified on Swift SFX14-71G (single fan, id 1).
    /// </summary>
    public sealed class AcerWmiBackend : IFanBackend
    {
        private const uint Fan = 0x1;
        private ManagementObject obj;

        public AcerWmiBackend()
        {
            using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM AcerGamingFunction"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    if (obj == null) obj = mo; else mo.Dispose();
                }
            }
            if (obj == null)
                throw new InvalidOperationException("Die Acer-WMI-Schnittstelle (AcerGamingFunction) wurde nicht gefunden.");
        }

        private ulong Get(string method, uint input)
        {
            using (ManagementBaseObject inParams = obj.GetMethodParameters(method))
            {
                inParams["gmInput"] = input;
                using (ManagementBaseObject outParams = obj.InvokeMethod(method, inParams, null))
                {
                    object v = outParams["gmOutput"];
                    return v == null ? 0UL : Convert.ToUInt64(v);
                }
            }
        }

        private void Set(string method, ulong input)
        {
            using (ManagementBaseObject inParams = obj.GetMethodParameters(method))
            {
                inParams["gmInput"] = input;
                using (ManagementBaseObject outParams = obj.InvokeMethod(method, inParams, null))
                {
                    object v = outParams["gmOutput"];
                    uint status = v == null ? 0u : Convert.ToUInt32(v);
                    if ((status & 0xFF) != 0)
                        throw new InvalidOperationException(method + " meldet Status 0x" + status.ToString("X"));
                }
            }
        }

        public int ReadSensor(int id)
        {
            ulong r = Get("GetGamingSysInfo", (uint)(0x01 | (id << 8)));
            if ((r & 0xFF) != 0)
                throw new InvalidOperationException("Sensor 0x" + id.ToString("X2") + " meldet Status 0x" + (r & 0xFF).ToString("X2"));
            return (int)((r >> 8) & 0xFFFF);
        }

        public int ReadFanMode()
        {
            return (int)((Get("GetGamingFanBehavior", Fan) >> 8) & 0xFF);
        }

        public int ReadFanSpeed()
        {
            return (int)((Get("GetGamingFanSpeed", Fan) >> 8) & 0xFF);
        }

        public void SetFanMode(FanMode mode)
        {
            Set("SetGamingFanBehavior", Fan | ((ulong)mode << 16));
        }

        public void SetFanSpeed(int percent)
        {
            percent = Util.Clamp(percent, 0, 100);
            Set("SetGamingFanSpeed", Fan | ((ulong)percent << 8));
        }

        public void Dispose()
        {
            if (obj != null) { obj.Dispose(); obj = null; }
        }
    }

    /// <summary>Simulated hardware for UI testing without admin rights.</summary>
    public sealed class DemoBackend : IFanBackend
    {
        private double t, rpm = 1800, cpu = 45;
        private int mode, speed;
        private readonly Random rnd = new Random(7);

        private void Step()
        {
            t += 1;
            double target;
            if (mode == 2) target = 5030;
            else if (mode == 3) target = speed * 50.3;
            else target = cpu > 50 ? (cpu - 40) * 90 : 0;
            rpm += (target - rpm) * 0.35;
            double load = 54 + 20 * Math.Sin(t / 40.0) + 7 * Math.Sin(t / 9.0);
            double eq = load - rpm / 5030.0 * 12 + 4;
            cpu += (eq - cpu) * 0.25 + (rnd.NextDouble() - 0.5) * 2;
        }

        public int ReadSensor(int id)
        {
            switch (id)
            {
                case Sensors.CpuTemp: Step(); return (int)Math.Round(cpu);
                case Sensors.GpuTemp: return (((int)t / 90) % 3 == 2) ? 0 : (int)Math.Round(cpu - 6);
                case Sensors.SysTemp: return (int)Math.Round(40 + cpu * 0.25);
                case Sensors.FanRpm: return rpm < 300 ? 0 : (int)Math.Round(rpm);
            }
            return 0;
        }

        public int ReadFanMode() { return mode; }
        public int ReadFanSpeed() { return speed; }
        public void SetFanMode(FanMode m) { mode = (int)m; }
        public void SetFanSpeed(int p) { speed = p; }
        public void Dispose() { }
    }

    public static class Util
    {
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
