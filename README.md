# Color Picker

A lightweight system tray application for Windows 11 x64 that samples screen colors and copies their HEX values to the clipboard. Built with C#, .NET 10, and Windows Forms.

## Usage

1. Run `ColorPicker.exe`. The application stays in the system tray.
2. Press `Ctrl+Shift+C` or choose **Pick color** from the tray menu to start picking.
3. Move the pointer over a color to preview its HEX value. Left-click to copy it as `#RRGGBB`, or press `Esc` to cancel.
4. Choose **Exit** from the tray menu to close the application.

If the keyboard shortcut is unavailable, use the tray menu to start picking.

## Status and limitations

The application targets standard SDR desktop content. HDR, protected content, and full-screen games have not been validated. Desktop checks for pixel accuracy, clipboard copying, and preventing selection clicks from reaching the underlying application are still pending.

Magnification, color history, pinning, custom output formats, and a color details window are planned for future development.

## Build

Requires Windows and the .NET 10 SDK.

```powershell
dotnet build -c Release
```

To publish a self-contained Windows x64 executable with the .NET runtime included:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/win-x64
```
