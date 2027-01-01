using FlexScoreboard.Presentation;
using FlexScoreboard.Services;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.UI;

namespace FlexScoreboard.Controls;

public sealed record OverviewCardSpec(
    string Id,
    string Title,
    OverviewCardSize DefaultSize,
    Func<UIElement> Build,
    bool DefaultVisible = true,
    Func<UIElement>? Preview = null);

/// <summary>
/// Widget-like dashboard grid for the overview pages. Cards are small/medium/large tiles laid
/// out in a responsive 4/2 column grid and scroll internally for lists instead of paging.
/// Customize mode is in-place: an "编辑" picker shows previews of hidden cards, cards are moved
/// by dragging with a hand cursor, and resized by dragging their right/bottom/corner grips
/// with window-like snapping to the three preset sizes.
/// </summary>
public sealed class OverviewBoard : Grid
{
    private const double DefaultRowHeight = 158;
    // Never shrink below the tuned default: the player card needs two full rows for its content.
    private const double MinRowHeight = DefaultRowHeight;
    private const double MaxRowHeight = 240;
    private const double PageBottomPadding = 36;
    private const double CardGap = 12;
    private const int IdcArrow = 32512;
    private const int IdcSizeNwse = 32642;
    private const int IdcSizeWe = 32644;
    private const int IdcSizeNs = 32645;
    private const int IdcHand = 32649;

