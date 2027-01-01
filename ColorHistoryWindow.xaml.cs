using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WpfButton = System.Windows.Controls.Button;
using WpfContentPresenter = System.Windows.Controls.ContentPresenter;
using WpfItemsControl = System.Windows.Controls.ItemsControl;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace ColorPicker;

internal partial class ColorHistoryWindow : Window
{
    private readonly ColorHistory history;
    private readonly Func<string, bool> copy;
    private readonly Action<string> showDetails;
    private readonly ColorActionFeedback feedback;
    private string? detailHex;

    internal ColorHistoryWindow(ColorHistory history, Func<string, bool> copy, Action<string> showDetails)
    {
        this.history = history;
        this.copy = copy;
        this.showDetails = showDetails;
        InitializeComponent();
        InterfacePalette.ApplyHighContrast(Resources);
        InterfacePalette.ThemeTitleBar(this);
        feedback = new ColorActionFeedback(Status);
        Closed += (_, _) => feedback.Clear();
        RefreshHistory();
    }

    internal void RefreshHistory()
    {
        var focusedButton = Keyboard.FocusedElement as WpfButton;
        var focusedRow = focusedButton?.DataContext as ColorRow;
        bool showPinned = history.Pinned.Count > 0;
        bool showRecent = history.Entries.Count > 0;
        PinnedRows.ItemsSource = history.Pinned.Select(hex => new ColorRow(hex, pinned: true, hex == detailHex)).ToArray();
        RecentRows.ItemsSource = showRecent
            ? history.Entries.Select(hex => new ColorRow(hex, pinned: false, hex == detailHex)).ToArray()
            : [];
        PinnedSection.Visibility = showPinned ? Visibility.Visible : Visibility.Collapsed;
        RecentSection.Visibility = showRecent ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Visibility = showPinned || showRecent ? Visibility.Collapsed : Visibility.Visible;
        EmptyHint.Text = "Pick a color to start your history.";
        ClearButton.IsEnabled = history.Entries.Count > 0;
        if (focusedRow is not null)
        {
            RestoreRowFocus(focusedRow.Hex, focusedButton!.Name);
        }
    }

    private void CopyColor(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { DataContext: ColorRow row } button)
        {
            feedback.Copy(button, row.Hex, copy);
        }
    }

    private void OpenDetails(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { DataContext: ColorRow row })
        {
            SelectDetails(row.Hex);
            showDetails(row.Hex);
        }
    }

    internal void RestoreDetailsFocus()
    {
        string? hex = detailHex;
        SelectDetails(null);
        RestoreRowFocus(hex, "DetailsButton", activate: true);
    }

    private void RestoreRowFocus(string? hex, string name, bool activate = false)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!IsVisible)
            {
                return;
            }

            System.Windows.IInputElement target = FindRowButton(PinnedRows, hex, name)
                ?? (System.Windows.IInputElement?)FindRowButton(RecentRows, hex, name)
                ?? ListScroll;
            FocusManager.SetFocusedElement(this, target);
            if (IsActive || (activate && Activate()))
            {
                Keyboard.Focus(target);
            }
        }));
    }

    private static WpfButton? FindRowButton(WpfItemsControl section, string? hex, string name)
    {
        var row = section.Items.Cast<ColorRow>().FirstOrDefault(item => item.Hex == hex);
        return row is not null && section.ItemContainerGenerator.ContainerFromItem(row) is WpfContentPresenter presenter
            ? section.ItemTemplate.FindName(name, presenter) as WpfButton
            : null;
    }

    private void SelectDetails(string? hex)
    {
        detailHex = hex;
        foreach (ColorRow row in PinnedRows.Items.Cast<ColorRow>().Concat(RecentRows.Items.Cast<ColorRow>()))
        {
            row.DetailsOpen = row.Hex == hex;
        }
    }

    private void TogglePin(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { DataContext: ColorRow row })
        {
            bool saved = row.Pinned ? history.Unpin(row.Hex) : history.Pin(row.Hex);
            RefreshHistory();
            feedback.Show(saved ? $"{(row.Pinned ? "Unpinned" : "Pinned")} {row.Hex}"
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
        ListScroll.Focus();
        feedback.Show(saved ? "Recent colors cleared." : "Recent colors cleared for this session only.", saved);
    }

    private sealed class ColorRow : DependencyObject
    {
        private static readonly DependencyProperty DetailsOpenProperty =
            DependencyProperty.Register(nameof(DetailsOpen), typeof(bool), typeof(ColorRow));

        internal ColorRow(string hex, bool pinned, bool detailsOpen)
        {
            Hex = hex;
            Pinned = pinned;
            DetailsOpen = detailsOpen;
            Swatch = new WpfSolidColorBrush((System.Windows.Media.Color)WpfColorConverter.ConvertFromString(hex)!);
        }

        public string Hex { get; }
        public bool Pinned { get; }
        public bool DetailsOpen
        {
            get => (bool)GetValue(DetailsOpenProperty);
            set => SetValue(DetailsOpenProperty, value);
        }

        public string PinLabel => Pinned ? "Unpin" : "Pin";
        public string PinAccessibleName => $"{PinLabel} {Hex}";
        public string CopyAccessibleName => $"Copy {Hex}";
        public string DetailsAccessibleName => $"Details for {Hex}";
        public WpfSolidColorBrush Swatch { get; }
    }
}
