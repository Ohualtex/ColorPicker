# Color Picker

A lightweight system tray application for Windows 11 x64 that samples screen colors and copies their HEX values to the clipboard. Built with C#, .NET 10, and Windows Forms.

## Usage

1. Run `ColorPicker.exe`. The application stays in the system tray.
2. Press `Ctrl+Shift+C` or choose **Pick color** from the tray menu to start picking.
3. Move the pointer over a color to preview its HEX value. Scroll up to show the live magnifier and see the center pixel outlined. Scroll down to hide it.
4. Left-click to copy the color as `#RRGGBB`, or press `Esc` to cancel.
5. Choose **Exit** from the tray menu to close the application.

If the keyboard shortcut is unavailable, use the tray menu to start picking.

Open **History** in the tray menu to copy one of the last 20 distinct colors again. History is stored locally across sessions. Choose **Clear history** to remove it.

## Status and limitations

The application targets standard SDR desktop content. Compatibility with HDR, protected content, and full-screen games is unverified.

Pinning, custom output formats, and a color details window are planned for future development.

## Build

Requires Windows and the .NET 10 SDK.

```powershell
dotnet build -c Release
```

To publish a self-contained Windows x64 executable with the .NET runtime included:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/win-x64
```
