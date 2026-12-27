# Color Picker

A system tray application for Windows 11 x64 that samples screen colors and copies their HEX values to the clipboard. Built with C# and .NET 10, with a WPF tray menu and history window.

## Usage

1. Run `ColorPicker.exe`. The application stays in the system tray.
2. Press `Ctrl+Shift+C` or left-click the tray icon and choose **Pick color** to start picking.
3. Move the crosshair over a color to preview its HEX value. Scroll up to open the live, centered magnifier and zoom in. Scroll down to zoom out, then scroll down once more at the lowest level to return to the crosshair.
4. Left-click to copy the color as `#RRGGBB`, or press `Esc` to cancel.
5. Choose **Exit** from the tray menu to close the application.

If the keyboard shortcut is unavailable, use the tray menu to start picking.

Choose **History** from the tray menu to open the Color History window. Use **All** for pinned and recent colors, or **Pinned** to see only pinned colors. Each row has **Copy** and **Pin** or **Unpin** actions. The recent list holds up to 20 distinct colors. Both lists are saved locally across sessions. **Clear history** removes recent colors and keeps pinned colors.

## Status and limitations

The application targets standard SDR desktop content. Compatibility with HDR, protected content, and full-screen games is unverified.

Custom output formats and a color details window are planned for future development.

## Build

Requires Windows and the .NET 10 SDK.

```powershell
dotnet build -c Release
```

To publish a self-contained Windows x64 executable with the .NET runtime included:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/win-x64
```
