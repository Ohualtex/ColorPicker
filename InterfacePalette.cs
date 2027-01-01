using System.Windows;

namespace ColorPicker;

internal static class InterfacePalette
{
    internal static void ThemeTitleBar(Window window) =>
        window.SourceInitialized += (_, _) =>
            NativeMethods.ThemeTitleBar(new System.Windows.Interop.WindowInteropHelper(window).Handle);

    internal static void ApplyHighContrast(ResourceDictionary resources)
    {
        if (!SystemParameters.HighContrast)
        {
            return;
        }

        resources["WindowBrush"] = System.Windows.SystemColors.WindowBrush;
        resources["SurfaceBrush"] = System.Windows.SystemColors.WindowBrush;
        resources["TextBrush"] = System.Windows.SystemColors.WindowTextBrush;
        resources["MutedBrush"] = System.Windows.SystemColors.WindowTextBrush;
        resources["BorderBrush"] = System.Windows.SystemColors.WindowTextBrush;
        resources["AccentBrush"] = System.Windows.SystemColors.HighlightBrush;
        resources["AccentTextBrush"] = System.Windows.SystemColors.HighlightTextBrush;
        resources["SelectedRowBrush"] = System.Windows.SystemColors.WindowBrush;
        resources["CopySuccessBrush"] = System.Windows.SystemColors.WindowTextBrush;
    }
}
