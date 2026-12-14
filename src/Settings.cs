using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace X14FanControl
{
    public enum ControlMode { Auto, Max, Manual, Curve }

    // Order must match the combo box in MainForm.
    public enum CurveSource { Hottest, Cpu, Gpu }

    public sealed class CurvePoint
    {
        public int Temp;
        public int Pct;
        public CurvePoint(int temp, int pct) { Temp = temp; Pct = pct; }
        public CurvePoint Clone() { return new CurvePoint(Temp, Pct); }
    }

    public static class FanCurve
    {
        public const int MinTemp = 20, MaxTemp = 100, MinPoints = 2, MaxPoints = 10;

        public static List<CurvePoint> Default()
        {
            return new List<CurvePoint>
            {
                new CurvePoint(40, 20), new CurvePoint(55, 30), new CurvePoint(65, 45),
                new CurvePoint(75, 65), new CurvePoint(85, 100)
            };
        }

        public static List<CurvePoint> Copy(List<CurvePoint> src)
        {
            return src.Select(p => p.Clone()).ToList();
        }

        /// <summary>Linear interpolation; flat before the first and after the last point.</summary>
        public static double Evaluate(List<CurvePoint> pts, double temp)
        {
            if (pts == null || pts.Count == 0) return 100;
            if (temp <= pts[0].Temp) return pts[0].Pct;
            for (int i = 1; i < pts.Count; i++)
            {
                if (temp <= pts[i].Temp)
                {
                    CurvePoint a = pts[i - 1], b = pts[i];
                    if (b.Temp == a.Temp) return b.Pct;
                    return a.Pct + (b.Pct - a.Pct) * (temp - a.Temp) / (double)(b.Temp - a.Temp);
                }
            }
            return pts[pts.Count - 1].Pct;
        }

        public static bool IsValid(List<CurvePoint> pts)
        {
            if (pts == null || pts.Count < MinPoints || pts.Count > MaxPoints) return false;
            for (int i = 0; i < pts.Count; i++)
            {
                if (pts[i].Temp < MinTemp || pts[i].Temp > MaxTemp || pts[i].Pct < 0 || pts[i].Pct > 100) return false;
                if (i > 0 && pts[i].Temp <= pts[i - 1].Temp) return false;
            }
            return true;
        }

        public static string Serialize(List<CurvePoint> pts)
        {
            return string.Join(";", pts.Select(p => p.Temp + ":" + p.Pct));
        }

        public static List<CurvePoint> Parse(string s)
        {
            try
            {
                var list = new List<CurvePoint>();
                foreach (string part in s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] tp = part.Split(':');
                    if (tp.Length != 2) return null;
                    list.Add(new CurvePoint(int.Parse(tp[0].Trim()), int.Parse(tp[1].Trim())));
                }
                return IsValid(list) ? list : null;
            }
            catch { return null; }
        }
    }

    public sealed class AppSettings
    {
        public ControlMode Mode = ControlMode.Auto;
        public int ManualPct = 50;
        public List<CurvePoint> Curve = FanCurve.Default();
        public CurveSource Source = CurveSource.Hottest;
        public int Hysteresis = 3;
        public int FailsafeTemp = 90;
        public bool CloseToTray = true;
        public bool GamingLayout;
        public bool AccentRed;
        public bool Animations = true;
        public string Language = L.Default;
        public bool ReadOnly;

        // Choice for a model this app was not tested on: "model|control" or "model|view".
        private string modelChoice = "";

        /// <summary>true = control the fan, false = only show values, null = not asked yet for this model.</summary>
        public bool? ModelChoiceFor(string model)
        {
            int bar = modelChoice.LastIndexOf('|');
            if (bar < 0 || modelChoice.Substring(0, bar) != model) return null;
            return modelChoice.Substring(bar + 1) == "control";
        }

        public void SetModelChoice(string model, bool control)
        {
            modelChoice = model.Replace("|", "/").Replace("\r", "").Replace("\n", "") + "|" + (control ? "control" : "view");
        }

        public static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "X14FanControl", "settings.ini");
            }
        }

        /// <summary>Settings file of versions before the rename ("Acer Fan Control").</summary>
        private static string LegacyFilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "AcerFanControl", "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                string file = FilePath;
                if (!File.Exists(file) && File.Exists(LegacyFilePath)) file = LegacyFilePath;
                if (!File.Exists(file)) return s;
                foreach (string raw in File.ReadAllLines(file))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = raw.Substring(eq + 1).Trim();
                    int n;
                    switch (key)
                    {
                        case "mode":
                            ControlMode m;
                            if (Enum.TryParse(val, true, out m) && Enum.IsDefined(typeof(ControlMode), m)) s.Mode = m;
                            break;
                        case "manual":
                            if (int.TryParse(val, out n)) s.ManualPct = Util.Clamp(n, 0, 100);
                            break;
                        case "curve":
                            List<CurvePoint> c = FanCurve.Parse(val);
                            if (c != null) s.Curve = c;
                            break;
                        case "source":
                            CurveSource src;
                            if (Enum.TryParse(val, true, out src) && Enum.IsDefined(typeof(CurveSource), src)) s.Source = src;
                            break;
                        case "hysteresis":
                            if (int.TryParse(val, out n)) s.Hysteresis = Util.Clamp(n, 0, 10);
                            break;
                        case "failsafe":
                            if (int.TryParse(val, out n)) s.FailsafeTemp = Util.Clamp(n, 70, 100);
                            break;
                        case "closetotray":
                            s.CloseToTray = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "layout":
                            s.GamingLayout = val.Equals("gaming", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "animations":
                            s.Animations = !val.Equals("off", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "accent":
                            s.AccentRed = val.Equals("red", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "language":
                            if (L.IsSupported(val)) s.Language = val;
                            break;
                        case "unknownmodel":
                            if (val.Length <= 200) s.modelChoice = val;
                            break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            if (ReadOnly) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, new[]
                {
                    "mode=" + Mode,
                    "manual=" + ManualPct,
                    "curve=" + FanCurve.Serialize(Curve),
                    "source=" + Source,
                    "hysteresis=" + Hysteresis,
                    "failsafe=" + FailsafeTemp,
                    "closetotray=" + (CloseToTray ? "1" : "0"),
                    "layout=" + (GamingLayout ? "gaming" : "classic"),
                    "accent=" + (AccentRed ? "red" : "cyan"),
                    "animations=" + (Animations ? "on" : "off"),
                    "language=" + Language,
                    "unknownmodel=" + modelChoice
                });
            }
            catch { }
        }
    }
}
