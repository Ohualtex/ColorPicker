using System.Windows;
using System.Windows.Input;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ColorPicker;

internal partial class SettingsWindow : Window
{
    private readonly Func<PickerSettings, bool?, string?> apply;
    private PickerSettings applied;
    private bool? appliedStartup;
    private PickShortcut shortcut;
    private bool capturing;

    internal SettingsWindow(PickerSettings settings, bool? startup, Func<PickerSettings, bool?, string?> apply)
    {
        this.apply = apply;
        applied = settings;
        appliedStartup = startup;
        InitializeComponent();
        InterfacePalette.ApplyHighContrast(Resources);
        InterfacePalette.ThemeTitleBar(this);
        Format.SelectedIndex = (int)settings.Format;
        RememberMagnifier.IsChecked = settings.RememberMagnifier;
        CopyNotice.IsChecked = settings.NotifyAfterCopy;
        Startup.IsEnabled = startup.HasValue;
        Startup.IsChecked = startup;
        shortcut = settings.Shortcut;
        Shortcut.Content = shortcut.ToString();
        Format.SelectionChanged += (_, _) => UpdateApplyButton();
        foreach (var toggle in new[] { RememberMagnifier, CopyNotice, Startup })
        {
            toggle.Checked += (_, _) => UpdateApplyButton();
            toggle.Unchecked += (_, _) => UpdateApplyButton();
        }

        UpdateApplyButton();
    }

    private void BeginShortcut(object sender, RoutedEventArgs e)
    {
        if (capturing)
        {
            EndShortcut();
            return;
        }

        capturing = true;
        Shortcut.Focus();
        ApplyButton.IsEnabled = false;
        Status.Text = "";
        PreviewModifiers();
    }

    private void ShortcutKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (!capturing || e.Key == Key.Tab)
        {
            return;
        }

        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or
            Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
        {
            PreviewModifiers();
            return;
        }

        var candidate = new PickShortcut(PressedModifiers(), (uint)KeyInterop.VirtualKeyFromKey(key));
        if (!candidate.IsValid)
        {
            Status.Text = "Use a modifier with a letter, number, or function key.";
            return;
        }

        shortcut = candidate;
        EndShortcut();
    }

    private void ShortcutKeyUp(object sender, WpfKeyEventArgs e)
    {
        if (capturing)
        {
            PreviewModifiers();
        }
    }

    private static uint PressedModifiers()
    {
        ModifierKeys modifiers = Keyboard.Modifiers;
        return ((modifiers & ModifierKeys.Control) != 0 ? NativeMethods.ModControl : 0)
            | ((modifiers & ModifierKeys.Alt) != 0 ? NativeMethods.ModAlt : 0)
            | ((modifiers & ModifierKeys.Shift) != 0 ? NativeMethods.ModShift : 0)
            | ((modifiers & ModifierKeys.Windows) != 0 ? NativeMethods.ModWin : 0);
    }

    private void PreviewModifiers()
    {
        string modifiers = PickShortcut.ModifierText(PressedModifiers());
        Shortcut.Content = modifiers.Length > 0 ? modifiers : "Press shortcut…";
    }

    private void EndShortcutOnFocusLoss(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (capturing)
        {
            EndShortcut();
        }
    }

    private void ResetShortcut(object sender, RoutedEventArgs e)
    {
        shortcut = PickShortcut.Default;
        EndShortcut();
    }

    private void EndShortcut()
    {
        capturing = false;
        Shortcut.Content = shortcut.ToString();
        Status.Text = "";
        UpdateApplyButton();
    }

    private void CloseOnEscape(object sender, WpfKeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        e.Handled = true;
        if (capturing)
        {
            EndShortcut();
        }
        else
        {
            Close();
        }
    }

    private PickerSettings ReadSettings() => new()
        {
            Format = (CopyFormat)Format.SelectedIndex,
            RememberMagnifier = RememberMagnifier.IsChecked == true,
            NotifyAfterCopy = CopyNotice.IsChecked == true,
            Shortcut = shortcut,
        };

    private bool? ReadStartup() => Startup.IsEnabled ? Startup.IsChecked : null;

    private void UpdateApplyButton() =>
        ApplyButton.IsEnabled = !capturing && (ReadSettings() != applied || ReadStartup() != appliedStartup);

    private void ApplyChanges(object sender, RoutedEventArgs e)
    {
        PickerSettings updated = ReadSettings();
        bool? startup = ReadStartup();
        string? error = apply(updated, startup);
        Status.Text = error ?? "Settings saved.";
        if (error is null)
        {
            applied = updated;
            appliedStartup = startup;
            UpdateApplyButton();
        }
    }
}
