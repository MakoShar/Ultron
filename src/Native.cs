using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Ultron
{
    internal static class Native
    {
        internal const int Layered = 0x80000;
        internal const int ToolWindow = 0x80;
        internal const int NoActivate = 0x08000000;
        internal const int MouseActivateMessage = 0x21;
        internal const int MouseActivateNoActivate = 3;
        internal const int HotKeyMessage = 0x0312;
        internal const uint AltNoRepeat = 0x4001;
        private const int ExtendedFrameBounds = 9;
        private const int Cloaked = 14;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Position
        {
            internal int X, Y;
            internal Position(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Size
        {
            internal int Width, Height;
            internal Size(int width, int height) { Width = width; Height = height; }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Blend
        {
            internal byte Operation, Flags, Opacity, AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapInfo
        {
            internal uint HeaderSize;
            internal int Width, Height;
            internal ushort Planes, BitsPerPixel;
            internal uint Compression, ImageSize;
            internal int XPixelsPerMeter, YPixelsPerMeter;
            internal uint ColorsUsed, ColorsImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect
        {
            internal int Left, Top, Right, Bottom;
        }

        internal delegate bool WindowVisitor(IntPtr window, IntPtr data);

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPoint(Position point);

        [DllImport("user32.dll")]
        internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int metric);

        internal static bool PrimaryButtonDown()
        {
            const int swapButton = 23;
            int virtualKey = GetSystemMetrics(swapButton) == 0 ? 1 : 2;
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        [DllImport("user32.dll")]
        internal static extern bool EnumWindows(WindowVisitor visitor, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out WindowRect rect);

        [DllImport("user32.dll")]
        private static extern int GetWindowThreadProcessId(IntPtr window, out int processId);

        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int GetDwmRect(IntPtr window, int attribute, out WindowRect rect, int bytes);

        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int GetDwmInt(IntPtr window, int attribute, out int value, int bytes);

        internal static bool TryGetWindowBounds(IntPtr window, int ownProcessId, out Rectangle bounds)
        {
            bounds = Rectangle.Empty;
            int processId;
            GetWindowThreadProcessId(window, out processId);
            if (processId == ownProcessId || window == GetShellWindow() ||
                !IsWindowVisible(window) || IsIconic(window))
                return false;

            int cloaked;
            if (GetDwmInt(window, Cloaked, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;

            WindowRect rect;
            if (GetDwmRect(window, ExtendedFrameBounds, out rect, Marshal.SizeOf(typeof(WindowRect))) != 0 &&
                !GetWindowRect(window, out rect))
                return false;

            bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            return bounds.Width >= 120 && bounds.Height >= 80;
        }

        [DllImport("gdi32.dll")]
        internal static extern IntPtr CreateCompatibleDC(IntPtr device);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteDC(IntPtr device);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr CreateDIBSection(IntPtr device, ref BitmapInfo info,
            uint usage, out IntPtr pixels, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr device, IntPtr handle);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteObject(IntPtr handle);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDevice,
            ref Position destination, ref Size size, IntPtr sourceDevice, ref Position source,
            int colorKey, ref Blend blend, int flags);
    }
}
