// Windows API: 키 입력 보내기, 전역 마우스 감지, 단축키
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Saenggibu
{
    public static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public InputUnion U; }

        [StructLayout(LayoutKind.Explicit)]
        struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
        const uint KEYEVENTF_EXTENDEDKEY = 0x1, KEYEVENTF_KEYUP = 0x2;
        const uint MOUSEEVENTF_LEFTDOWN = 0x2, MOUSEEVENTF_LEFTUP = 0x4;

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        static readonly HashSet<ushort> Extended = new HashSet<ushort> { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E };

        static INPUT Key(ushort vk, bool up)
        {
            var i = new INPUT { type = INPUT_KEYBOARD };
            i.U.ki.wVk = vk;
            i.U.ki.dwFlags = (up ? KEYEVENTF_KEYUP : 0) | (Extended.Contains(vk) ? KEYEVENTF_EXTENDEDKEY : 0);
            return i;
        }

        static void Send(List<INPUT> l)
        {
            if (l.Count == 0) return;
            SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        /// 키 한 번 누르기 (수정키와 함께)
        public static void Press(Keys key, bool ctrl, bool shift, bool alt)
        {
            var l = new List<INPUT>();
            if (ctrl) l.Add(Key(0x11, false));
            if (shift) l.Add(Key(0x10, false));
            if (alt) l.Add(Key(0x12, false));
            l.Add(Key((ushort)key, false));
            l.Add(Key((ushort)key, true));
            if (alt) l.Add(Key(0x12, true));
            if (shift) l.Add(Key(0x10, true));
            if (ctrl) l.Add(Key(0x11, true));
            Send(l);
        }

        public static void CtrlV() { Press(Keys.V, true, false, false); }
        public static void CtrlA() { Press(Keys.A, true, false, false); }

        /// 사용자가 누르고 있는 Ctrl/Shift/Alt/Win 키를 뗄 때까지 잠깐 기다림
        public static void WaitModifiersReleased(int maxMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < maxMs)
            {
                bool any = false;
                foreach (int vk in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C })
                    if ((GetAsyncKeyState(vk) & 0x8000) != 0) any = true;
                if (!any) return;
                Thread.Sleep(20);
            }
        }

        public static void Click(int x, int y)
        {
            SetCursorPos(x, y);
            var a = new INPUT { type = INPUT_MOUSE }; a.U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
            var b = new INPUT { type = INPUT_MOUSE }; b.U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
            Send(new List<INPUT> { a, b });
        }

        public static bool IsOwnWindow(IntPtr h)
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            return pid == (uint)Process.GetCurrentProcess().Id;
        }

        /// "{TAB}", "{TAB 2}{DOWN}", "{ENTER}" 같은 이동 키 문자열 해석
        public static List<Keys> ParseKeys(string spec)
        {
            var names = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
            {
                { "TAB", Keys.Tab }, { "ENTER", Keys.Enter }, { "DOWN", Keys.Down }, { "UP", Keys.Up },
                { "LEFT", Keys.Left }, { "RIGHT", Keys.Right }, { "HOME", Keys.Home }, { "END", Keys.End },
                { "PGDN", Keys.PageDown }, { "PGUP", Keys.PageUp }, { "SPACE", Keys.Space }, { "ESC", Keys.Escape },
            };
            var list = new List<Keys>();
            foreach (Match m in Regex.Matches(spec ?? "", @"\{([A-Za-z]+)(?:\s+(\d+))?\}"))
            {
                Keys k;
                if (!names.TryGetValue(m.Groups[1].Value, out k)) continue;
                int n = m.Groups[2].Success ? Math.Min(20, int.Parse(m.Groups[2].Value)) : 1;
                for (int i = 0; i < n; i++) list.Add(k);
            }
            return list;
        }

        public static void PressAll(List<Keys> keys, int gapMs)
        {
            foreach (var k in keys)
            {

                Press(k, false, false, false);
                if (gapMs > 0) Thread.Sleep(gapMs);
            }
        }

        public static uint VkFromName(string name)
        {
            Keys k;
            if (Enum.TryParse(name, true, out k)) return (uint)k;
            return (uint)Keys.F9;
        }

        /* ---------- 전역 마우스 감지 (나이스 첫 칸 클릭을 기다릴 때만 켬) ---------- */
        delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

        public class MouseWatcher : IDisposable
        {
            const int WH_MOUSE_LL = 14, WM_LBUTTONUP = 0x0202, WM_RBUTTONUP = 0x0205;
            IntPtr hook = IntPtr.Zero;
            readonly HookProc proc;
            public event Action LeftUp;
            public event Action RightUp;

            public MouseWatcher()
            {
                proc = Callback;
                hook = SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0);
            }

            IntPtr Callback(int n, IntPtr w, IntPtr l)
            {
                if (n >= 0)
                {
                    int msg = w.ToInt32();
                    if (msg == WM_LBUTTONUP && LeftUp != null) LeftUp();
                    else if (msg == WM_RBUTTONUP && RightUp != null) RightUp();
                }
                return CallNextHookEx(hook, n, w, l);
            }

            public void Dispose()
            {
                if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            }
        }
    }
}
