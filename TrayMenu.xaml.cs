using System.Windows;
using System.Windows.Threading;

namespace ColorPicker;

internal partial class TrayMenu : System.Windows.Controls.ContextMenu, IDisposable
{
    private readonly Action pick;
    private readonly Action history;
    private readonly Action exit;
    private DispatcherOperation? pendingOpen;
    private bool disposed;

    internal TrayMenu(Action pick, Action history, Action exit)
    {
        this.pick = pick;
        this.history = history;
        this.exit = exit;
        InitializeComponent();
        InterfacePalette.ApplyHighContrast(Resources);
        if (SystemParameters.HighContrast)
        {
            Resources["TraySurfaceBrush"] = System.Windows.SystemColors.WindowBrush;
            Resources["TrayBorderBrush"] = System.Windows.SystemColors.WindowTextBrush;
            Resources["TrayHoverBrush"] = System.Windows.SystemColors.HighlightBrush;
            Resources["TrayHoverTextBrush"] = System.Windows.SystemColors.HighlightTextBrush;
            Resources["TrayFocusBrush"] = System.Windows.SystemColors.HighlightTextBrush;
        }

        Opened += (_, _) => PickItem.Focus();
    }

    internal void ShowPickShortcut(string shortcut) => PickItem.InputGestureText = shortcut;

    internal void OpenFromTray()
    {
        if (!disposed && pendingOpen is null && !IsOpen)
        {
            // Let NotifyIcon finish its foreground-window handling before opening the WPF popup.
            pendingOpen = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                pendingOpen = null;
                if (!disposed)
                {
                    IsOpen = true;
                }
            }));
        }
    }

    internal bool Dismiss()
    {
        pendingOpen?.Abort();
        pendingOpen = null;
        bool wasOpen = IsOpen;
        IsOpen = false;
        return wasOpen;
    }

    private void PickColor(object sender, RoutedEventArgs e) => RunAfterClosing(pick);
    private void OpenHistory(object sender, RoutedEventArgs e) => RunAfterClosing(history);
    private void ExitApplication(object sender, RoutedEventArgs e) => RunAfterClosing(exit);

    private void RunAfterClosing(Action action)
    {
        Dismiss();
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (!disposed)
            {
                action();
            }
        }));
    }

    public void Dispose()
    {
        disposed = true;
        Dismiss();
    }
}
