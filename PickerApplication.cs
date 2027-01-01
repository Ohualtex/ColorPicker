using System.IO;
using System.Runtime.InteropServices;
#if WPF_INTERFACE
using System.Windows.Media.Imaging;
#endif

namespace ColorPicker;

internal sealed class PickerApplication : ApplicationContext
{
    private const int StartHotkey = 1;
    private const int CancelHotkey = 2;
    private const int PickMessage = 0x8001;
    private const int MagnifierMessage = 0x8002;
    private const string PickShortcut = "Ctrl+Shift+C";
    private readonly PreviewWindow preview = new();
    private readonly MagnifierZoom magnifier = new();
    private readonly System.Windows.Forms.Timer updates = new() { Interval = 33 };
    private readonly NativeMethods.MouseHook mouseCallback;
    private readonly MessageWindow messages;
#if !WPF_INTERFACE
    private readonly ContextMenuStrip menu = new();
#endif
    private readonly ColorHistory history = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ColorPicker", "history.json"));
    private readonly NotifyIcon tray;
    private readonly Icon appIcon;
    private HistoryWindow? historyWindow;
#if WPF_INTERFACE
    private readonly BitmapFrame windowIcon;
    private ColorHistoryWindow? colorHistoryWindow;
    private ColorDetailsWindow? colorDetailsWindow;
    private readonly TrayMenu trayMenu;
#endif
    private nint hook;
    private bool active;
    private bool leftDown;
    private bool pickPosted;
    private (Point Position, Color Color)? displayedSample;
    private bool reportedMagnifierUnavailable;
    private PrecisionMotion precisionMotion;
    private bool settingCursor;

    internal PickerApplication()
    {
        using Stream iconStream = typeof(PickerApplication).Assembly.GetManifestResourceStream("ColorPicker.AppIcon.ico")
            ?? throw new InvalidOperationException("The application icon resource is missing.");
        using var sourceIcon = new Icon(iconStream);
        appIcon = (Icon)sourceIcon.Clone();
#if WPF_INTERFACE
        iconStream.Position = 0;
        windowIcon = BitmapFrame.Create(iconStream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        windowIcon.Freeze();
#endif

        mouseCallback = HandleMouse;
        messages = new MessageWindow(this);
        updates.Tick += (_, _) => UpdatePreview();
#if WPF_INTERFACE
        trayMenu = new TrayMenu(() =>
        {
            NativeMethods.DwmFlush();
            StartPicking();
        }, ShowColorHistory, ExitThread) { Icon = windowIcon };
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(trayMenu);
#else
        menu.Items.Add("Pick color", null, (_, _) => StartPicking());
        menu.Items.Add("History", null, (_, _) => ShowHistory());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
#endif
        tray = new NotifyIcon
        {
            Icon = appIcon,
            Text = "Color Picker",
#if !WPF_INTERFACE
            ContextMenuStrip = menu,
#endif
            Visible = true,
        };
        tray.MouseClick += (_, e) =>
        {
#if WPF_INTERFACE
            if (e.Button is MouseButtons.Left or MouseButtons.Right)
            {
                trayMenu.OpenFromTray(Cursor.Position);
            }
#else
            if (e.Button == MouseButtons.Left)
            {
                menu.Show(Cursor.Position);
            }
#endif
        };

        if (NativeMethods.RegisterHotKey(messages.Handle, StartHotkey,
            NativeMethods.ModControl | NativeMethods.ModShift | NativeMethods.ModNoRepeat, (uint)Keys.C))
        {
            tray.Text = $"Color Picker ({PickShortcut})";
#if WPF_INTERFACE
            trayMenu.ShowPickShortcut(PickShortcut);
#endif
        }
        else
        {
            Notify("Ctrl+Shift+C is unavailable. Use Pick color from the system tray menu.");
        }
    }

    private void StartPicking()
    {
        if (active || hook != 0)
        {
            return;
        }

#if WPF_INTERFACE
        if (trayMenu.Dismiss())
        {
            NativeMethods.DwmFlush();
        }
#endif

        if (!NativeMethods.RegisterHotKey(messages.Handle, CancelHotkey, NativeMethods.ModNoRepeat, (uint)Keys.Escape))
        {
            Notify("Color picking could not start because the Esc shortcut is unavailable.");
            return;
        }

        hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLowLevel, mouseCallback, NativeMethods.GetModuleHandle(0), 0);
        if (hook == 0)
        {
            NativeMethods.UnregisterHotKey(messages.Handle, CancelHotkey);
            Notify("Color picking could not start.");
            return;
        }

        active = true;
        magnifier.RestoreCopiedLevels();
        precisionMotion = default;
        displayedSample = null;
        reportedMagnifierUnavailable = false;
        updates.Start();
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (!active || pickPosted)
        {
            return;
        }

        Point pointer = Cursor.Position;
        if (!ShiftIsDown())
        {
            precisionMotion = default;
        }
        if (magnifier.Level >= 0 && !preview.SupportsCenteredOverlay)
        {
            magnifier.Reset();
        }

        MagnifierLayout layout = magnifier.Level >= 0 ? preview.CalculateLens(magnifier) : default;
        int size = magnifier.Level >= 0 ? layout.SampleSize : 1;
        Rectangle sampleArea = PixelSampler.MagnifierBounds(pointer, size);
        if (preview.HideUnexcludedSurfaces(sampleArea))
        {
            NativeMethods.DwmFlush();
        }

        Color?[,]? pixels = size > 1 ? PixelSampler.ReadArea(sampleArea, pointer) : null;
        Color? color = pixels is null
            ? PixelSampler.Read(pointer)
            : pixels[size / 2, size / 2];
        preview.UpdateAt(pointer, color, pixels, layout);
        displayedSample = color is Color rgb ? (pointer, rgb) : null;
    }

