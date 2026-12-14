using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WpfButton = System.Windows.Controls.Button;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace ColorPicker;

internal partial class ColorHistoryWindow : Window
{
    private readonly ColorHistory history;
    private readonly Func<string, bool> copy;
    private readonly DispatcherTimer statusTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    internal ColorHistoryWindow(ColorHistory history, Func<string, bool> copy)
    {
        this.history = history;
        this.copy = copy;
        InitializeComponent();
        InterfacePalette.ApplyHighContrast(Resources);

        statusTimer.Tick += (_, _) =>
        {
            statusTimer.Stop();
            Status.Text = string.Empty;
        };
        Closed += (_, _) => statusTimer.Stop();
        RefreshHistory();
    }

    internal void RefreshHistory()
    {
        var focusedRow = (Keyboard.FocusedElement as WpfButton)?.DataContext as ColorRow;
        bool pinnedOnly = PinnedFilter.IsChecked == true;
        bool showPinned = history.Pinned.Count > 0;
        bool showRecent = !pinnedOnly && history.Entries.Count > 0;
        PinnedRows.ItemsSource = history.Pinned.Select(hex => new ColorRow(hex, pinned: true)).ToArray();
        RecentRows.ItemsSource = showRecent
            ? history.Entries.Select(hex => new ColorRow(hex, pinned: false)).ToArray()
            : [];
        PinnedSection.Visibility = showPinned ? Visibility.Visible : Visibility.Collapsed;
        RecentSection.Visibility = showRecent ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Visibility = showPinned || showRecent ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Text = pinnedOnly ? "No pinned colors yet." : "Pick a color to start your history.";
        ClearButton.IsEnabled = history.Entries.Count > 0;
        if (focusedRow is not null)
        {
            (pinnedOnly ? PinnedFilter : AllFilter).Focus();
        }
    }

    private void ChangeFilter(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized)
        {
            return;
        }

        ListScroll.ScrollToTop();
        RefreshHistory();
    }

    private void CopyColor(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { DataContext: ColorRow row })
        {
            bool copied = copy(row.Hex);
            ShowStatus(copied ? $"Copied {row.Hex}" : "Could not copy to the clipboard.", copied);
        }
    }

    private void TogglePin(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { DataContext: ColorRow row })
        {
            bool saved = row.Pinned ? history.Unpin(row.Hex) : history.Pin(row.Hex);
            RefreshHistory();
            ShowStatus(saved ? $"{(row.Pinned ? "Unpinned" : "Pinned")} {row.Hex}"
                : "Change applied for this session only.", saved);
        }
    }

    private void ClearHistory(object sender, RoutedEventArgs e)
    {
        if (System.Windows.MessageBox.Show(this, "Clear all recent colors? Pinned colors will be kept.", Title,
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        bool saved = history.Clear();
        RefreshHistory();
        (PinnedFilter.IsChecked == true ? PinnedFilter : AllFilter).Focus();
        ShowStatus(saved ? "Recent colors cleared." : "Recent colors cleared for this session only.", saved);
    }

    private void ShowStatus(string message, bool dismiss)
    {
        statusTimer.Stop();
        Status.Text = message;
        if (dismiss)
        {
            statusTimer.Start();
        }
    }

    private sealed class ColorRow(string hex, bool pinned)
    {
        public string Hex { get; } = hex;
        public bool Pinned { get; } = pinned;
        public string PinLabel => Pinned ? "Unpin" : "Pin";
        public string PinAccessibleName => $"{PinLabel} {Hex}";
        public string CopyAccessibleName => $"Copy {Hex}";
        public WpfSolidColorBrush Swatch { get; } = new(
            (System.Windows.Media.Color)(WpfColorConverter.ConvertFromString(hex)
                ?? throw new ArgumentException("A HEX color is required.", nameof(hex))));
    }
}
