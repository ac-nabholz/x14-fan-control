using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace X14FanControl
{
    public enum ControlMode { Auto, Max, Manual, Curve }

    public enum ViewLayout { Classic, Gaming, Forest }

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

        public const int Profiles = 4;

        /// <summary>Starting curve of each profile: 1 balanced, 2 quiet, 3 cool, 4 balanced (free to change).</summary>
        public static List<CurvePoint> Default(int profile)
        {
            if (profile == 1)
                return new List<CurvePoint>
                {
                    new CurvePoint(50, 20), new CurvePoint(65, 30), new CurvePoint(75, 45),
                    new CurvePoint(85, 70), new CurvePoint(92, 100)
                };
            if (profile == 2)
                return new List<CurvePoint>
                {
                    new CurvePoint(35, 30), new CurvePoint(50, 45), new CurvePoint(60, 60),
                    new CurvePoint(70, 80), new CurvePoint(80, 100)
                };
            return Default();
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
        /// <summary>The curve profiles; <see cref="Profile"/> is the one in use.</summary>
        public readonly List<CurvePoint>[] Profiles =
        {
            FanCurve.Default(0), FanCurve.Default(1), FanCurve.Default(2), FanCurve.Default(3)
        };
        private int profile;

        public int Profile
        {
            get { return profile; }
            set { profile = Util.Clamp(value, 0, FanCurve.Profiles - 1); }
        }

        /// <summary>The curve of the current profile.</summary>
        public List<CurvePoint> Curve
        {
            get { return Profiles[profile]; }
            set { Profiles[profile] = value; }
        }
        public CurveSource Source = CurveSource.Hottest;
        public int Hysteresis = 3;
        public int FailsafeTemp = 90;
        public bool CloseToTray = true;
        public ViewLayout Layout;
        public bool AccentRed;
        /// <summary>Classic layout in dark colours.</summary>
        public bool ClassicDark;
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
                        case "curve":   // before curve profiles: the one curve becomes profile 1
                            List<CurvePoint> c = FanCurve.Parse(val);
                            if (c != null) s.Profiles[0] = c;
                            break;
                        case "curve1":
                        case "curve2":
                        case "curve3":
                        case "curve4":
                            List<CurvePoint> pc = FanCurve.Parse(val);
                            if (pc != null) s.Profiles[key[5] - '1'] = pc;
                            break;
                        case "profile":
                            if (int.TryParse(val, out n)) s.Profile = n - 1;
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
                            s.Layout = val.Equals("gaming", StringComparison.OrdinalIgnoreCase) ? ViewLayout.Gaming
                                     : val.Equals("forest", StringComparison.OrdinalIgnoreCase) ? ViewLayout.Forest
                                     : ViewLayout.Classic;
                            break;
                        case "animations":
                            s.Animations = !val.Equals("off", StringComparison.OrdinalIgnoreCase);
                            break;
                        case "classic":
                            s.ClassicDark = val.Equals("dark", StringComparison.OrdinalIgnoreCase);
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
                    "profile=" + (Profile + 1),
                    "curve1=" + FanCurve.Serialize(Profiles[0]),
                    "curve2=" + FanCurve.Serialize(Profiles[1]),
                    "curve3=" + FanCurve.Serialize(Profiles[2]),
                    "curve4=" + FanCurve.Serialize(Profiles[3]),
                    "source=" + Source,
                    "hysteresis=" + Hysteresis,
                    "failsafe=" + FailsafeTemp,
                    "closetotray=" + (CloseToTray ? "1" : "0"),
                    "layout=" + Layout.ToString().ToLowerInvariant(),
                    "accent=" + (AccentRed ? "red" : "cyan"),
                    "classic=" + (ClassicDark ? "dark" : "bright"),
                    "animations=" + (Animations ? "on" : "off"),
                    "language=" + Language,
                    "unknownmodel=" + modelChoice
                });
            }
            catch { }
        }
    }
}
