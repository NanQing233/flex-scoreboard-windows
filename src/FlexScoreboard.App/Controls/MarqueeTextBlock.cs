using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using FontWeight = Windows.UI.Text.FontWeight;

namespace FlexScoreboard.Controls;

/// <summary>
/// Single-line text that stays still when it fits its slot. Only when the naturally rendered
/// text width exceeds the slot does it run a back-and-forth marquee:
/// pause 1s → scroll to the end at ~40 px/s (at least 2s) → pause 1s → scroll back → pause 1s.
/// The TextBlock lives in a horizontal StackPanel, which measures it unconstrained, so its
/// ActualWidth is the true rendered glyph width (not a guess from a detached probe). The
/// scroll distance is exactly naturalWidth - slotWidth, which makes the final keyframe align
/// the last glyph with the right edge of the slot without a trailing gap.
/// </summary>
public sealed class MarqueeTextBlock : Grid
{
    private const double StartHoldSeconds = 1.0;
    private const double TurnHoldSeconds = 1.0;
    private const double EndHoldSeconds = 1.0;
    private const double PixelsPerSecond = 40.0;
    private const double MinimumMoveSeconds = 2.0;

    private readonly TextBlock _text;
    private readonly TranslateTransform _transform = new();
    private Storyboard? _storyboard;
    private bool _isLoaded;
    private double _viewportWidth;

    public MarqueeTextBlock(string text, Brush? foreground = null, double fontSize = 15, FontWeight? fontWeight = null)
    {
        var fullText = (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
        _text = new TextBlock
        {
            Text = fullText,
            FontSize = fontSize,
            FontWeight = fontWeight ?? FontWeights.Normal,
            Foreground = foreground,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.None,
            MaxLines = 1,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransform = _transform,
        };

        // The full name stays in TextBlock.Text and in the automation name even while scrolling.
        AutomationProperties.SetName(_text, fullText);
        AutomationProperties.SetName(this, fullText);

        // A horizontal StackPanel measures children with unbounded width, so the TextBlock is
        // always laid out at its true rendered width even when that exceeds this slot.
        var host = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        host.Children.Add(_text);
        Children.Add(host);

        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Center;

        SizeChanged += OnSizeChanged;
        _text.SizeChanged += OnTextSizeChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public string Text => _text.Text;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        _viewportWidth = ActualWidth;
        UpdateClip(ActualWidth, ActualHeight);
        // Let the first layout pass finish measuring the unconstrained TextBlock before deciding.
        DispatcherQueue.TryEnqueue(Evaluate);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        StopAnimation();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _viewportWidth = e.NewSize.Width;
        UpdateClip(e.NewSize.Width, e.NewSize.Height);
        if (_isLoaded) Evaluate();
    }

    private void OnTextSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_isLoaded) Evaluate();
    }

    private void UpdateClip(double width, double height)
    {
        Clip = new RectangleGeometry { Rect = new Rect(0, 0, Math.Max(0, width), Math.Max(0, height)) };
    }

    private void StopAnimation()
    {
        if (_storyboard is not null)
        {
            _storyboard.Stop();
            _storyboard = null;
        }

        _transform.X = 0;
    }

    private void Evaluate()
    {
        StopAnimation();
        if (!_isLoaded) return;

        // SizeChanged can fire before ActualWidth reflects the new size; always use the
        // width reported by the event (or by Loaded) so we never scroll based on a stale,
        // narrower slot.
        var viewport = _viewportWidth > 1 ? _viewportWidth : ActualWidth;
        if (viewport <= 1 || string.IsNullOrEmpty(_text.Text)) return;

        // ActualWidth is the real arranged width from the unconstrained horizontal StackPanel.
        var natural = _text.ActualWidth > 1 ? _text.ActualWidth : _text.DesiredSize.Width;
        var distance = natural - viewport;
        if (distance <= 1.5)
        {
            // Fits: stay completely still, with no animation or timer.
            return;
        }

        StartAnimation(distance);
    }

    private void StartAnimation(double distance)
    {
        var moveSeconds = Math.Max(MinimumMoveSeconds, distance / PixelsPerSecond);
        var t1 = StartHoldSeconds;
        var t2 = t1 + moveSeconds;
        var t3 = t2 + TurnHoldSeconds;
        var t4 = t3 + moveSeconds;
        var t5 = t4 + EndHoldSeconds;

        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = new Duration(TimeSpan.FromSeconds(t5)),
            EnableDependentAnimation = true,
            RepeatBehavior = RepeatBehavior.Forever,
        };
        animation.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = 0 });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t1)), Value = 0 });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t2)), Value = -distance });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t3)), Value = -distance });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t4)), Value = 0 });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t5)), Value = 0 });

        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        Storyboard.SetTarget(animation, _transform);
        Storyboard.SetTargetProperty(animation, "X");
        _storyboard = storyboard;
        storyboard.Begin();
    }
}