    private nint HandleMouse(int code, nint message, nint data)
    {
        if (code >= 0)
        {
            if (message == NativeMethods.WmMouseMove && active && !settingCursor && HandlePrecisionMove(data))
            {
                return 1;
            }

            if (message == NativeMethods.WmMouseWheel && active)
            {
                var mouse = Marshal.PtrToStructure<NativeMethods.MouseHookData>(data);
                int delta = unchecked((short)(mouse.MouseData >> 16));
                if (delta != 0 && NativeMethods.PostMessage(messages.Handle, MagnifierMessage, delta, ShiftIsDown() ? 1 : 0))
                {
                    return 1;
                }
            }

            if (message == NativeMethods.WmLeftDown && (active || leftDown))
            {
                leftDown = true;
                return 1;
            }

            if (message == NativeMethods.WmLeftUp && leftDown)
            {
                leftDown = false;
                if (!pickPosted)
                {
                    var point = Marshal.PtrToStructure<NativeMethods.MouseHookData>(data);
                    pickPosted = NativeMethods.PostMessage(messages.Handle, PickMessage, point.X, point.Y);
                }

                return 1;
            }
        }

        return NativeMethods.CallNextHookEx(hook, code, message, data);
    }

    private static bool ShiftIsDown() => NativeMethods.GetAsyncKeyState((int)Keys.ShiftKey) < 0;

    private bool HandlePrecisionMove(nint data)
    {
        if (!ShiftIsDown())
        {
            precisionMotion = default;
            return false;
        }

        var mouse = Marshal.PtrToStructure<NativeMethods.MouseHookData>(data);
        Point current = Cursor.Position;
        Point proposed = new(mouse.X, mouse.Y);
        if (proposed == current)
        {
            return false;
        }

        Point next = precisionMotion.Move(current, proposed);
        if (next == current)
        {
            return true;
        }

        if (next == proposed || !Screen.FromPoint(next).Bounds.Contains(next))
        {
            precisionMotion = default;
            return false;
        }

        settingCursor = true;
        try
        {
            return NativeMethods.SetCursorPos(next.X, next.Y);
        }
        finally
        {
            settingCursor = false;
        }
    }

    private void ScrollMagnifier(int delta, bool resizePixel)
    {
        if (!active || pickPosted || !magnifier.Scroll(delta, resizePixel))
        {
            return;
        }

        if (magnifier.Level >= 0 && !preview.SupportsCenteredOverlay)
        {
            magnifier.Reset();
            if (!reportedMagnifierUnavailable)
            {
                Notify("The magnifier is unavailable because its window could not be excluded from screen capture.");
                reportedMagnifierUnavailable = true;
            }
        }

        // The next preview tick uses the final wheel state for that frame.
    }

