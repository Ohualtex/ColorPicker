using System.Windows.Threading;
using WpfButton = System.Windows.Controls.Button;
using WpfTextBlock = System.Windows.Controls.TextBlock;

namespace ColorPicker;

internal sealed class ColorActionFeedback
{
    private readonly WpfTextBlock status;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private WpfButton? copiedButton;
    private object? originalIcon;

    internal ColorActionFeedback(WpfTextBlock status)
    {
        this.status = status;
        timer.Tick += (_, _) => Clear();
    }

    internal void Copy(WpfButton button, string value, Func<string, bool> copy)
    {
        bool copied = copy(value);
        Show(copied ? $"Copied {value}" : "Could not copy to the clipboard.", copied);
        if (copied)
        {
            copiedButton = button;
            originalIcon = button.Content;
            button.Content = button.FindResource("CopiedGlyph");
        }
    }

    internal void Show(string message, bool dismiss)
    {
        Clear();
        status.Text = message;
        if (dismiss)
        {
            timer.Start();
        }
    }

    internal void Clear()
    {
        timer.Stop();
        status.Text = string.Empty;
        if (copiedButton is not null)
        {
            copiedButton.Content = originalIcon;
            copiedButton = null;
            originalIcon = null;
        }
    }
}
