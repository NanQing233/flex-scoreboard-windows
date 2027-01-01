using FlexScoreboard.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FlexScoreboard.Controls;

public sealed partial class CollectionBoard : UserControl
{
    public string SortMode => SortBar.SortMode;

    public event Action<string>? SortChanged;
    public event Action<object>? CardTapped;

    private DataTemplate? _cardTemplate;
    private Style? _cardButtonStyle;
    private int _cardColumns = 1;
    private readonly StackPanel?[] _metricRuns = new StackPanel?[4];

    public CollectionBoard()
    {
        InitializeComponent();
        _cardTemplate = (DataTemplate)Application.Current.Resources["BestScoreCardTemplate"];
        _cardButtonStyle = (Style)Application.Current.Resources["ScoreCardButtonStyle"];
        CardsHost.SizeChanged += (_, _) => LayoutCards();
        SortBar.SortChanged += mode => SortChanged?.Invoke(mode);
    }

    public void Configure(
        string title,
        string subtitle,
        string badge,
        (string Value, string Label) metric1,
        (string Value, string Label) metric2,
        IReadOnlyList<object> items,
        string footer,
        string? emptyTitle = null,
        string? emptyText = null,
        bool showSubtitle = true)
    {
        ConfigureCore(title, subtitle, badge, metric1, metric2, null, items, footer, emptyTitle, emptyText, showSubtitle);
    }

    public void Configure(
        string title,
        string subtitle,
        string badge,
        (string Value, string Label) metric1,
        (string Value, string Label) metric2,
        (string Value, string Label) metric3,
        IReadOnlyList<object> items,
        string footer,
        string? emptyTitle = null,
        string? emptyText = null,
        bool showSubtitle = true)
    {
        ConfigureCore(title, subtitle, badge, metric1, metric2, metric3, items, footer, emptyTitle, emptyText, showSubtitle);
    }

    private void ConfigureCore(
        string title,
        string subtitle,
        string badge,
        (string Value, string Label) metric1,
        (string Value, string Label) metric2,
        (string Value, string Label)? metric3,
        IReadOnlyList<object> items,
        string footer,
        string? emptyTitle,
        string? emptyText,
        bool showSubtitle)
    {
        ResetMetricValue(1);
        ResetMetricValue(2);
        ResetMetricValue(3);
        TitleText.Text = title;
        SubtitleText.Text = subtitle;
        SubtitleText.Visibility = showSubtitle ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        BadgeText.Text = badge;
        Metric1Value.Text = metric1.Value;
        Metric1Label.Text = metric1.Label;
        Metric2Value.Text = metric2.Value;
        Metric2Label.Text = metric2.Label;
        MetricsGrid.ColumnDefinitions.Clear();
        MetricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        MetricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Metric3Card.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        if (metric3 is { } third)
        {
            MetricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Metric3Value.Text = third.Value;
            Metric3Label.Text = third.Label;
            Metric3Card.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        }
        FooterText.Text = footer;
        SetCards(items);
        var empty = items.Count == 0;
        EmptyState.Visibility = empty ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        CardsHost.Visibility = empty ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
        EmptyStateTitle.Text = emptyTitle ?? "暂无谱面数据";
        EmptyStateText.Text = emptyText ?? "暂无记录。";
    }

    public void SetMetricValueBrush(int index, Brush brush)
    {
        ResetMetricValue(index);
        MetricValue(index).Foreground = brush;
    }

    /// <summary>
    /// Replaces one metric value with separately colored text blocks. A single TextBlock
    /// cannot paint a gradient on one run and a solid color on the next.
    /// </summary>
    public void SetMetricValueRuns(int index, IReadOnlyList<(string Text, Brush Foreground)> runs)
    {
        var value = MetricValue(index);
        var host = MetricHost(index);
        ResetMetricValue(index);
        // Parent is still null while the page is being constructed, so insert into the
        // named host instead of walking Parent. A null parent here crashed navigation.
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var run in runs)
        {
            row.Children.Add(new TextBlock
            {
                Text = run.Text ?? string.Empty,
                Foreground = run.Foreground,
                FontSize = 22,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                TextWrapping = TextWrapping.NoWrap,
            });
        }

        var insertAt = host.Children.IndexOf(value);
        host.Children.Insert(insertAt < 0 ? 0 : insertAt, row);
        value.Visibility = Visibility.Collapsed;
        _metricRuns[index] = row;
    }

    private TextBlock MetricValue(int index) => index switch
    {
        1 => Metric1Value,
        2 => Metric2Value,
        3 => Metric3Value,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    private Panel MetricHost(int index) => index switch
    {
        1 => Metric1Host,
        2 => Metric2Host,
        3 => Metric3Host,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    private void ResetMetricValue(int index)
    {
        var value = MetricValue(index);
        if (_metricRuns[index] is { } panel)
        {
            MetricHost(index).Children.Remove(panel);
            _metricRuns[index] = null;
        }

        value.Visibility = Visibility.Visible;
        value.ClearValue(TextBlock.ForegroundProperty);
    }

    private void SetCards(IReadOnlyList<object> items)
    {
        CardsHost.Children.Clear();
        CardsHost.ColumnDefinitions.Clear();
        CardsHost.RowDefinitions.Clear();
        _cardColumns = 1;
        foreach (var item in items)
        {
            var button = new Button
            {
                Content = item,
                ContentTemplate = _cardTemplate,
                Style = _cardButtonStyle,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            button.Click += (_, _) => CardTapped?.Invoke(item);
            CardsHost.Children.Add(button);
        }
        LayoutCards();
    }

    /// <summary>
    /// Responsive columns with Auto rows. Grid rows size to the tallest card in that row, so short
    /// cards do not all reserve two lines of title/artist and long cards are never clipped by a
    /// UniformGridLayout that uses the first item's height for every item.
    /// </summary>
    private void LayoutCards()
    {
        var count = CardsHost.Children.Count;
        if (count == 0)
        {
            CardsHost.ColumnDefinitions.Clear();
            CardsHost.RowDefinitions.Clear();
            return;
        }

        var width = CardsHost.ActualWidth;
        var next = _cardColumns switch
        {
            1 => width >= 2000 ? 4 : width >= 1500 ? 3 : width >= 1000 ? 2 : 1,
            2 => width < 940 ? 1 : width >= 2000 ? 4 : width >= 1500 ? 3 : 2,
            3 => width < 1440 ? 2 : width >= 2000 ? 4 : 3,
            _ => width < 1940 ? 3 : 4,
        };
        if (next == _cardColumns && CardsHost.ColumnDefinitions.Count == next) return;

        _cardColumns = next;
        CardsHost.ColumnDefinitions.Clear();
        CardsHost.RowDefinitions.Clear();
        for (var c = 0; c < next; c++)
            CardsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rowCount = (count + next - 1) / next;
        for (var r = 0; r < rowCount; r++)
            CardsHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < count; i++)
        {
            Grid.SetColumn((FrameworkElement)CardsHost.Children[i], i % next);
            Grid.SetRow((FrameworkElement)CardsHost.Children[i], i / next);
        }
    }
}
