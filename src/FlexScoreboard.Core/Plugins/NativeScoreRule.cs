using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FlexScoreboard.Core.Plugins;

/// <summary>A bounded, declarative adjustment to the displayed single-chart rating.</summary>
public sealed record NativeScoreRule(string Game, string EnabledSetting, double RatingScale, double RatingOffset, string? RatingColor,
    double ConstantFactor, double ScoreFactor, double? MinScore, double? MaxScore,
    string? AchievementColor = null, string? RatingBackground = null, NativeScoreExpression? Expression = null)
{
    /// <summary>
    /// Applies this rule to <paramref name="value"/>. When called as part of a chain,
    /// <paramref name="originalRating"/> is the unmodified rating that entered the chain;
    /// expressions see <c>rating</c> as the current value and <c>originalRating</c> as that
    /// chain input. A direct call without it treats <paramref name="value"/> as the original.
    /// </summary>
    public double Apply(double value, double constant, double? score, double level = 0, double? originalRating = null)
    {
        if (score is null && (ScoreFactor != 0 || MinScore.HasValue || MaxScore.HasValue)) return value;
        if (score is double s && ((MinScore.HasValue && s < MinScore) || (MaxScore.HasValue && s > MaxScore))) return value;
        var result = Expression is not null
            ? Expression.Evaluate(value, constant, score, level, originalRating ?? value)
            : value * RatingScale + constant * ConstantFactor + (score ?? 0) * ScoreFactor + RatingOffset;
        return double.IsFinite(result) ? Math.Clamp(result, 0, 1_000_000) : value;
    }

    public static IReadOnlyList<NativeScoreRule> Parse(JsonElement manifest) =>
    Parse(manifest, message => Trace.WriteLine("[FlexScoreboard] " + message));

    /// <summary>
    /// Parses the declared rules. Invalid rules are skipped independently and reported with
    /// their 0-based <c>nativeScoreRules[index]</c> and a reason through <paramref name="onDiagnostic"/>.
    /// The one-argument overload writes the same messages to <see cref="Trace"/> as a minimal log;
    /// callers with a real log sink can pass the sink explicitly.
    /// </summary>
    public static IReadOnlyList<NativeScoreRule> Parse(JsonElement manifest, Action<string>? onDiagnostic)
    {
        var result = new List<NativeScoreRule>();
        void Report(string message) => onDiagnostic?.Invoke(message);
        if (manifest.ValueKind != JsonValueKind.Object
            || !manifest.TryGetProperty("contributions", out var contributions)) return result;
        if (contributions.ValueKind != JsonValueKind.Object)
        {
            Report("nativeScoreRules ignored: contributions must be an object.");
            return result;
        }
        if (!contributions.TryGetProperty("nativeScoreRules", out var rules)) return result;
        if (rules.ValueKind != JsonValueKind.Array)
        {
            Report("nativeScoreRules ignored: expected an array.");
            return result;
        }

        var ruleCount = rules.GetArrayLength();
        if (ruleCount > 64) Report($"nativeScoreRules: only the first 64 of {ruleCount} rules are considered.");
        for (var index = 0; index < Math.Min(ruleCount, 64); index++)
        {
            var rule = rules[index];
            if (rule.ValueKind != JsonValueKind.Object)
            {
                Report($"nativeScoreRules[{index}] ignored: rule must be an object.");
                continue;
            }
            string? ReadString(string name) => rule.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            bool ReadNumber(string name, double fallback, out double number)
            {
                number = fallback;
                return !rule.TryGetProperty(name, out var value)
                    || (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out number) && double.IsFinite(number));
            }
            var game = ReadString("game");
            if (game is not ("maimai" or "chunithm"))
            {
                Report($"nativeScoreRules[{index}] ignored: game must be \"maimai\" or \"chunithm\".");
                continue;
            }
            var setting = ReadString("enabledSetting");
            if (string.IsNullOrWhiteSpace(setting) || setting.Length > 80)
            {
                Report($"nativeScoreRules[{index}] ignored: enabledSetting must be a non-empty string of at most 80 characters.");
                continue;
            }

            NativeScoreExpression? expression = null;
            if (rule.TryGetProperty("ratingExpression", out var expressionProperty))
            {
                // A declared expression must be a string. A numeric/null/object value is a broken
                // declaration, not "no expression": ignore the whole rule instead of silently
                // falling back to the default affine formula.
                if (expressionProperty.ValueKind != JsonValueKind.String)
                {
                    Report($"nativeScoreRules[{index}] ignored: ratingExpression must be a string.");
                    continue;
                }
                if (!NativeScoreExpression.TryCompile(expressionProperty.GetString(), out expression, out var expressionError))
                {
                    Report($"nativeScoreRules[{index}] ignored: invalid ratingExpression: {expressionError}");
                    continue;
                }
            }

            var color = ReadString("ratingColor");
            var achievementColor = ReadString("achievementColor");
            var ratingBackground = ReadString("ratingBackground");
            bool ValidColor(string name, string? value) => !rule.TryGetProperty(name, out _)
                || (value is not null && Regex.IsMatch(value, "^#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$"));
            bool ReadOptionalNumber(string name, out double? number)
            {
                number = null;
                if (!rule.TryGetProperty(name, out var value)) return true;
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var n) || !double.IsFinite(n) || Math.Abs(n) > 10_000_000) return false;
                number = n;
                return true;
            }
            if (!ReadNumber("ratingScale", 1, out var scale)
                || !ReadNumber("ratingOffset", 0, out var offset)
                || !ReadNumber("constantFactor", 0, out var constantFactor)
                || !ReadNumber("scoreFactor", 0, out var scoreFactor))
            {
                Report($"nativeScoreRules[{index}] ignored: ratingScale/ratingOffset/constantFactor/scoreFactor must be finite numbers.");
                continue;
            }
            if (!ReadOptionalNumber("minScore", out var minScore) || !ReadOptionalNumber("maxScore", out var maxScore))
            {
                Report($"nativeScoreRules[{index}] ignored: minScore/maxScore must be finite numbers with absolute value at most 10000000.");
                continue;
            }
            if (scale < 0 || scale > 10 || offset < -10000 || offset > 10000
                || Math.Abs(constantFactor) > 10000 || Math.Abs(scoreFactor) > 10000
                || (minScore.HasValue && maxScore.HasValue && minScore > maxScore))
            {
                Report($"nativeScoreRules[{index}] ignored: numeric parameters are outside their allowed ranges or minScore > maxScore.");
                continue;
            }
            if (!ValidColor("ratingColor", color) || !ValidColor("achievementColor", achievementColor)
                || !ValidColor("ratingBackground", ratingBackground))
            {
                Report($"nativeScoreRules[{index}] ignored: ratingColor/achievementColor/ratingBackground must be #RRGGBB or #AARRGGBB.");
                continue;
            }
            result.Add(new NativeScoreRule(game, setting, scale, offset, color, constantFactor, scoreFactor, minScore, maxScore, achievementColor, ratingBackground, expression));
        }
        return result;
    }
}
