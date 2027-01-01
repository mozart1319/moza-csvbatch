using System;
using System.IO;
using System.Windows.Forms;

namespace CsvBatch.App
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        public const string AppName = "Moza CSVBatch";
        public const string Version = "1.0.0";
        public const string SupportEmail = "moozaa1319@gmail.com";

        public static string SettingsDirectory
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Moza", "CSVBatch");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string SettingsPath => Path.Combine(SettingsDirectory, "settings.ini");
    }

    // Simple key=value settings file. Values are single-line (paths, enum
    // tokens and license keys); no JSON dependency on .NET Framework.
    internal sealed class AppSettings
    {
        public string OutputFolder { get; set; } = "";
        public string LicenseKey { get; set; } = "";
        public string InputDelimiter { get; set; } = "auto";
        public string MergeMode { get; set; } = "union";
        public string DedupeMode { get; set; } = "none";
        public bool Trim { get; set; } = true;
        public bool RemoveEmpty { get; set; } = true;
        public int SplitSize { get; set; } = 0;
        public string OutputDelimiter { get; set; } = ",";

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(Program.SettingsPath)) return s;
                foreach (string raw in File.ReadAllLines(Program.SettingsPath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim();
                    string val = raw.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "OutputFolder": s.OutputFolder = val; break;
                        case "LicenseKey": s.LicenseKey = val; break;
                        case "InputDelimiter": s.InputDelimiter = val; break;
                        case "MergeMode": s.MergeMode = val; break;
                        case "DedupeMode": s.DedupeMode = val; break;
                        case "Trim": s.Trim = val == "true"; break;
                        case "RemoveEmpty": s.RemoveEmpty = val == "true"; break;
                        case "SplitSize": int.TryParse(val, out int n); s.SplitSize = n; break;
                        case "OutputDelimiter": s.OutputDelimiter = val; break;
                    }
                }
            }
            catch { /* corrupted settings must never block startup */ }
            return s;
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(Program.SettingsPath, new[]
                {
                    "OutputFolder=" + OutputFolder,
                    "LicenseKey=" + LicenseKey,
                    "InputDelimiter=" + InputDelimiter,
                    "MergeMode=" + MergeMode,
                    "DedupeMode=" + DedupeMode,
                    "Trim=" + Trim.ToString().ToLowerInvariant(),
                    "RemoveEmpty=" + RemoveEmpty.ToString().ToLowerInvariant(),
                    "SplitSize=" + SplitSize,
                    "OutputDelimiter=" + OutputDelimiter
                });
            }
            catch { /* best effort */ }
        }
    }
}
