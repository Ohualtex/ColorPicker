using System.IO;
using System.Runtime.InteropServices;
#if WPF_INTERFACE
using System.Windows.Media.Imaging;
#endif

namespace ColorPicker;

internal sealed class PickerApplication : ApplicationContext
{
    private const int FirstStartHotkey = 1;
    private const int AlternateStartHotkey = 3;
    private const int CancelHotkey = 2;
    private const int PickMessage = 0x8001;
    private const int MagnifierMessage = 0x8002;
    private static readonly string AppData = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ColorPicker");
    private static readonly string SettingsPath = Path.Combine(AppData, "settings.json");
    private readonly PreviewWindow preview = new();
    private readonly MagnifierZoom magnifier = new();
    private readonly System.Windows.Forms.Timer updates = new() { Interval = 33 };
    private readonly NativeMethods.MouseHook mouseCallback;
    private readonly MessageWindow messages;
#if !WPF_INTERFACE
    private readonly ContextMenuStrip menu = new();
#endif
    private readonly ColorHistory history = new(Path.Combine(AppData, "history.json"));
    private PickerSettings settings = PickerSettings.Load(SettingsPath);
    private int registeredShortcut;
    private readonly NotifyIcon tray;
    private readonly Icon appIcon;
    private HistoryWindow? historyWindow;
#if WPF_INTERFACE
    private readonly BitmapFrame windowIcon;
    private ColorHistoryWindow? colorHistoryWindow;
    private ColorDetailsWindow? colorDetailsWindow;
    private SettingsWindow? settingsWindow;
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
        }, ShowColorHistory, ShowSettings, ExitThread) { Icon = windowIcon };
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

        if (RegisterShortcut(FirstStartHotkey, settings.Shortcut))
        {
            registeredShortcut = FirstStartHotkey;
            UpdateShortcutLabel();
        }
        else
        {
            Notify($"{settings.Shortcut} is unavailable. Use Pick color from the system tray menu.");
        }
    }

    private bool RegisterShortcut(int id, PickShortcut shortcut) =>
        NativeMethods.RegisterHotKey(messages.Handle, id, shortcut.Modifiers | NativeMethods.ModNoRepeat, shortcut.Key);

    private void UpdateShortcutLabel()
    {
        string? shortcut = registeredShortcut == 0 ? null : settings.Shortcut.ToString();
        tray.Text = shortcut is null ? "Color Picker" : $"Color Picker ({shortcut})";
#if WPF_INTERFACE
        trayMenu.ShowPickShortcut(shortcut);
#endif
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
        if (settings.RememberMagnifier)
        {
            magnifier.RestoreCopiedLevels();
        }
        else
        {
            magnifier.Reset();
        }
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
        preview.UpdateAt(pointer, color, pixels, layout, settings.Format);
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
        string value = new ColorFormats(hex).Format(settings.Format);
        if (CopyToClipboard(value))
        {
            if (settings.RememberMagnifier)
            {
                magnifier.RememberCopiedLevels();
            }

            history.Remember(hex);
            historyWindow?.RefreshHistory();
#if WPF_INTERFACE
            colorHistoryWindow?.RefreshHistory();
#endif
            if (settings.NotifyAfterCopy)
            {
                tray.ShowBalloonTip(2000, "Color Picker", $"Copied {value}", ToolTipIcon.Info);
            }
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

    private void ShowSettings()
    {
        if (settingsWindow is null)
        {
            bool readable = StartupPreference.TryRead(out string? startup);
            var window = new SettingsWindow(settings, readable ? startup is not null : null, ApplySettings)
            {
                Icon = windowIcon,
            };
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
            window.Closed += (_, _) => settingsWindow = null;
            settingsWindow = window;
            window.Show();
        }

        settingsWindow?.Activate();
    }

    private string? ApplySettings(PickerSettings next, bool? startWithWindows)
    {
        int candidateId = 0;
        try
        {
            if (next.Shortcut != settings.Shortcut)
            {
                int alternate = registeredShortcut == FirstStartHotkey ? AlternateStartHotkey : FirstStartHotkey;
                if (!RegisterShortcut(alternate, next.Shortcut))
                {
                    return $"{next.Shortcut} is unavailable. The previous shortcut was kept.";
                }

                candidateId = alternate;
            }

            string? previousStartup = null;
            bool startupChanged = false;
            if (startWithWindows is bool enabled)
            {
                if (!StartupPreference.TryRead(out previousStartup))
                {
                    return "Could not read Windows startup settings.";
                }

                startupChanged = enabled != (previousStartup is not null);
                if (startupChanged && !StartupPreference.TryWrite(enabled ? $"\"{Environment.ProcessPath}\"" : null))
                {
                    return "Could not change Windows startup settings.";
                }
            }

            if (!next.TrySave(SettingsPath))
            {
                if (startupChanged && !StartupPreference.TryWrite(previousStartup))
                {
                    return "Could not save settings or restore the previous Windows startup setting.";
                }

                return "Could not save settings.";
            }

            settings = next;
            if (!next.RememberMagnifier)
            {
                magnifier.ForgetCopiedLevels();
            }

            if (candidateId != 0)
            {
                if (registeredShortcut != 0)
                {
                    NativeMethods.UnregisterHotKey(messages.Handle, registeredShortcut);
                }

                registeredShortcut = candidateId;
                candidateId = 0;
                UpdateShortcutLabel();
            }

            return null;
        }
        finally
        {
            if (candidateId != 0)
            {
                NativeMethods.UnregisterHotKey(messages.Handle, candidateId);
            }
        }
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
            if (registeredShortcut != 0)
            {
                NativeMethods.UnregisterHotKey(messages.Handle, registeredShortcut);
            }
            messages.DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            historyWindow?.Dispose();
#if WPF_INTERFACE
            trayMenu.Dispose();
            settingsWindow?.Close();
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
            if (message.Msg == NativeMethods.WmHotkey && owner.registeredShortcut != 0 &&
                message.WParam == owner.registeredShortcut)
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
