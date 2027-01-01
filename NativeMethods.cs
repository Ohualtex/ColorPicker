using System.Runtime.InteropServices;

namespace ColorPicker;

internal static partial class NativeMethods
{
    internal const int WmHotkey = 0x0312;
    internal const int WmMouseMove = 0x0200;
    internal const int WmLeftDown = 0x0201;
    internal const int WmLeftUp = 0x0202;
    internal const int WmRightDown = 0x0204;
    internal const int WmMiddleDown = 0x0207;
    internal const int WmMouseWheel = 0x020A;
    internal const int WmXButtonDown = 0x020B;
    internal const int WhMouseLowLevel = 14;
    internal const uint ModControl = 0x0002;
    internal const uint ModAlt = 0x0001;
    internal const uint ModShift = 0x0004;
    internal const uint ModWin = 0x0008;
    internal const uint ModNoRepeat = 0x4000;
    internal const uint InvalidPixel = 0xFFFFFFFF;
    internal const uint ExcludeFromCapture = 0x11;
    internal const uint WindowMoveOnly = 0x0015; // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
    internal const uint WindowResizeWithoutRedraw = 0x001C; // SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOREDRAW

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate nint MouseHook(int code, nint message, nint data);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseHookData
    {
        internal int X;
        internal int Y;
        internal uint MouseData;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnregisterHotKey(nint window, int id);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    internal static partial nint SetWindowsHookEx(int hook, MouseHook callback, nint module, uint threadId);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWindowsHookEx(nint hook);

    [LibraryImport("user32.dll")]
    internal static partial nint CallNextHookEx(nint hook, int code, nint message, nint data);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
    internal static partial nint GetModuleHandle(nint moduleName);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint window, int message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    internal static partial int SetWindowRgn(nint window, nint region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DeleteObject(nint handle);

    [LibraryImport("user32.dll")]
    internal static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    internal static partial int ReleaseDC(nint window, nint dc);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowDisplayAffinity(nint window, uint affinity);

    [LibraryImport("user32.dll")]
    internal static partial nint SetCursor(nint cursor);

    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetCursorPos(int x, int y);

    [LibraryImport("gdi32.dll")]
    internal static partial uint GetPixel(nint dc, int x, int y);

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmFlush();

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    internal static void ThemeTitleBar(nint window)
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        const int captionColor = 35;
        const int textColor = 36;
        int background = ColorTranslator.ToWin32(Color.FromArgb(32, 33, 39));
        int foreground = ColorTranslator.ToWin32(Color.FromArgb(250, 250, 250));
        DwmSetWindowAttribute(window, captionColor, in background, sizeof(int));
        DwmSetWindowAttribute(window, textColor, in foreground, sizeof(int));
    }
}
