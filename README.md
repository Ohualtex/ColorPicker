# Color Picker

Pick a pixel from your Windows desktop, inspect it with a centered magnifier, and copy its color in HEX, RGB, or HSL.

**Windows 11 x64** · [Download from GitHub Releases](https://github.com/Ohualtex/ColorPicker/releases) · [View controls](#controls)

![The same lavender pixel sampled at the edge of two colors, shown with the magnifier off and on](docs/images/color-picking.png)

## Quick start

1. Download the Windows x64 ZIP from [Releases](https://github.com/Ohualtex/ColorPicker/releases) and extract `ColorPicker.exe`.
2. Run it, then press `Ctrl+Shift+C` or open the system tray menu and choose **Pick color**.
3. Point at a color and left-click to copy it, or press `Esc` to cancel. The default copy format is HEX.

The ZIP contains a self-contained executable with the .NET runtime included.

## Controls

| Control | Action |
| --- | --- |
| `Ctrl+Shift+C` | Start picking. Change this global shortcut in **Settings**. |
| Left click | Copy the selected color and add it to History. |
| `Esc` | Cancel picking. |
| Scroll up | Open the magnifier or enlarge its circle without resizing the center pixel. |
| Scroll down | Shrink the circle. Scroll down again at its smallest size to close it. |
| `Shift` + scroll | Resize the magnified pixels and their center marker. |
| `Shift` + pointer movement | Move the crosshair more slowly for precise selection. |

## Color History and Details

![Pinned and recent colors in the Color History window beside the Color Details window with HEX, RGB, and HSL](docs/images/color-history-and-details.png)

Open **History** from the tray menu to see pinned colors above the 20 most recent distinct colors. Use a row’s pin icon to pin or unpin it, its copy icon to copy HEX, and its information icon to open **Color Details**. **Clear history** removes recent colors and keeps pinned colors.

**Color Details** shows a swatch and separate copy actions for HEX, CSS `rgb()`, and CSS `hsl()`. Opening details for another color updates the same window.

## Settings

![Color Picker Settings with copy format, magnifier memory, picking shortcut, copy notification, and Windows startup options](docs/images/settings.png)

Open **Settings** from the tray menu to choose the quick-copy format, change the global shortcut, turn on copy notifications, or start Color Picker when you sign in to Windows. You can also choose whether the magnifier reuses its levels from the last successful pick until you exit the app.

## Compatibility

Color Picker targets standard SDR desktop content. Compatibility with HDR, protected content, and full-screen games is unverified.

## Build from source

Requires Windows and the .NET 10 SDK.

```powershell
dotnet build -c Release
```

To publish a self-contained Windows x64 executable:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/win-x64
```
