using System.IO;
using System.Security;
using System.Text.Json;
using Microsoft.Win32;

namespace ColorPicker;

internal enum CopyFormat { Hex, Rgb, Hsl }

internal readonly record struct PickShortcut(uint Modifiers, uint Key)
{
    internal static PickShortcut Default => new(NativeMethods.ModControl | NativeMethods.ModShift, (uint)Keys.C);

    internal bool IsValid => Modifiers != 0 && (Modifiers & ~15u) == 0 &&
        (Key is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x70 and <= 0x7B);

    internal static string ModifierText(uint modifiers)
    {
        var names = new List<string>(4);
        if ((modifiers & NativeMethods.ModControl) != 0) names.Add("Ctrl");
        if ((modifiers & NativeMethods.ModAlt) != 0) names.Add("Alt");
        if ((modifiers & NativeMethods.ModShift) != 0) names.Add("Shift");
        if ((modifiers & NativeMethods.ModWin) != 0) names.Add("Win");
        return string.Join(" + ", names);
    }

    public override string ToString() => $"{ModifierText(Modifiers)} + {(Keys)Key switch
    {
        >= Keys.D0 and <= Keys.D9 => ((char)Key).ToString(),
        var key => key.ToString(),
    }}";
}

internal sealed record PickerSettings
{
    public CopyFormat Format { get; init; }
    public bool RememberMagnifier { get; init; } = true;
    public bool NotifyAfterCopy { get; init; }
    public PickShortcut Shortcut { get; init; } = PickShortcut.Default;

    internal static PickerSettings Load(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<PickerSettings>(File.ReadAllText(path)) ?? new();
            return settings with
            {
                Format = Enum.IsDefined(settings.Format) ? settings.Format : CopyFormat.Hex,
                Shortcut = settings.Shortcut.IsValid ? settings.Shortcut : PickShortcut.Default,
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    internal bool TrySave(string path)
    {
        string directory = Path.GetDirectoryName(path)!;
        string pending = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(pending, JsonSerializer.Serialize(this));
            File.Move(pending, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(pending); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
}

internal static class StartupPreference
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Entry = "Color Picker";

    internal static bool TryRead(out string? command)
    {
        command = null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            command = key?.GetValue(Entry) as string;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    internal static bool TryWrite(string? command)
    {
        try
        {
            if (command is null)
            {
                using var existing = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                existing?.DeleteValue(Entry, throwOnMissingValue: false);
            }
            else
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(Entry, command, RegistryValueKind.String);
            }

            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }
}
