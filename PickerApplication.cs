using System.Runtime.InteropServices;

namespace ColorPicker;

internal sealed class PickerApplication : ApplicationContext
{
    private const int StartHotkey = 1;
    private const int CancelHotkey = 2;
    private const int PickMessage = 0x8001;
    private const int MagnifierMessage = 0x8002;
    private readonly PreviewWindow preview = new();
    private readonly System.Windows.Forms.Timer updates = new() { Interval = 33 };
    private readonly NativeMethods.MouseHook mouseCallback;
    private readonly MessageWindow messages;
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem historyMenu = new("History");
    private readonly ColorHistory history = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ColorPicker", "history.json"));
    private readonly NotifyIcon tray;
    private readonly Icon? icon;
    private nint hook;
    private bool active;
    private bool leftDown;
    private bool pickPosted;
    private bool magnifierEnabled;

    internal PickerApplication()
    {
        mouseCallback = HandleMouse;
        messages = new MessageWindow(this);
        updates.Tick += (_, _) => UpdatePreview();
        menu.Items.Add("Pick color", null, (_, _) => StartPicking());
        historyMenu.DropDownOpening += (_, _) => PopulateHistoryMenu();
        PopulateHistoryMenu();
        menu.Items.Add(historyMenu);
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
        magnifierEnabled = false;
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
        Rectangle sampleArea = magnifierEnabled
            ? PixelSampler.MagnifierBounds(pointer)
            : new Rectangle(pointer, new Size(1, 1));
        if (preview.Visible && preview.Bounds.IntersectsWith(sampleArea))
        {
            // Wait for the old preview to disappear before sampling its area.
            preview.Hide();
            NativeMethods.DwmFlush();
        }

        Color?[,]? pixels = magnifierEnabled ? PixelSampler.ReadArea(sampleArea, pointer) : null;
        Color? color = pixels is null
            ? PixelSampler.Read(pointer)
            : pixels[PixelSampler.MagnifierRadius, PixelSampler.MagnifierRadius];
        preview.UpdateAt(pointer, color, pixels);
    }

    private nint HandleMouse(int code, nint message, nint data)
    {
        if (code >= 0)
        {
            if (message == NativeMethods.WmMouseWheel && active)
            {
                var mouse = Marshal.PtrToStructure<NativeMethods.MouseHookData>(data);
                int delta = unchecked((short)(mouse.MouseData >> 16));
                if (delta != 0 && NativeMethods.PostMessage(messages.Handle, MagnifierMessage, delta, 0))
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

    private void SetMagnifier(bool enabled)
    {
        if (!active || pickPosted || magnifierEnabled == enabled)
        {
            return;
        }

        magnifierEnabled = enabled;
        UpdatePreview();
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

        string hex = PixelSampler.Hex(color);
        if (CopyToClipboard(hex))
        {
            history.Remember(hex);
        }
    }

    private bool CopyToClipboard(string hex)
    {
        try
        {
            Clipboard.SetDataObject(hex, true, 5, 20);
            return true;
        }
        catch (ExternalException)
        {
            Notify("The color code could not be copied to the clipboard.");
            return false;
        }
    }

    private void PopulateHistoryMenu()
    {
        while (historyMenu.DropDownItems.Count > 0)
        {
            ToolStripItem item = historyMenu.DropDownItems[0];
            historyMenu.DropDownItems.RemoveAt(0);
            item.Dispose();
        }

        if (history.Pinned.Count > 0)
        {
            historyMenu.DropDownItems.Add(CreateColorMenu("Pinned colors", history.Pinned, hex => CopyToClipboard(hex)));
            historyMenu.DropDownItems.Add(new ToolStripSeparator());
        }

        if (history.Entries.Count == 0)
        {
            historyMenu.DropDownItems.Add(new ToolStripMenuItem("No recent colors") { Enabled = false });
        }

        foreach (string hex in history.Entries)
        {
            historyMenu.DropDownItems.Add(CreateColorItem(hex, color => CopyToClipboard(color)));
        }

        if (history.Entries.Count > 0 || history.Pinned.Count > 0)
        {
            historyMenu.DropDownItems.Add(new ToolStripSeparator());
        }

        if (history.Entries.Count > 0)
        {
            historyMenu.DropDownItems.Add(CreateColorMenu("Pin color", history.Entries, hex => UpdatePin(hex, pin: true)));
        }

        if (history.Pinned.Count > 0)
        {
            historyMenu.DropDownItems.Add(CreateColorMenu("Unpin color", history.Pinned, hex => UpdatePin(hex, pin: false)));
        }

        if (history.Entries.Count > 0)
        {
            historyMenu.DropDownItems.Add("Clear history", null, (_, _) => ClearHistory());
        }
    }

    private static ToolStripMenuItem CreateColorMenu(string title, IReadOnlyList<string> colors, Action<string> selectColor)
    {
        var submenu = new ToolStripMenuItem(title);
        foreach (string hex in colors)
        {
            submenu.DropDownItems.Add(CreateColorItem(hex, selectColor));
        }

        return submenu;
    }

    private static ToolStripMenuItem CreateColorItem(string hex, Action<string> selectColor)
    {
        var swatch = new Bitmap(16, 16);
        using (Graphics graphics = Graphics.FromImage(swatch))
        {
            graphics.Clear(ColorTranslator.FromHtml(hex));
            graphics.DrawRectangle(SystemPens.WindowText, 0, 0, swatch.Width - 1, swatch.Height - 1);
        }

        var item = new ToolStripMenuItem(hex, swatch, (_, _) => selectColor(hex));
        item.Disposed += (_, _) => swatch.Dispose();
        return item;
    }

    private void UpdatePin(string hex, bool pin)
    {
        bool saved = pin ? history.Pin(hex) : history.Unpin(hex);
        if (!saved)
        {
            Notify("The change was applied for this session but could not be saved to disk.");
        }
    }

    private void ClearHistory()
    {
        if (MessageBox.Show("Clear all recent colors? Pinned colors will be kept.", "Color Picker", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes && !history.Clear())
        {
            Notify("History was cleared for this session but could not be saved to disk.");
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

            if (message.Msg == MagnifierMessage)
            {
                owner.SetMagnifier((int)message.WParam > 0);
                return;
            }

            base.WndProc(ref message);
        }
    }
}
