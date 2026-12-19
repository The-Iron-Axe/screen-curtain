using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ScreenCurtain
{
    internal static class Native
    {
        internal const int WM_HOTKEY = 0x0312;
        internal const int GWL_EXSTYLE = -20;
        internal const long WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
        internal const long WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
        internal static readonly IntPtr Topmost = new IntPtr(-1);
        internal static readonly uint ShowMessage = RegisterWindowMessage("ScreenCurtain.ShowController.v1");

        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] internal static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] internal static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetLong64(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetLong64(IntPtr h, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetLong32(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetLong32(IntPtr h, int index, int value);
        [DllImport("user32.dll")] internal static extern int GetWindowRgn(IntPtr h, IntPtr region);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] internal static extern bool PtInRegion(IntPtr region, int x, int y);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr value);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);
        [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int Left, Top, Right, Bottom; }

        internal static int PixelsAt(Point screenPoint, int logicalPixels, int fallbackDpi)
        {
            uint dpi = (uint)Math.Max(96, fallbackDpi);
            try
            {
                uint x, y;
                if (GetDpiForMonitor(MonitorFromPoint(screenPoint, 2), 0, out x, out y) == 0 && x > 0) dpi = x;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return Math.Max(1, (int)Math.Round(logicalPixels * dpi / 96.0));
        }

        internal static long GetStyle(IntPtr h) { return IntPtr.Size == 8 ? GetLong64(h, GWL_EXSTYLE).ToInt64() : GetLong32(h, GWL_EXSTYLE); }
        internal static void SetStyle(IntPtr h, long value)
        {
            if (IntPtr.Size == 8) SetLong64(h, GWL_EXSTYLE, new IntPtr(value));
            else SetLong32(h, GWL_EXSTYLE, (int)value);
        }
        internal static void Raise(IntPtr h) { SetWindowPos(h, Topmost, 0, 0, 0, 0, 0x0013); }
        internal static void Place(IntPtr h, Rectangle r) { SetWindowPos(h, Topmost, r.X, r.Y, r.Width, r.Height, 0x0010); }
        internal static void EnableDpi()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch (EntryPointNotFoundException) { }
            SetProcessDPIAware();
        }
    }
}
