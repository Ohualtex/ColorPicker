using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;

namespace ColorPicker;

internal partial class ColorDetailsWindow : Window
{
    private readonly Func<string, bool> copy;
    private readonly ColorActionFeedback feedback;

    internal ColorDetailsWindow(Func<string, bool> copy)
    {
        this.copy = copy;
        InitializeComponent();
        InterfacePalette.ApplyHighContrast(Resources);
        InterfacePalette.ThemeTitleBar(this);
        feedback = new ColorActionFeedback(Status);
        ContentRendered += (_, _) => PlaceBesideOwner();
        Closed += (_, _) => feedback.Clear();
    }

    private void PlaceBesideOwner()
    {
        if (Owner is not { IsVisible: true } owner)
        {
            return;
        }

        WpfPoint leftEdge = owner.PointToScreen(new WpfPoint(0, 0));
        WpfPoint rightEdge = owner.PointToScreen(new WpfPoint(owner.ActualWidth, 0));
        var workArea = Screen.FromPoint(new System.Drawing.Point((int)((leftEdge.X + rightEdge.X) / 2),
            (int)leftEdge.Y)).WorkingArea;
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        int width = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        int height = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        int gap = (int)Math.Ceiling(12 * dpi.DpiScaleX);
        int x = (int)Math.Ceiling(rightEdge.X) + gap;
        if (x + width > workArea.Right)
        {
            x = (int)Math.Floor(leftEdge.X) - gap - width;
            if (x < workArea.Left)
            {
                return;
            }
        }

        int y = Math.Clamp((int)leftEdge.Y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height));
        NativeMethods.SetWindowPos(new WindowInteropHelper(this).Handle, 0, x, y, 0, 0, NativeMethods.WindowMoveOnly);
    }

    internal void ShowColor(string hex)
    {
        var color = new ColorFormats(hex);
        feedback.Clear();
        SelectedHex.Text = color.Hex;
        Swatch.Background = new SolidColorBrush(WpfColor.FromRgb(color.Red, color.Green, color.Blue));
        Formats.ItemsSource = new[]
        {
            new FormatRow("HEX", color.Hex),
            new FormatRow("RGB", color.Rgb),
            new FormatRow("HSL", color.Hsl),
        };
    }

    private void CopyFormat(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { DataContext: FormatRow format } button)
        {
            feedback.Copy(button, format.Value, copy);
        }
    }

    private void CloseOnEscape(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private sealed record FormatRow(string Label, string Value)
    {
        public string CopyLabel => $"Copy {Label}";
    }
}
