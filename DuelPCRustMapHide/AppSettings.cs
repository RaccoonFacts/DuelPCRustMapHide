using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DuelPCRustMapHide
{
    /// <summary>Plain key=value settings in %AppData%\DuelPCRustMapHide\settings.ini.</summary>
    internal sealed class AppSettings
    {
        public string Port = "";
        public int TriggerVk = 0x47;          // G (Rust map)
        public int Mode = 0;                  // 0 = hold map, 1 = toggle, 2 = mirror
        public byte KeyA = 0xF0;              // KEY_F13
        public byte KeyB = 0xF1;              // KEY_F14
        public bool RustOnly = true;
        public bool BlockOnGamePc = false;
        public bool Music = false;

        private static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "DuelPCRustMapHide", "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                string v;
                int i;
                if (d.TryGetValue("Port", out v)) s.Port = v;
                if (d.TryGetValue("TriggerVk", out v) && int.TryParse(v, out i)) s.TriggerVk = i;
                if (d.TryGetValue("Mode", out v) && int.TryParse(v, out i)) s.Mode = Math.Max(0, Math.Min(2, i));
                if (d.TryGetValue("KeyA", out v) && int.TryParse(v, out i)) s.KeyA = (byte)i;
                if (d.TryGetValue("KeyB", out v) && int.TryParse(v, out i)) s.KeyB = (byte)i;
                if (d.TryGetValue("RustOnly", out v)) s.RustOnly = v == "1";
                if (d.TryGetValue("BlockOnGamePc", out v)) s.BlockOnGamePc = v == "1";
                if (d.TryGetValue("Music", out v)) s.Music = v == "1";
            }
            catch { /* corrupt file -> defaults */ }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, new[]
                {
                    "Port=" + Port,
                    "TriggerVk=" + TriggerVk.ToString(CultureInfo.InvariantCulture),
                    "Mode=" + Mode.ToString(CultureInfo.InvariantCulture),
                    "KeyA=" + KeyA.ToString(CultureInfo.InvariantCulture),
                    "KeyB=" + KeyB.ToString(CultureInfo.InvariantCulture),
                    "RustOnly=" + (RustOnly ? "1" : "0"),
                    "BlockOnGamePc=" + (BlockOnGamePc ? "1" : "0"),
                    "Music=" + (Music ? "1" : "0"),
                });
            }
            catch { }
        }
    }
}
