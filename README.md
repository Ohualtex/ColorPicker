# Color Picker

A system tray color picker for Windows 11 x64. It samples screen colors, copies HEX values to the clipboard, and shows saved colors in HEX, RGB, and HSL. Built with C#, .NET 10, and WPF.

## Usage

1. Run `ColorPicker.exe`. The application stays in the system tray.
2. Press `Ctrl+Shift+C` or left-click the tray icon and choose **Pick color** to start picking.
3. Move the crosshair over a color to preview its value. Scroll up to open the live, centered magnifier. Scroll to resize the circle, or hold `Shift` while scrolling to resize the highlighted pixel. Scroll down once more at the smallest circle size to close the magnifier. Hold `Shift` while moving the mouse for finer pointer control.
4. Left-click to copy the color in your selected format, or press `Esc` to cancel. The default format is HEX.
5. Choose **Exit** from the tray menu to close the application.

If the keyboard shortcut is unavailable, use the tray menu to start picking or choose another shortcut in **Settings**.

### Settings

Choose **Settings** from the tray menu. Set the quick copy format, change the global picking shortcut, or choose whether to remember the magnifier settings after a successful pick. You can also enable copy notifications or start Color Picker in the system tray when you sign in to Windows. The magnifier remembers its last levels until you exit the app.

### Color History

Choose **History** from the tray menu. Pinned colors appear above recent colors. Use the copy icon to copy a row's HEX value. Click the outlined pin to pin a color, or click the filled pin to unpin it.

The recent list holds up to 20 distinct colors. Both lists are saved locally across sessions. **Clear history** removes recent colors and keeps pinned colors.

### Color Details

Click the information icon next to a recent or pinned color to open **Color Details**. The window shows a swatch, its HEX value, and CSS `rgb()` and `hsl()` values. Each format has its own copy icon. Open another color's details to update the same window, or press `Esc` to close it.

## Status and limitations

The application targets standard SDR desktop content. Compatibility with HDR, protected content, and full-screen games is unverified.

Custom output formats are planned.

## Build

Requires Windows and the .NET 10 SDK.

```powershell
dotnet build -c Release
```

To publish a self-contained Windows x64 executable with the .NET runtime included:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/win-x64
```
