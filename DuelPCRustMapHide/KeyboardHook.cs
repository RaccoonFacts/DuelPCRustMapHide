using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DuelPCRustMapHide
{
    /// <summary>
    /// Global WH_KEYBOARD_LL hook. Install on the UI thread (needs a message loop).
    /// Handler returns true to block the key on this PC.
    /// </summary>
    internal sealed class KeyboardHook : IDisposable
    {
        public delegate bool KeyHandler(int vk, bool down);
        public KeyHandler Handler;

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        private const uint LLKHF_INJECTED = 0x10;

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);

        private readonly LowLevelKeyboardProc _proc;   // rooted for the hook's lifetime
        private IntPtr _hook;

        public KeyboardHook()
        {
            _proc = HookProc;
            using (var p = Process.GetCurrentProcess())
            using (var m = p.MainModule)
                _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(m.ModuleName), 0);
            if (_hook == IntPtr.Zero)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && Handler != null)
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if ((k.flags & LLKHF_INJECTED) == 0)
                {
                    int m = wParam.ToInt32();
                    bool down = m == WM_KEYDOWN || m == WM_SYSKEYDOWN;
                    bool up = m == WM_KEYUP || m == WM_SYSKEYUP;
                    if ((down || up) && Handler((int)k.vkCode, down))
                        return (IntPtr)1;
                }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
        }
    }

    /// <summary>Is RustClient.exe the foreground window? Cached per PID.</summary>
    internal static class RustFocus
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        private static uint _pid;
        private static bool _isRust;

        public static bool IsRustFocused()
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            if (pid == 0) return false;
            if (pid == _pid) return _isRust;
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                    _isRust = p.ProcessName.Equals("RustClient", StringComparison.OrdinalIgnoreCase);
            }
            catch { _isRust = false; }
            _pid = pid;
            return _isRust;
        }
    }
}
