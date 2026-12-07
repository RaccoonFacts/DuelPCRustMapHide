using System.Collections.Generic;
using System.Windows.Forms;

namespace DuelPCRustMapHide
{
    /// <summary>A key the Leonardo can press on the stream PC (Arduino Keyboard.h code).</summary>
    internal sealed class OutKey
    {
        public readonly string Name;
        public readonly byte Code;
        public OutKey(string name, byte code) { Name = name; Code = code; }
        public override string ToString() { return Name; }
    }

    /// <summary>A trigger key on the gaming PC (Windows virtual-key code).</summary>
    internal sealed class TriggerKey
    {
        public readonly string Name;
        public readonly int Vk;
        public TriggerKey(string name, int vk) { Name = name; Vk = vk; }
        public override string ToString() { return Name; }
    }

    internal static class KeyTables
    {
        public static List<OutKey> BuildOutputKeys()
        {
            var list = new List<OutKey>();
            // F13-F24: no physical key, nothing else listens to them. Ideal for OBS hotkeys.
            for (int i = 0; i < 12; i++) list.Add(new OutKey("F" + (13 + i), (byte)(0xF0 + i)));
            for (int i = 0; i < 12; i++) list.Add(new OutKey("F" + (1 + i), (byte)(0xC2 + i)));
            list.Add(new OutKey("INSERT", 0xD1));
            list.Add(new OutKey("HOME", 0xD2));
            list.Add(new OutKey("PAGE UP", 0xD3));
            list.Add(new OutKey("DELETE", 0xD4));
            list.Add(new OutKey("END", 0xD5));
            list.Add(new OutKey("PAGE DOWN", 0xD6));
            for (char c = 'A'; c <= 'Z'; c++) list.Add(new OutKey(c.ToString(), (byte)char.ToLowerInvariant(c)));
            for (char c = '0'; c <= '9'; c++) list.Add(new OutKey(c.ToString(), (byte)c));
            return list;
        }

        public static List<TriggerKey> BuildTriggerKeys()
        {
            var list = new List<TriggerKey>();
            for (char c = 'A'; c <= 'Z'; c++) list.Add(new TriggerKey(c.ToString(), c));
            for (char c = '0'; c <= '9'; c++) list.Add(new TriggerKey(c.ToString(), c));
            for (int i = 0; i < 24; i++) list.Add(new TriggerKey("F" + (i + 1), (int)Keys.F1 + i));
            list.Add(new TriggerKey("TAB", (int)Keys.Tab));
            list.Add(new TriggerKey("CAPS LOCK", (int)Keys.CapsLock));
            list.Add(new TriggerKey("LEFT ALT", (int)Keys.LMenu));
            list.Add(new TriggerKey("NUMPAD 0", (int)Keys.NumPad0));
            list.Add(new TriggerKey("INSERT", (int)Keys.Insert));
            list.Add(new TriggerKey("HOME", (int)Keys.Home));
            list.Add(new TriggerKey("PAGE UP", (int)Keys.PageUp));
            list.Add(new TriggerKey("DELETE", (int)Keys.Delete));
            list.Add(new TriggerKey("END", (int)Keys.End));
            list.Add(new TriggerKey("PAGE DOWN", (int)Keys.PageDown));
            return list;
        }

        public static string VkName(int vk)
        {
            foreach (var t in BuildTriggerKeys()) if (t.Vk == vk) return t.Name;
            return ((Keys)vk).ToString().ToUpperInvariant();
        }
    }
}
