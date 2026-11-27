namespace ColorPicker;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instance = new Mutex(true, @"Local\ColorPicker.Desktop", out bool firstInstance);
        if (!firstInstance)
        {
            return;
        }

        using var picker = new PickerApplication();
        Application.Run(picker);
    }
}
