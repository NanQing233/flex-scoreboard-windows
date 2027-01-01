using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Plugins;
using FlexScoreboard.Plugins;
using FlexScoreboard.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace FlexScoreboard.Pages;

public sealed partial class SearchPage : Page
{
    private bool _ready;

    public SearchPage()
    {
        InitializeComponent();
        TypeCombo.SelectedIndex = 0;
        DifficultyCombo.SelectedIndex = 0;
        ComboCombo.SelectedIndex = 0;
        SortCombo.SelectedIndex = 0;
        _ready = true;
        ApplyFilters();
        NativeRuleRefresh.Attach(this, ApplyFilters);
    }

    private void OnKeywordTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_ready) ApplyFilters();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) ApplyFilters();
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _ready = false;
        KeywordBox.Text = string.Empty;
        TypeCombo.SelectedIndex = 0;
        DifficultyCombo.SelectedIndex = 0;
        ComboCombo.SelectedIndex = 0;
        SortCombo.SelectedIndex = 0;
        _ready = true;
        ApplyFilters();
        KeywordBox.Focus(FocusState.Programmatic);
    }

    private void OnResultClicked(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ScoreCardView view)
        {
            var chart = view.Model;
            App.ShowSongPreview(GameKind.Maimai, chart.SongId, (int)chart.Type, (int)chart.Difficulty, chart, null);
        }
    }

    private void ApplyFilters()
    {
        var query = new ScoreQuery(
            Keyword: KeywordBox.Text,
            Type: TypeCombo.SelectedIndex switch
            {
                1 => ChartType.Dx,
                2 => ChartType.Standard,
                _ => null,
            },
            Difficulty: DifficultyCombo.SelectedIndex switch
            {
                1 => ChartDifficulty.Master,
                2 => ChartDifficulty.ReMaster,
                3 => ChartDifficulty.Expert,
                4 => ChartDifficulty.Advanced,
                5 => ChartDifficulty.Basic,
                _ => null,
            },
            FcFilter: ComboCombo.SelectedIndex switch
            {
                1 => ScoreFcFilter.FullCombo,
                2 => ScoreFcFilter.AllPerfect,
                3 => ScoreFcFilter.NotFullCombo,
                _ => ScoreFcFilter.Any,
            },
            Sort: ((SortCombo.SelectedItem as ComboBoxItem)?.Tag as string) switch
            {
                "score" => ScoreSortMode.AchievementDescending,
                "constant" => ScoreSortMode.ConstantDescending,
                "difficulty" => ScoreSortMode.DifficultyDescending,
                _ => ScoreSortMode.RatingDescending,
            });

        var store = App.Store;
        var results = store.Search(query);
        var rules = NativeScoreRules.Active("maimai");
        if (rules.Count > 0)
            results = NativeScoreProjection.Sort(results, (SortCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "rating", rules);
        ResultsRepeater.ItemsSource = results.Select(score => new ScoreCardView(score, rules: rules)).ToList();
        ResultBadgeText.Text = $"找到 {results.Count} / {store.AllScores.Count} 张谱面";
        EmptyState.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultsScroller.Visibility = results.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        SearchSubtitleText.Text = "搜索成绩中的谱面，支持关键词和多条件组合筛选。";
        FilterHintText.Text = $"搜索范围：{store.AllScores.Count} 张谱面最佳成绩。关键词匹配曲名、曲师与难度；AP / AP+ 也计入 FC 及以上。";

        if (store.AllScores.Count == 0)
        {
            EmptyTitleText.Text = "暂无可搜索的谱面";
            EmptyHintText.Text = "当前玩家没有可搜索的成绩。";
        }
        else
        {
            EmptyTitleText.Text = "没有匹配的谱面";
            EmptyHintText.Text = "换一个关键词，或点「重置」清除筛选条件再试。";
        }
    }
}
