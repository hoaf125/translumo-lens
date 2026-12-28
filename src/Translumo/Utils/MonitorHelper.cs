using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Translumo.Utils
{
    /// <summary>
    /// Monitor and window bounds in device pixels
    /// </summary>
    internal static class MonitorHelper
    {
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect WorkArea;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

        /// <summary>
        /// Makes the window invisible for screen capturing. The window must already have a handle
        /// </summary>
        public static bool ExcludeFromCapture(Window window)
        {
            return SetWindowDisplayAffinity(new WindowInteropHelper(window).Handle, WDA_EXCLUDEFROMCAPTURE);
        }

        public static Rectangle GetMonitorUnderCursor()
        {
            GetCursorPos(out var point);

            return GetInfo(point).Monitor.ToRectangle();
        }

        public static Rectangle GetWorkArea(Rectangle area)
        {
            return GetInfo(new NativePoint() { X = area.X + area.Width / 2, Y = area.Y + area.Height / 2 }).WorkArea.ToRectangle();
        }

        public static System.Drawing.Point GetCursorPosition()
        {
            GetCursorPos(out var point);

            return new System.Drawing.Point(point.X, point.Y);
        }

        public static Rectangle GetBounds(Window window)
        {
            GetWindowRect(new WindowInteropHelper(window).Handle, out var rect);

            return rect.ToRectangle();
        }

        public static void SetBounds(Window window, Rectangle bounds)
        {
            SetWindowPos(new WindowInteropHelper(window).Handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                SWP_NOZORDER | SWP_NOACTIVATE);
        }

        /// <summary>
        /// Finds a position below the target area or above it. If there is no room, the target area is covered
        /// </summary>
        public static System.Windows.Point GetPositionNextTo(Rect target, Rect workArea, System.Windows.Size size, double gap)
        {
            var top = target.Bottom + gap;
            if (top + size.Height > workArea.Bottom - gap && target.Y - gap - size.Height >= workArea.Y + gap)
            {
                top = target.Y - gap - size.Height;
            }

            return new System.Windows.Point(
                Math.Max(workArea.X + gap, Math.Min(target.X, workArea.Right - gap - size.Width)),
                Math.Max(workArea.Y + gap, Math.Min(top, workArea.Bottom - gap - size.Height)));
        }

        private static MonitorInfo GetInfo(NativePoint point)
        {
            var info = new MonitorInfo() { Size = Marshal.SizeOf<MonitorInfo>() };
            GetMonitorInfo(MonitorFromPoint(point, MONITOR_DEFAULTTONEAREST), ref info);

            return info;
        }
    }
}
