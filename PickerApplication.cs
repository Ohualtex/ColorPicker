using System.Runtime.InteropServices;

namespace ColorPicker;

internal sealed class PickerApplication : ApplicationContext
{
    private const int StartHotkey = 1;
    private const int CancelHotkey = 2;
    private const int PickMessage = 0x8001;
    private readonly PreviewWindow preview = new();
    private readonly System.Windows.Forms.Timer updates = new() { Interval = 33 };
    private readonly NativeMethods.MouseHook mouseCallback;
    private readonly MessageWindow messages;
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon tray;
    private readonly Icon? icon;
    private nint hook;
    private bool active;
    private bool leftDown;
    private bool pickPosted;

    internal PickerApplication()
    {
        mouseCallback = HandleMouse;
        messages = new MessageWindow(this);
        updates.Tick += (_, _) => UpdatePreview();
        menu.Items.Add("Pick color", null, (_, _) => StartPicking());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        tray = new NotifyIcon
        {
            Icon = icon ?? SystemIcons.Application,
            Text = "Color Picker",
            ContextMenuStrip = menu,
            Visible = true,
        };

        if (NativeMethods.RegisterHotKey(messages.Handle, StartHotkey,
            NativeMethods.ModControl | NativeMethods.ModShift | NativeMethods.ModNoRepeat, (uint)Keys.C))
        {
            tray.Text = "Color Picker (Ctrl+Shift+C)";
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
        if (preview.Visible && preview.Bounds.Contains(pointer))
        {
            // The pointer moved over the previous preview between timer ticks.
            preview.Hide();
            return;
        }

        preview.UpdateAt(pointer, PixelSampler.Read(pointer));
    }

    private nint HandleMouse(int code, nint message, nint data)
    {
        if (code >= 0)
        {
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
                    var point = Marshal.PtrToStructure<NativeMethods.MousePosition>(data);
                    pickPosted = NativeMethods.PostMessage(messages.Handle, PickMessage, point.X, point.Y);
                }

                return 1;
            }
        }

        return NativeMethods.CallNextHookEx(hook, code, message, data);
    }

    private void FinishPick(Point point)
    {
        pickPosted = false;
        if (!active)
        {
            RemoveHook();
            return;
        }

        bool wasOverPreview = preview.Visible && preview.Bounds.Contains(point);
        StopPicking();
        if (wasOverPreview)
        {
            NativeMethods.DwmFlush();
        }

        if (PixelSampler.Read(point) is not Color color)
        {
            Notify("The color at this position could not be read.");
            return;
        }

        try
        {
            Clipboard.SetDataObject(PixelSampler.Hex(color), true, 5, 20);
        }
        catch (ExternalException)
        {
            Notify("The color code could not be copied to the clipboard.");
        }
    }

    private void StopPicking()
    {
        if (!active)
        {
            return;
        }

        active = false;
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
            icon?.Dispose();
            menu.Dispose();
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

            base.WndProc(ref message);
        }
    }
}
