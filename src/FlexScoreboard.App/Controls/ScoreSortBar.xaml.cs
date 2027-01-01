using Microsoft.UI.Xaml.Controls;

namespace FlexScoreboard.Controls;

public sealed partial class ScoreSortBar : UserControl
{
    public string SortMode { get; private set; } = "rating";

    public event Action<string>? SortChanged;

    public ScoreSortBar()
    {
        InitializeComponent();
        SortCombo.SelectedIndex = 0;
    }

    private void OnSortSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var mode = (SortCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "rating";
        if (string.Equals(SortMode, mode, StringComparison.Ordinal)) return;

        SortMode = mode;
        SortChanged?.Invoke(mode);
    }
}
