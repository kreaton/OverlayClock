using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace OverlayClock.Views
{
    // Where the clock is on the screen. Uses Windows' own pixel positions, because WPF's depend on the scaling
    // of the monitor the window happens to be on.
    public partial class MainWindow
    {
        private IntPtr Handle => new WindowInteropHelper(this).Handle;

        // The saved position is in units of the main monitor's scaling
        private static double PixelsPerUnit => GetDpiForSystem() / 96.0;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            MoveToSavedPosition();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        protected override void OnClosed(EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _settingsWindow?.Close();
            base.OnClosed(e);
        }

        // A monitor was connected or disconnected: go back to where the user put the clock, if that is still on a screen
        private async void OnDisplaySettingsChanged(object? sender, EventArgs e)
        {
            await Task.Delay(1000);      // Windows moves windows around itself first
            await Dispatcher.InvokeAsync(() =>
            {
                if (Handle == IntPtr.Zero) return;
                MoveToSavedPosition();
                BringOnScreen();
            });
        }

        /// <summary>Makes sure the clock can be seen: on a screen, and in front of other windows.</summary>
        public void ShowYourself()
        {
            BringOnScreen();
            Topmost = true;
            UpdateTopmost();
        }

        /// <summary>
        /// Remembers where the user dragged the clock to. Moves the app makes itself aren't saved, so the clock
        /// returns to its place when a monitor is connected again.
        /// </summary>
        private void SavePosition()
        {
            if (!GetWindowRect(Handle, out var window)) return;
            double left = window.Left / PixelsPerUnit, top = window.Top / PixelsPerUnit;
            if (left == _settings.WindowLeft && top == _settings.WindowTop) return;

            _settings.WindowLeft = left;
            _settings.WindowTop  = top;
            _settings.Save();
        }

        private void MoveToSavedPosition() =>
            MoveTo(ToPixels(_settings.WindowLeft), ToPixels(_settings.WindowTop));

        private static int ToPixels(double units) => (int)Math.Round(Math.Clamp(units * PixelsPerUnit, -100_000, 100_000));

        // Hanging over an edge is fine, but if the middle of the clock is on no screen, it moves to the nearest one
        private void BringOnScreen()
        {
            if (!GetWindowRect(Handle, out var window)) return;
            int width = window.Right - window.Left, height = window.Bottom - window.Top;
            var middle = new POINT { X = window.Left + width / 2, Y = window.Top + height / 2 };
            if (MonitorFromPoint(middle, MONITOR_DEFAULTTONULL) != IntPtr.Zero) return;

            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(MonitorFromPoint(middle, MONITOR_DEFAULTTONEAREST), ref info)) return;
            var area = info.Work;
            MoveTo(Math.Max(area.Left, Math.Min(window.Left, area.Right - width)),
                   Math.Max(area.Top, Math.Min(window.Top, area.Bottom - height)));
        }

        /// <summary>Puts a window next to the clock on the same monitor, on the side with the most room.</summary>
        private void PlaceBesideClock(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            if (!GetWindowRect(Handle, out var clock)
                || !GetMonitorInfo(MonitorFromWindow(Handle, MONITOR_DEFAULTTONEAREST), ref info)) return;

            // First onto the monitor, because its scaling decides how large the window is
            var area = info.Work;
            MoveTo(handle, area.Left, area.Top);
            if (!GetWindowRect(handle, out var size)) return;
            int width = size.Right - size.Left, height = size.Bottom - size.Top;

            int gap  = (int)(12 * PixelsPerUnit);
            bool right = area.Right - clock.Right >= clock.Left - area.Left;
            int x = right ? clock.Right + gap : clock.Left - gap - width;
            int y = (clock.Top + clock.Bottom - height) / 2;
            MoveTo(handle, Math.Max(area.Left, Math.Min(x, area.Right - width)),
                           Math.Max(area.Top, Math.Min(y, area.Bottom - height)));
        }

        private void MoveTo(int x, int y) => MoveTo(Handle, x, y);

        private static void MoveTo(IntPtr handle, int x, int y) =>
            SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        // ── Win32 ──────────────────────────────────────────────────────────────
        private const uint MONITOR_DEFAULTTONULL = 0, MONITOR_DEFAULTTONEAREST = 2;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
    }
}
