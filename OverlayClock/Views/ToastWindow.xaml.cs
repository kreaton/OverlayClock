using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using OverlayClock.Services;

namespace OverlayClock.Views
{
    /// <summary>
    /// The pop-up for an alarm that went off. It is the app's own window rather than a Windows notification,
    /// because those are hidden by Do not disturb. It never takes the focus from the app you are working in.
    /// </summary>
    public partial class ToastWindow : Window
    {
        public event Action? Dismissed;
        public event Action? SecondClicked;

        public ToastWindow(AlarmEvent alarmEvent, Color color, string? secondButton)
        {
            InitializeComponent();
            ColorBar.Background  = new SolidColorBrush(color);
            TxtTitle.Text        = string.IsNullOrWhiteSpace(alarmEvent.Title) ? "Alarm" : alarmEvent.Title;
            TxtMessage.Text      = alarmEvent.Message;
            BtnSecond.Content    = secondButton;
            BtnSecond.Visibility = secondButton != null ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnDismiss_Click(object sender, RoutedEventArgs e) => Dismissed?.Invoke();
        private void BtnSecond_Click(object sender, RoutedEventArgs e) => SecondClicked?.Invoke();

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            Dismissed?.Invoke();      // closed with Alt+F4; does nothing if it was dismissed already
        }

        // An open dialog such as Settings disables the app's other windows. An alarm must still be possible to stop.
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ((HwndSource)PresentationSource.FromVisual(this)).AddHook(WndProc);
        }

        private const int WM_ENABLE = 0x000A;

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_ENABLE && wParam == IntPtr.Zero)
                Dispatcher.BeginInvoke(() => EnableWindow(hwnd, true));
            return IntPtr.Zero;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnableWindow(IntPtr hWnd, [MarshalAs(UnmanagedType.Bool)] bool enable);
    }
}
