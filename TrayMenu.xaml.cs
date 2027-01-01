using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ColorPicker;

internal partial class TrayMenu : Window, IDisposable
{
    private readonly Action pick;
    private readonly Action history;
    private readonly Action settings;
    private readonly Action exit;
    private readonly NativeMethods.MouseHook outsideClick;
    private DispatcherOperation? pendingOpen;
    private DispatcherOperation? pendingDismiss;
    private System.Drawing.Rectangle screenBounds;
    private nint outsideClickHook;
    private bool disposed;

    internal TrayMenu(Action pick, Action history, Action settings, Action exit)
    {
        this.pick = pick;
        this.history = history;
        this.settings = settings;
        this.exit = exit;
        outsideClick = HandleOutsideClick;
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

        Deactivated += (_, _) => Dismiss();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Dismiss();
            }
        };
    }

    internal void ShowPickShortcut(string? shortcut)
    {
        PickShortcut.Text = shortcut;
        PickShortcut.Visibility = shortcut is null ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void OpenFromTray(System.Drawing.Point anchor)
    {
        if (!disposed && pendingOpen is null && !IsVisible)
        {
            // Open after NotifyIcon returns from the shell's mouse callback.
            pendingOpen = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                pendingOpen = null;
                ShowAt(anchor);
            }));
        }
    }

    private void ShowAt(System.Drawing.Point anchor)
    {
        var area = Screen.FromPoint(anchor).WorkingArea;
        nint handle = new WindowInteropHelper(this).EnsureHandle();
        Opacity = 0;

        // Move the hidden HWND first so WPF measures the menu at the target monitor's DPI.
        NativeMethods.SetWindowPos(handle, 0, area.Left, area.Top, 0, 0, NativeMethods.WindowMoveOnly);
        Show();
        UpdateLayout();

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        int width = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        int height = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        int gap = (int)Math.Ceiling(4 * dpi.DpiScaleY);
        int left = Math.Clamp(anchor.X - width, area.Left, Math.Max(area.Left, area.Right - width));
        int above = Math.Min(anchor.Y, area.Bottom) - height - gap;
        int top = above >= area.Top ? above : anchor.Y + gap;
        top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - height));
        if (!NativeMethods.SetWindowPos(handle, 0, left, top, 0, 0, NativeMethods.WindowMoveOnly))
        {
            Dismiss();
            return;
        }

        if (!IsActive && !Activate())
        {
            Dismiss();
            return;
        }

        screenBounds = new System.Drawing.Rectangle(left, top, width, height);
        if (outsideClickHook == 0)
        {
            outsideClickHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLowLevel,
                outsideClick, NativeMethods.GetModuleHandle(0), 0);
        }

        Opacity = 1;
        MenuSurface.Focus();
    }

    private nint HandleOutsideClick(int code, nint message, nint data)
    {
        if (code >= 0 && pendingDismiss is null && IsVisible &&
            (int)message is NativeMethods.WmLeftDown or NativeMethods.WmRightDown
                or NativeMethods.WmMiddleDown or NativeMethods.WmXButtonDown)
        {
            var click = Marshal.PtrToStructure<NativeMethods.MouseHookData>(data);
            if (!screenBounds.Contains(click.X, click.Y))
            {
                // Keep the hook callback short and let the original click reach its target.
                pendingDismiss = Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() =>
                {
                    pendingDismiss = null;
                    Dismiss();
                }));
            }
        }

        return NativeMethods.CallNextHookEx(0, code, message, data);
    }

    internal bool Dismiss()
    {
        pendingOpen?.Abort();
        pendingOpen = null;
        pendingDismiss?.Abort();
        pendingDismiss = null;
        if (outsideClickHook != 0)
        {
            const int invalidHookHandle = 1404;
            if (NativeMethods.UnhookWindowsHookEx(outsideClickHook) || Marshal.GetLastWin32Error() == invalidHookHandle)
            {
                outsideClickHook = 0;
            }
        }

        bool wasOpen = IsVisible;
        if (wasOpen)
        {
            Hide();
        }
        return wasOpen;
    }

    private void PickColor(object sender, RoutedEventArgs e) => RunAfterClosing(pick);
    private void OpenHistory(object sender, RoutedEventArgs e) => RunAfterClosing(history);
    private void OpenSettings(object sender, RoutedEventArgs e) => RunAfterClosing(settings);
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
        Close();
    }
}
