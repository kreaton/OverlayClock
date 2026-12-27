using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace OverlayClock.Views
{
    /// <summary>
    /// A hex colour text box with a swatch button that opens the Windows colour picker.
    /// </summary>
    public class ColorBox : Grid
    {
        private readonly TextBox _text = new();
        private readonly Button _swatch = new();
        private readonly Border _swatchFill = new();

        // Custom colours in the picker are shared across all fields for this session
        private static readonly int[] CustomColors = new int[16];

        public ColorBox()
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _text.TextChanged += (_, _) => { UpdateSwatch(); TextChanged?.Invoke(this, EventArgs.Empty); };
            SetColumn(_text, 0);
            Children.Add(_text);

            _swatchFill.Width  = 22;
            _swatchFill.Height = 16;
            _swatchFill.BorderBrush     = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88));
            _swatchFill.BorderThickness = new Thickness(1);

            _swatch.Content = _swatchFill;
            _swatch.Margin  = new Thickness(6, 0, 0, 0);
            _swatch.Padding = new Thickness(4, 2, 4, 2);
            _swatch.Cursor  = Cursors.Hand;
            _swatch.ToolTip = "Pick a colour…";
            _swatch.Click  += (_, _) => PickColor();
            SetColumn(_swatch, 1);
            Children.Add(_swatch);

            UpdateSwatch();
        }

        public event EventHandler? TextChanged;

        public string Text
        {
            get => _text.Text;
            set => _text.Text = value;
        }

        internal static bool TryParse(string s, out Color color)
        {
            color = Colors.Transparent;
            if (string.IsNullOrWhiteSpace(s)) return false;
            try { color = (Color)ColorConverter.ConvertFromString(s.Trim()); return true; }
            catch { return false; }
        }

        private void UpdateSwatch()
        {
            if (TryParse(_text.Text, out var c))
            {
                _swatchFill.Background = new SolidColorBrush(c);
                _swatchFill.Child = null;
            }
            else
            {
                // Empty or invalid: show a white box with a red diagonal ("none")
                _swatchFill.Background = Brushes.White;
                _swatchFill.Child = new System.Windows.Shapes.Line
                {
                    X1 = 0, Y1 = 14, X2 = 20, Y2 = 0,
                    Stroke = Brushes.Red, StrokeThickness = 1
                };
            }
        }

        private void PickColor()
        {
            bool had = TryParse(_text.Text, out var current);
            byte alpha = had ? current.A : (byte)0xFF;

            var cc = new CHOOSECOLOR
            {
                lStructSize  = Marshal.SizeOf<CHOOSECOLOR>(),
                hwndOwner    = new WindowInteropHelper(Window.GetWindow(this)).Handle,
                rgbResult    = had ? (current.R | (current.G << 8) | (current.B << 16)) : 0,
                Flags        = CC_RGBINIT | CC_FULLOPEN | CC_ANYCOLOR,
            };

            var handle = GCHandle.Alloc(CustomColors, GCHandleType.Pinned);
            try
            {
                cc.lpCustColors = handle.AddrOfPinnedObject();
                if (!ChooseColorW(ref cc)) return;
            }
            finally { handle.Free(); }

            byte r = (byte)(cc.rgbResult & 0xFF);
            byte g = (byte)((cc.rgbResult >> 8) & 0xFF);
            byte b = (byte)((cc.rgbResult >> 16) & 0xFF);

            // Keep any alpha the user had typed (#AARRGGBB); otherwise plain #RRGGBB
            _text.Text = alpha == 0xFF
                ? $"#{r:X2}{g:X2}{b:X2}"
                : $"#{alpha:X2}{r:X2}{g:X2}{b:X2}";
        }

        // ── Win32 colour dialog ────────────────────────────────────────────────
        private const int CC_RGBINIT  = 0x00000001;
        private const int CC_FULLOPEN = 0x00000002;
        private const int CC_ANYCOLOR = 0x00000100;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CHOOSECOLOR
        {
            public int    lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public int    rgbResult;
            public IntPtr lpCustColors;
            public int    Flags;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ChooseColorW(ref CHOOSECOLOR cc);
    }
}