    private void FinishPick(Point point)
    {
        pickPosted = false;
        if (!active)
        {
            RemoveHook();
            return;
        }

        Color? color = displayedSample is { } sample && sample.Position == point ? sample.Color : null;
        StopPicking();
        if (color is null)
        {
            NativeMethods.DwmFlush();
            color = PixelSampler.Read(point);
        }

        if (color is not Color rgb)
        {
            Notify("The color at this position could not be read.");
            return;
        }

        string hex = PixelSampler.Hex(rgb);
        if (CopyToClipboard(hex))
        {
            magnifier.RememberCopiedLevels();
            history.Remember(hex);
            historyWindow?.RefreshHistory();
#if WPF_INTERFACE
            colorHistoryWindow?.RefreshHistory();
#endif
        }
        else
        {
            Notify("The color code could not be copied to the clipboard.");
        }
    }

    private static bool CopyToClipboard(string value)
    {
        try
        {
            Clipboard.SetDataObject(value, true, 5, 20);
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    private void ShowHistory()
    {
#if WPF_INTERFACE
        colorHistoryWindow?.Close();
#endif
        if (historyWindow is null)
        {
            historyWindow = new HistoryWindow(history, CopyToClipboard) { Icon = appIcon };

            historyWindow.FormClosed += (_, _) => historyWindow = null;
            historyWindow.Show();
            return;
        }

        historyWindow.Activate();
    }

#if WPF_INTERFACE
    private void ShowColorHistory()
    {
        historyWindow?.Close();
        if (colorHistoryWindow is null)
        {
            var window = new ColorHistoryWindow(history, CopyToClipboard, ShowColorDetails) { Icon = windowIcon };
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
            window.Closed += (_, _) => colorHistoryWindow = null;
            colorHistoryWindow = window;
            window.Show();
        }

        colorHistoryWindow?.Activate();
    }

    private void ShowColorDetails(string hex)
    {
        var window = colorDetailsWindow;
        if (window is null)
        {
            window = new ColorDetailsWindow(CopyToClipboard) { Owner = colorHistoryWindow, Icon = windowIcon };
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
            window.Closed += (_, _) =>
            {
                colorDetailsWindow = null;
                colorHistoryWindow?.RestoreDetailsFocus();
            };
            colorDetailsWindow = window;
        }

        window.ShowColor(hex);
        if (!window.IsVisible)
        {
            window.Show();
        }

        window.Activate();
    }
#endif

    private void StopPicking()
    {
        if (!active)
        {
            return;
        }

        active = false;
        displayedSample = null;
        updates.Stop();
        preview.Hide();
        NativeMethods.UnregisterHotKey(messages.Handle, CancelHotkey);
        if (!leftDown && !pickPosted)
        {
            RemoveHook();
        }
    }

    private void RemoveHook()
    {
        const int invalidHookHandle = 1404;
        if (hook != 0 && (NativeMethods.UnhookWindowsHookEx(hook) || Marshal.GetLastWin32Error() == invalidHookHandle))
        {
            hook = 0;
        }
    }

    private void Notify(string message) => tray.ShowBalloonTip(2500, "Color Picker", message, ToolTipIcon.Warning);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopPicking();
            RemoveHook();
            NativeMethods.UnregisterHotKey(messages.Handle, StartHotkey);
            messages.DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            historyWindow?.Dispose();
#if WPF_INTERFACE
            trayMenu.Dispose();
            colorDetailsWindow?.Close();
            colorHistoryWindow?.Close();
#endif
            appIcon.Dispose();
#if !WPF_INTERFACE
            menu.Dispose();
#endif
            updates.Dispose();
            preview.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class MessageWindow : NativeWindow
    {
        private readonly PickerApplication owner;

        internal MessageWindow(PickerApplication owner)
        {
            this.owner = owner;
            CreateHandle(new CreateParams { Caption = "Color Picker Messages", Parent = new nint(-3) });
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmHotkey && message.WParam == StartHotkey)
            {
                owner.StartPicking();
                return;
            }

            if (message.Msg == NativeMethods.WmHotkey && message.WParam == CancelHotkey)
            {
                owner.StopPicking();
                return;
            }

            if (message.Msg == PickMessage)
            {
                owner.FinishPick(new Point((int)message.WParam, (int)message.LParam));
                return;
            }

            if (message.Msg == MagnifierMessage)
            {
                owner.ScrollMagnifier((int)message.WParam, message.LParam != 0);
                return;
            }

            base.WndProc(ref message);
        }
    }
}