    [DllImport("user32.dll")]
    private static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr cursorName);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr cursor);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint point);

    private static readonly IntPtr HandCursor = LoadCursor(IntPtr.Zero, (IntPtr)IdcHand);
    private static readonly IntPtr ArrowCursor = LoadCursor(IntPtr.Zero, (IntPtr)IdcArrow);
    private static readonly IntPtr SizeWeCursor = LoadCursor(IntPtr.Zero, (IntPtr)IdcSizeWe);
    private static readonly IntPtr SizeNsCursor = LoadCursor(IntPtr.Zero, (IntPtr)IdcSizeNs);
    private static readonly IntPtr SizeNwseCursor = LoadCursor(IntPtr.Zero, (IntPtr)IdcSizeNwse);

    private readonly Grid _grid = new() { VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _empty = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, 36, 0, 36),
        Visibility = Visibility.Collapsed,
    };
    private readonly ScrollViewer _previewScroller = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        HorizontalScrollMode = Microsoft.UI.Xaml.Controls.ScrollMode.Enabled,
        VerticalScrollMode = Microsoft.UI.Xaml.Controls.ScrollMode.Disabled,
        Visibility = Visibility.Collapsed,
    };
    private readonly Grid _previewHost = new() { Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)) };
    private readonly StackPanel _previewPanel = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly Dictionary<string, OverviewCardSpec> _specs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CursorGrid> _wrappers = new(StringComparer.Ordinal);
    private List<OverviewCardConfig> _configs = new();
    private string _preferenceKey = string.Empty;
    private bool _editing;
    private bool _addOpen;
    private int _columns = 4;
    private double _rowHeight = DefaultRowHeight;
    private ScrollViewer? _ancestorScrollViewer;
    private SizeChangedEventHandler? _scrollViewerSizeChanged;
    private UIElement? _wheelRoot;

    private string? _dragId;
    private Point _dragStart;
    private bool _dragMoved;
    private string? _dropTargetId;

    private string? _resizeId;
    private CursorGrid? _resizeWrapper;
    private ResizeMode _resizeMode;
    private NativePoint _resizeStartScreen;
    private OverviewCardSize _resizeStartSize;

    private enum ResizeMode
    {
        Width,
        Height,
        Both,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    public OverviewBoard()
    {
        _empty.Style = PageUi.Style("AppSecondaryTextStyle");
        RowSpacing = 10;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _previewScroller.Content = _previewPanel;
        _previewScroller.Padding = new Thickness(0, 2, 0, 4);
        _previewHost.Children.Add(_previewScroller);
        Children.Add(_previewHost);
        Grid.SetRow(_previewHost, 0);
        _grid.ColumnSpacing = CardGap;
        _grid.RowSpacing = CardGap;
        Children.Add(_grid);
        Grid.SetRow(_grid, 1);
        Children.Add(_empty);
        Grid.SetRow(_empty, 1);

        Loaded += OnBoardLoaded;
        Unloaded += OnBoardUnloaded;

        SizeChanged += (_, e) =>
        {
            var columns = e.NewSize.Width >= 760 ? 4 : 2;
            if (columns != _columns)
            {
                _columns = columns;
                RenderCards();
                return;
            }

            UpdateRowHeight();
        };
    }

    private void OnBoardLoaded(object sender, RoutedEventArgs e)
    {
        if (_wheelRoot is null && XamlRoot?.Content is UIElement root)
        {
            _wheelRoot = root;
            _wheelRoot.AddHandler(
                UIElement.PointerWheelChangedEvent,
                new PointerEventHandler(OnWindowPointerWheelChanged),
                handledEventsToo: true);
        }

        var scrollViewer = FindAncestorScrollViewer();
        if (scrollViewer is null) return;
        if (ReferenceEquals(_ancestorScrollViewer, scrollViewer) && _scrollViewerSizeChanged is not null) return;
        _ancestorScrollViewer = scrollViewer;
        _scrollViewerSizeChanged = (_, _) => UpdateRowHeight();
        scrollViewer.SizeChanged += _scrollViewerSizeChanged;
        UpdateRowHeight();
    }

    private void OnBoardUnloaded(object sender, RoutedEventArgs e)
    {
        if (_wheelRoot is not null)
        {
            _wheelRoot.RemoveHandler(
                UIElement.PointerWheelChangedEvent,
                new PointerEventHandler(OnWindowPointerWheelChanged));
            _wheelRoot = null;
        }

        if (_ancestorScrollViewer is not null && _scrollViewerSizeChanged is not null)
        {
            _ancestorScrollViewer.SizeChanged -= _scrollViewerSizeChanged;
        }

        _ancestorScrollViewer = null;
        _scrollViewerSizeChanged = null;
    }

    private ScrollViewer? FindAncestorScrollViewer()
    {
        DependencyObject? current = this;
        while (current is not null)
        {
            current = VisualTreeHelper.GetParent(current);
            if (current is ScrollViewer viewer) return viewer;
        }

        return null;
    }

    public bool IsEditing => _editing;
    public event Action<bool>? EditingChanged;

    public void Configure(IReadOnlyList<OverviewCardSpec> specs, string preferenceKey)
    {
        _preferenceKey = preferenceKey;
        _specs.Clear();
        foreach (var spec in specs) _specs[spec.Id] = spec;
        _configs = OverviewLayoutPreferences.Load(preferenceKey, specs.Select(s => (s.Id, s.DefaultSize, s.DefaultVisible)).ToArray());
        RenderCards();
    }

    public void RefreshCards() => RenderCards();

    public void ToggleEditMode()
    {
        _editing = !_editing;
        _addOpen = false;
        _dragId = null;
        _resizeId = null;
        EditingChanged?.Invoke(_editing);
        RenderCards();
    }

    // ----------------------------------------------------------------- toolbar / add picker

    private void OnWindowPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (_wheelRoot is null) return;
        var rootPoint = e.GetCurrentPoint(_wheelRoot);
        var delta = rootPoint.Properties.MouseWheelDelta;
        if (delta == 0) return;

        // Inside a dashboard card, wheel input belongs to that card's inner ScrollViewer.
        // Keep it handled even at the top/bottom so the outer page cannot chain-scroll.
        var cardScroller = FindCardScrollViewer(rootPoint.Position);
        if (cardScroller is null || cardScroller.ScrollableHeight <= 0) return;
        // The inner ScrollViewer already performs its native wheel scroll. Driving ChangeView
        // here as well fights that native handling and makes the list snap back.
        e.Handled = true;
    }

    private ScrollViewer? FindCardScrollViewer(Point rootPoint)
    {
        if (_wheelRoot is null) return null;
        foreach (var hit in VisualTreeHelper.FindElementsInHostCoordinates(rootPoint, _wheelRoot))
        {
            var current = hit as DependencyObject;
            while (current is not null && current != _wheelRoot)
            {
                if (current is ScrollViewer scroller && IsCardScrollViewer(scroller)) return scroller;
                current = VisualTreeHelper.GetParent(current);
            }
        }
        return null;
    }

    private bool IsCardScrollViewer(ScrollViewer scroller)
    {
        if (ReferenceEquals(scroller, _previewScroller)) return false;
        foreach (var wrapper in _wrappers.Values)
        {
            if (IsDescendantOf(scroller, wrapper)) return true;
        }
        return false;
    }

    private static bool IsDescendantOf(DependencyObject child, DependencyObject parent)
    {
        var current = child;
        while (current is not null)
        {
            if (ReferenceEquals(current, parent)) return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    public void ToggleAddPicker()
    {
        if (!_editing) return;
        _addOpen = !_addOpen;
        RenderPreviews();
        RenderCards();
    }

    private void RenderPreviews()
    {
        _previewPanel.Children.Clear();
        if (!_editing || !_addOpen)
        {
            _previewScroller.Visibility = Visibility.Collapsed;
            return;
        }

        _previewScroller.Visibility = Visibility.Visible;
        _previewPanel.Children.Add(new TextBlock
        {
            Text = "选择要显示的卡片\n点击预览添加或移除",
            Style = PageUi.Style("AppCaptionTextStyle"),
            Foreground = PageUi.Secondary,
            Width = 154,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        });
        foreach (var config in _configs)
        {
            if (!_specs.TryGetValue(config.Id, out var spec)) continue;
            var preview = new Border
            {
                Width = 216,
                Height = 158,
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(12),
                Background = PageUi.Subtle,
                BorderThickness = new Thickness(1),
                BorderBrush = config.Visible ? GameColors.AccentBrush : PageUi.Stroke,
            };
            var previewGrid = new Grid { RowSpacing = 5 };
            previewGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            previewGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var titleRow = new Grid();
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.Children.Add(Text(spec.Title, 12, Microsoft.UI.Text.FontWeights.SemiBold, PageUi.Primary));
            var plus = Text(config.Visible ? "✓ 已添加" : "＋ 添加", 11, Microsoft.UI.Text.FontWeights.SemiBold,
                config.Visible ? GameColors.PositiveBrush : PageUi.AccentText);
            Grid.SetColumn(plus, 1);
            titleRow.Children.Add(plus);
            previewGrid.Children.Add(titleRow);

            // A real, scaled-down preview of the card, not a text-only placeholder.
            var scaled = new Viewbox
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                // Preview cards are visual only. Letting their inner ScrollViewers receive the
                // wheel makes them fight the outer horizontal strip and causes the jitter.
                IsHitTestVisible = false,
                Child = new Border
                {
                    Width = 480,
                    Height = 290,
                    Padding = new Thickness(14),
                    Style = PageUi.Style("AppCardStyle"),
                    Child = spec.Preview?.Invoke() ?? spec.Build(),
                },
            };
            Grid.SetRow(scaled, 1);
            previewGrid.Children.Add(scaled);
            preview.Child = previewGrid;

            var button = new Button
            {
                Content = preview,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
            };
            AutomationProperties.SetName(button, config.Visible ? $"移除卡片 {spec.Title}" : $"添加卡片 {spec.Title}");
            ToolTipService.SetToolTip(button, config.Visible ? $"移除 {spec.Title}" : $"添加 {spec.Title}");
            button.Click += (_, _) => ToggleCard(spec.Id);
            _previewPanel.Children.Add(button);
        }
    }

    private void ToggleCard(string id)
    {
        var index = _configs.FindIndex(c => c.Id == id);
        if (index < 0) return;
        _configs[index] = _configs[index] with { Visible = !_configs[index].Visible };
        OverviewLayoutPreferences.Save(_preferenceKey, _configs);
        RenderPreviews();
        RenderCards();
    }

    // --------------------------------------------------------------------- card layout

    private void RenderCards()
    {
        RenderPreviews();
        _grid.Children.Clear();
        _wrappers.Clear();
        _grid.ColumnDefinitions.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnSpacing = CardGap;
        _grid.RowSpacing = CardGap;
        for (var c = 0; c < _columns; c++)
        {
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        foreach (var config in _configs)
        {
            if (!config.Visible) continue;
            var spec = _specs[config.Id];
            var card = BuildCard(config, spec);
            _grid.Children.Add(card);
            _wrappers[config.Id] = card;
        }

        LayoutCards();
        // Every entry point that can change the visible card set or the toolbar row height
        // (RenderCards / ToggleCard / ToggleEditMode / ToggleAddPicker / MoveCard) ends here, so
        // the adaptive row height is refreshed once for all of them.
        UpdateRowHeight();
    }

    /// <summary>
    /// Places the already-built card wrappers in reading order without recreating them. Called
    /// while a resize gesture is live so the captured resize grip survives reflow and the card
    /// visibly grows/shrinks to the snapped size as the pointer moves.
    /// </summary>
    private void LayoutCards(bool animate = false)
    {
        var cellWidth = CurrentCellWidth();
        var oldRects = new Dictionary<string, (double X, double Y, double W, double H)>(StringComparer.Ordinal);
        if (animate)
        {
            foreach (var pair in _wrappers)
            {
                var element = pair.Value;
                oldRects[pair.Key] = CellRect(Grid.GetRow(element), Grid.GetColumn(element),
                    Math.Max(1, Grid.GetRowSpan(element)), Math.Max(1, Grid.GetColumnSpan(element)), cellWidth);
            }
        }

        // Which row/column a card takes never depends on the row height — only how tall each row
        // is drawn does. Placement and sizing are therefore two separate steps.
        var placements = ComputePlacements();
        var maxRows = 0;
        foreach (var placement in placements)
        {
            maxRows = Math.Max(maxRows, placement.Row + placement.RowSpan);
            if (!_wrappers.TryGetValue(placement.Id, out var card)) continue;
            Grid.SetRow(card, placement.Row);
            Grid.SetColumn(card, placement.Column);
            Grid.SetRowSpan(card, placement.RowSpan);
            Grid.SetColumnSpan(card, placement.ColumnSpan);
        }

        while (_grid.RowDefinitions.Count > maxRows)
        {
            _grid.RowDefinitions.RemoveAt(_grid.RowDefinitions.Count - 1);
        }

        while (_grid.RowDefinitions.Count < maxRows)
        {
            _grid.RowDefinitions.Add(new RowDefinition());
        }

        for (var r = 0; r < _grid.RowDefinitions.Count; r++)
        {
            _grid.RowDefinitions[r].Height = new GridLength(_rowHeight);
        }

        if (animate)
        {
            foreach (var pair in _wrappers)
            {
                if (!oldRects.TryGetValue(pair.Key, out var oldRect)) continue;
                var element = pair.Value;
                var newRect = CellRect(Grid.GetRow(element), Grid.GetColumn(element),
                    Math.Max(1, Grid.GetRowSpan(element)), Math.Max(1, Grid.GetColumnSpan(element)), cellWidth);
                if (Math.Abs(oldRect.X - newRect.X) < 0.5 && Math.Abs(oldRect.Y - newRect.Y) < 0.5
                    && Math.Abs(oldRect.W - newRect.W) < 0.5 && Math.Abs(oldRect.H - newRect.H) < 0.5) continue;
                AnimateCardLayout(element, oldRect, newRect);
            }
        }

        _empty.Text = _editing
            ? "还没有显示中的卡片，点击上方「编辑」选择要显示的卡片。"
            : "未选择要显示的卡片，点击右上角「自定义」添加。";
        _empty.Visibility = placements.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Row/column assignment for the visible cards, in reading order. Depends only on the card
    /// order, the card sizes and the column count — never on <see cref="_rowHeight"/>.
    /// </summary>
    private List<(string Id, int Row, int Column, int RowSpan, int ColumnSpan)> ComputePlacements()
    {
        var placements = new List<(string Id, int Row, int Column, int RowSpan, int ColumnSpan)>();
        var occupancy = new List<bool[]>();
        foreach (var config in _configs)
        {
            if (!config.Visible || !_wrappers.ContainsKey(config.Id)) continue;
            var columnSpan = config.Size == OverviewCardSize.Small ? 1 : Math.Min(2, _columns);
            var rowSpan = config.Size == OverviewCardSize.Large ? 2 : 1;
            var (row, col) = ReserveSlot(occupancy, rowSpan, columnSpan);
            placements.Add((config.Id, row, col, rowSpan, columnSpan));
        }

        return placements;
    }

    private static int MaxRowsOf(List<(string Id, int Row, int Column, int RowSpan, int ColumnSpan)> placements)
    {
        var maxRows = 0;
        foreach (var placement in placements)
        {
            maxRows = Math.Max(maxRows, placement.Row + placement.RowSpan);
        }

        return maxRows;
    }

    private double CurrentCellWidth()
    {
        var cellWidth = ActualWidth > 1 ? (ActualWidth - CardGap * (_columns - 1)) / _columns : 230;
        return cellWidth < 10 ? 230 : cellWidth;
    }

    private (double X, double Y, double W, double H) CellRect(int row, int col, int rowSpan, int colSpan, double cellWidth) =>
        (col * (cellWidth + CardGap), row * (_rowHeight + CardGap),
            colSpan * cellWidth + (colSpan - 1) * CardGap, rowSpan * _rowHeight + (rowSpan - 1) * CardGap);

    /// <summary>
    /// Makes the rows as tall as the page can afford: tall windows grow the cards until the board
    /// reaches the bottom of the page, short windows keep a usable minimum and scroll instead.
    /// </summary>
    private void UpdateRowHeight()
    {
        var scrollViewer = FindAncestorScrollViewer();
        var content = scrollViewer?.Content as UIElement;
        if (scrollViewer is null || content is null || scrollViewer.ActualHeight <= 1)
        {
            if (Math.Abs(_rowHeight - DefaultRowHeight) < 0.5) return;
            _rowHeight = DefaultRowHeight;
            LayoutCards();
            return;
        }

        double offsetY;
        try
        {
            offsetY = TransformToVisual(content).TransformPoint(new Point(0, 0)).Y;
        }
        catch
        {
            return;
        }

        var available = scrollViewer.ActualHeight - offsetY - PageBottomPadding;
        if (_previewScroller.Visibility == Visibility.Visible) available -= _previewScroller.ActualHeight;

        var rows = MaxRowsOf(ComputePlacements());
        if (rows <= 0) return;

        var next = Math.Clamp((available - (rows - 1) * CardGap) / rows, MinRowHeight, MaxRowHeight);
        if (Math.Abs(next - _rowHeight) < 0.5) return;
        _rowHeight = next;
        LayoutCards();
    }

    private static void AnimateCardLayout(CursorGrid element, (double X, double Y, double W, double H) oldRect,
        (double X, double Y, double W, double H) newRect)
    {
        if (element.RenderTransform is not CompositeTransform transform) return;
        var dx = oldRect.X - newRect.X;
        var dy = oldRect.Y - newRect.Y;
        var sx = oldRect.W > 1 && newRect.W > 1 ? oldRect.W / newRect.W : 1;
        var sy = oldRect.H > 1 && newRect.H > 1 ? oldRect.H / newRect.H : 1;
        transform.TranslateX = dx;
        transform.TranslateY = dy;
        transform.ScaleX = sx;
        transform.ScaleY = sy;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = new Duration(TimeSpan.FromMilliseconds(280));
        var storyboard = new Storyboard();
        void Add(string property, double from, double to)
        {
            var animation = new DoubleAnimation { From = from, To = to, Duration = duration, EasingFunction = easing };
            Storyboard.SetTarget(animation, transform);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }

        if (Math.Abs(dx) > 0.1) Add("TranslateX", dx, 0);
        if (Math.Abs(dy) > 0.1) Add("TranslateY", dy, 0);
        if (Math.Abs(sx - 1) > 0.001) Add("ScaleX", sx, 1);
        if (Math.Abs(sy - 1) > 0.001) Add("ScaleY", sy, 1);
        if (storyboard.Children.Count > 0)
        {
            storyboard.Begin();
        }
    }

    private (int Row, int Column) ReserveSlot(List<bool[]> occupancy, int rowSpan, int columnSpan)
    {
        for (var row = 0; ; row++)
        {
            for (var col = 0; col + columnSpan <= _columns; col++)
            {
                var free = true;
                for (var r = row; r < row + rowSpan && free; r++)
                {
                    if (r >= occupancy.Count) continue;
                    for (var c = col; c < col + columnSpan; c++)
                    {
                        if (!occupancy[r][c]) continue;
                        free = false;
                        break;
                    }
                }

                if (!free) continue;
                for (var r = row; r < row + rowSpan; r++)
                {
                    while (occupancy.Count <= r) occupancy.Add(new bool[_columns]);
                    for (var c = col; c < col + columnSpan; c++) occupancy[r][c] = true;
                }

                return (row, col);
            }
        }
    }

    private CursorGrid BuildCard(OverviewCardConfig config, OverviewCardSpec spec)
    {
        var wrapper = new CursorGrid
        {
            Tag = config.Id,
            RenderTransform = new CompositeTransform { CenterX = 0, CenterY = 0 },
        };
        wrapper.SetCursor(_editing ? InputSystemCursorShape.Hand : null);
        var inner = new Grid();
        wrapper.CardBorder = new Border
        {
            Style = PageUi.Style("AppCardStyle"),
            Padding = new Thickness(14),
            Child = inner,
        };
        wrapper.Children.Add(wrapper.CardBorder);
        var content = (FrameworkElement)spec.Build();
        inner.Children.Add(content);

        if (_editing)
        {
            // In customize mode the card content is a non-interactive surface; the wrapper
            // itself is the hit-test target so its Hand cursor is used everywhere on the card,
            // while the edge/corner resize grips stay hit-testable above it.
            wrapper.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            wrapper.CardBorder!.IsHitTestVisible = false;
            inner.IsHitTestVisible = false;
            AttachResizeGrips(wrapper, config.Id, spec.Title);
            wrapper.PointerEntered += (_, _) => ApplySystemCursor(HandCursor);
            wrapper.PointerMoved += (_, _) => ApplySystemCursor(HandCursor);
            wrapper.PointerExited += (_, _) => { if (_dragId != config.Id) ApplySystemCursor(ArrowCursor); };
            wrapper.PointerPressed += (_, e) => OnCardPointerPressed(config.Id, wrapper, e);
            wrapper.PointerMoved += (_, e) => OnCardPointerMoved(config.Id, wrapper, e);
            wrapper.PointerReleased += (_, e) => OnCardPointerReleased(config.Id, wrapper, e);
            wrapper.PointerCaptureLost += (_, _) => OnCardCaptureLost(config.Id);
        }

        return wrapper;
    }

    // ------------------------------------------------------------------- move by drag

    private void OnCardPointerPressed(string id, CursorGrid wrapper, PointerRoutedEventArgs e)
    {
        if (!_editing || _resizeId is not null || _dragId is not null) return;
        var point = e.GetCurrentPoint(_grid);
        if (!point.Properties.IsLeftButtonPressed) return;
        if (IsInsideButton(e.OriginalSource as DependencyObject, wrapper)) return;
        _dragId = id;
        _dragStart = point.Position;
        _dragMoved = false;
        _dropTargetId = null;
        wrapper.Opacity = 1;
        Canvas.SetZIndex(wrapper, 0);
        if (wrapper.CardBorder is not null) wrapper.CardBorder.ClearValue(Border.BackgroundProperty);
        if (wrapper.RenderTransform is CompositeTransform dragTransform)
        {
            dragTransform.TranslateX = 0;
            dragTransform.TranslateY = 0;
            dragTransform.ScaleX = 1;
            dragTransform.ScaleY = 1;
        }
        wrapper.CapturePointer(e.Pointer);
        ApplySystemCursor(HandCursor);
        wrapper.SetCursor(InputSystemCursorShape.Hand);
        e.Handled = true;
    }

    private void OnCardPointerMoved(string id, CursorGrid wrapper, PointerRoutedEventArgs e)
    {
        if (_dragId != id || _resizeId is not null) return;
        var point = e.GetCurrentPoint(_grid).Position;
        ApplySystemCursor(HandCursor);
        if (!_dragMoved)
        {
            var dx = point.X - _dragStart.X;
            var dy = point.Y - _dragStart.Y;
            if (dx * dx + dy * dy < 36) return;
            _dragMoved = true;
            BeginDragVisual(wrapper);
        }

        // Make the dragged card visibly follow the pointer; the other cards stay put until drop.
        if (wrapper.RenderTransform is CompositeTransform transform)
        {
            transform.TranslateX = point.X - _dragStart.X;
            transform.TranslateY = point.Y - _dragStart.Y;
        }

        wrapper.SetCursor(InputSystemCursorShape.Hand);
        var target = FindWrapperAt(point, id);
        if (target == _dropTargetId) return;
        if (_dropTargetId is not null && _wrappers.TryGetValue(_dropTargetId, out var previous)) SetHighlight(previous, false);
        _dropTargetId = target;
        if (target is not null && _wrappers.TryGetValue(target, out var current)) SetHighlight(current, true);
    }

    private void OnCardPointerReleased(string id, CursorGrid wrapper, PointerRoutedEventArgs e)
    {
        if (_dragId != id) return;
        var releasePoint = e.GetCurrentPoint(_grid).Position;
        var dx = releasePoint.X - _dragStart.X;
        var dy = releasePoint.Y - _dragStart.Y;
        var moved = _dragMoved || dx * dx + dy * dy >= 36;
        var target = FindWrapperAt(releasePoint, id) ?? _dropTargetId;
        ResetDragVisuals();
        wrapper.ReleasePointerCaptures();
        e.Handled = true;
        if (moved && !string.IsNullOrEmpty(target) && target != id)
        {
            MoveCard(id, target!);
        }
    }

    private void OnCardCaptureLost(string id)
    {
        if (_dragId == id) ResetDragVisuals();
    }

    private void ResetDragVisuals()
    {
        if (_dragId is not null && _wrappers.TryGetValue(_dragId, out var dragged))
        {
            dragged.Opacity = 1;
            Canvas.SetZIndex(dragged, 0);
            if (dragged.CardBorder is not null) dragged.CardBorder.ClearValue(Border.BackgroundProperty);
            SetHighlight(dragged, false);
            if (dragged.RenderTransform is CompositeTransform transform)
            {
                transform.TranslateX = 0;
                transform.TranslateY = 0;
                transform.ScaleX = 1;
                transform.ScaleY = 1;
            }
            dragged.SetCursor(_editing ? InputSystemCursorShape.Hand : null);
        }

        if (_dropTargetId is not null && _wrappers.TryGetValue(_dropTargetId, out var target))
        {
            SetHighlight(target, false);
        }

        _dragId = null;
        _dragMoved = false;
        _dropTargetId = null;
    }

    /// <summary>
    /// Lifts the dragged card above its siblings and gives it an opaque card surface while moving,
    /// so translated content never lets the cards underneath bleed through or overlap the text.
    /// </summary>
    private static void BeginDragVisual(CursorGrid wrapper)
    {
        Canvas.SetZIndex(wrapper, 1000);
        wrapper.Opacity = 1;
        if (wrapper.CardBorder is not null)
        {
            var opaque = ThemeService.IsLight
                ? Color.FromArgb(0xFF, 0xF4, 0xF6, 0xFA)
                : Color.FromArgb(0xFF, 0x1C, 0x20, 0x2B);
            wrapper.CardBorder.Background = new SolidColorBrush(opaque);
            wrapper.CardBorder.BorderBrush = GameColors.AccentBrush;
            wrapper.CardBorder.BorderThickness = new Thickness(2);
        }
    }

    private string? FindWrapperAt(Point point, string excludeId)
    {
        string? found = null;
        var tolerance = CardGap / 2.0 + 2;
        double maxBottom = double.NegativeInfinity;
        string? lastId = null;
        foreach (var pair in _wrappers)
        {
            var element = pair.Value;
            var origin = element.TransformToVisual(_grid).TransformPoint(new Point(0, 0));
            var bottom = origin.Y + element.ActualHeight;
            if (pair.Key != excludeId)
            {
                if (bottom > maxBottom)
                {
                    maxBottom = bottom;
                    lastId = pair.Key;
                }

                if (point.X >= origin.X - tolerance && point.X <= origin.X + element.ActualWidth + tolerance
                    && point.Y >= origin.Y - tolerance && point.Y <= bottom + tolerance)
                {
                    found = pair.Key;
                }
            }
        }

        // Dropping in the empty area below the dashboard moves the card to the end.
        if (found is null && lastId is not null && point.Y > maxBottom + tolerance) return lastId;
        return found;
    }

    private static void SetHighlight(CursorGrid wrapper, bool on)
    {
        if (wrapper.CardBorder is null) return;
        if (on)
        {
            wrapper.CardBorder.BorderBrush = GameColors.AccentBrush;
            wrapper.CardBorder.BorderThickness = new Thickness(2);
        }
        else
        {
            wrapper.CardBorder.ClearValue(Border.BorderBrushProperty);
            wrapper.CardBorder.ClearValue(Border.BorderThicknessProperty);
        }
    }

    private void MoveCard(string draggedId, string targetId)
    {
        var from = _configs.FindIndex(c => c.Id == draggedId);
        if (from < 0) return;
        var item = _configs[from];
        _configs.RemoveAt(from);
        var to = _configs.FindIndex(c => c.Id == targetId);
        if (to < 0) to = _configs.Count;
        _configs.Insert(to, item);
        OverviewLayoutPreferences.Save(_preferenceKey, _configs);
        RenderCards();
    }

    private static bool IsInsideButton(DependencyObject? source, DependencyObject stopAt)
    {
        var current = source;
        while (current is not null && !ReferenceEquals(current, stopAt))
        {
            if (current is Button) return true;
            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    // ------------------------------------------------------------- resize by edge drag

    private void AttachResizeGrips(Grid host, string id, string title)
    {
        var right = new CursorGrid
        {
            Width = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 18, 0, 18),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        var bottom = new CursorGrid
        {
            Height = 8,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(18, 0, 18, 0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        var corner = new CursorGrid
        {
            Width = 18,
            Height = 18,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        corner.Children.Add(new TextBlock
        {
            Text = "◢",
            FontSize = 11,
            Foreground = PageUi.Tertiary,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            Margin = new Thickness(0, 0, 2, 0),
        });
        AttachResize(right, id, title, ResizeMode.Width, InputSystemCursorShape.SizeWestEast);
        AttachResize(bottom, id, title, ResizeMode.Height, InputSystemCursorShape.SizeNorthSouth);
        AttachResize(corner, id, title, ResizeMode.Both, InputSystemCursorShape.SizeNorthwestSoutheast);
        host.Children.Add(right);
        host.Children.Add(bottom);
        host.Children.Add(corner);
    }

    private void AttachResize(CursorGrid grip, string id, string title, ResizeMode mode, InputSystemCursorShape shape)
    {
        grip.SetCursor(shape);
        var systemCursor = mode switch
        {
            ResizeMode.Width => SizeWeCursor,
            ResizeMode.Height => SizeNsCursor,
            _ => SizeNwseCursor,
        };
        grip.PointerEntered += (_, _) => ApplySystemCursor(systemCursor);
        grip.PointerMoved += (_, e) =>
        {
            ApplySystemCursor(systemCursor);
            e.Handled = true;
        };
        grip.PointerExited += (_, _) => ApplySystemCursor(HandCursor);
        AutomationProperties.SetName(grip, $"调整大小 {title}");
        grip.PointerPressed += (_, e) => BeginResize(id, grip, mode, e);
        grip.PointerMoved += (_, e) => UpdateResize(grip, e);
        grip.PointerReleased += (_, e) => EndResize(grip, e);
        grip.PointerCaptureLost += (_, _) => OnResizeCaptureLost();
    }

    private void BeginResize(string id, CursorGrid grip, ResizeMode mode, PointerRoutedEventArgs e)
    {
        if (!_editing || _dragId is not null) return;
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed) return;
        var index = _configs.FindIndex(c => c.Id == id);
        if (index < 0) return;
        _resizeId = id;
        _resizeMode = mode;
        GetCursorPos(out _resizeStartScreen);
        _resizeStartSize = _configs[index].Size;
        if (_wrappers.TryGetValue(id, out var wrapper))
        {
            _resizeWrapper = wrapper;
            if (wrapper.CardBorder is not null)
            {
                wrapper.CardBorder.BorderBrush = GameColors.AccentBrush;
                wrapper.CardBorder.BorderThickness = new Thickness(2);
            }
        }

        grip.CapturePointer(e.Pointer);
        grip.Opacity = 0.8;
        e.Handled = true;
    }

    private void UpdateResize(CursorGrid grip, PointerRoutedEventArgs e)
    {
        if (_resizeId is null) return;
        grip.SetCursor(_resizeMode switch
        {
            ResizeMode.Width => InputSystemCursorShape.SizeWestEast,
            ResizeMode.Height => InputSystemCursorShape.SizeNorthSouth,
            _ => InputSystemCursorShape.SizeNorthwestSoutheast,
        });
        if (GetCursorPos(out var current))
        {
            var scale = XamlRoot?.RasterizationScale ?? 1.0;
            if (scale <= 0) scale = 1.0;
            var dx = (current.X - _resizeStartScreen.X) / scale;
            var dy = (current.Y - _resizeStartScreen.Y) / scale;
            var next = ResolveSnappedSize(_resizeStartSize, _resizeMode, dx, dy);
            var index = _configs.FindIndex(c => c.Id == _resizeId);
            if (index >= 0 && _configs[index].Size != next)
            {
                // Live snap preview: reflow the existing wrappers immediately, keeping pointer
                // capture on this grip so the gesture continues smoothly across tier changes.
                _configs[index] = _configs[index] with { Size = next };
                LayoutCards(animate: true);
            }
        }

        e.Handled = true;
    }

    private void EndResize(CursorGrid grip, PointerRoutedEventArgs e)
    {
        if (_resizeId is null) return;
        _resizeId = null;
        grip.ReleasePointerCaptures();
        grip.Opacity = 1;
        CancelResize();
        OverviewLayoutPreferences.Save(_preferenceKey, _configs);
        e.Handled = true;
    }

    private void OnResizeCaptureLost()
    {
        if (_resizeId is null) return;
        _resizeId = null;
        CancelResize();
        OverviewLayoutPreferences.Save(_preferenceKey, _configs);
    }

    private OverviewCardSize ResolveSnappedSize(OverviewCardSize start, ResizeMode mode, double dx, double dy)
    {
        var startCols = start == OverviewCardSize.Small ? 1 : 2;
        var startRows = start == OverviewCardSize.Large ? 2 : 1;
        var cellWidth = CurrentCellWidth();
        var cols = startCols;
        var rows = startRows;
        if (mode is ResizeMode.Width or ResizeMode.Both)
            cols = Math.Clamp(startCols + (int)Math.Round(dx / cellWidth), 1, Math.Min(2, _columns));
        if (mode is ResizeMode.Height or ResizeMode.Both)
            rows = Math.Clamp(startRows + (int)Math.Round(dy / _rowHeight), 1, 2);
        if (cols < 2) return OverviewCardSize.Small;
        return rows >= 2 ? OverviewCardSize.Large : OverviewCardSize.Medium;
    }

    private void CancelResize()
    {
        if (_resizeWrapper is not null)
        {
            _resizeWrapper.CardBorder?.ClearValue(Border.BorderBrushProperty);
            _resizeWrapper.CardBorder?.ClearValue(Border.BorderThicknessProperty);
            _resizeWrapper = null;
        }

        _resizeId = null;
    }

    // ---------------------------------------------------------------- helpers

    private static TextBlock Text(string text, double size, Windows.UI.Text.FontWeight weight, Brush? foreground = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = foreground ?? PageUi.Primary,
        TextTrimming = TextTrimming.CharacterEllipsis,
        MaxLines = 1,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private sealed class CursorGrid : Grid
    {
        public Border? CardBorder { get; set; }

        public void SetCursor(InputSystemCursorShape? shape)
        {
            try
            {
                ProtectedCursor = shape is { } value ? InputSystemCursor.Create(value) : null;
            }
            catch
            {
            }
        }
    }

    private static void ApplySystemCursor(IntPtr cursor)
    {
        try
        {
            SetCursor(cursor);
        }
        catch
        {
        }
    }
}
