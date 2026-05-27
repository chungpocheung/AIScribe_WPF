using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace AIScribe_WPF.Helpers
{
    public static class WindowHelper
    {
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint SWP_NOZORDER = 0x0004;

        // Shows target on the same monitor as source, then maximizes it.
        public static void OpenOnSameMonitor(Window source, Window target)
        {
            target.Show();

            var sourceHandle = new WindowInteropHelper(source).Handle;
            var monitor = MonitorFromWindow(sourceHandle, MONITOR_DEFAULTTONEAREST);

            var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfo(monitor, ref mi);

            var targetHandle = new WindowInteropHelper(target).Handle;
            SetWindowPos(targetHandle, IntPtr.Zero,
                mi.rcWork.left, mi.rcWork.top,
                mi.rcWork.right - mi.rcWork.left,
                mi.rcWork.bottom - mi.rcWork.top,
                SWP_NOZORDER);

            target.WindowState = WindowState.Maximized;
        }
    }
}
