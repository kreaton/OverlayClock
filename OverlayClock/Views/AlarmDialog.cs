using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace OverlayClock.Views
{
    /// <summary>Small dialog that asks for an alarm duration in minutes.</summary>
    public sealed class AlarmDialog : Window
    {
        private readonly TextBox _input;

        public int Minutes { get; private set; }

        public AlarmDialog(int initialMinutes)
        {
            Title = "Set alarm";
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Topmost = true;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI");

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock
            {
                Text = "Alarm in how many minutes? (1–1440)",
                Margin = new Thickness(0, 0, 0, 6)
            });

            _input = new TextBox { Text = initialMinutes.ToString(), Width = 220 };
            _input.PreviewTextInput += (_, e) => e.Handled = !int.TryParse(e.Text, out int _);
            panel.Children.Add(_input);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            var ok = new Button { Content = "Start", Width = 75, IsDefault = true };
            ok.Click += Ok_Click;
            var cancel = new Button { Content = "Cancel", Width = 75, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);

            Content = panel;
            Loaded += (_, _) => { _input.Focus(); _input.SelectAll(); Keyboard.Focus(_input); };
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(_input.Text, out int m) && m is >= 1 and <= 1440)
            {
                Minutes = m;
                DialogResult = true;
                return;
            }

            MessageBox.Show(this, "Enter a whole number of minutes from 1 to 1440.", "Set alarm",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
            _input.Focus();
            _input.SelectAll();
        }
    }
}
