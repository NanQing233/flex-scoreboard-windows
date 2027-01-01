using System.Globalization;

namespace FlexScoreboard.Core.Plugins;

/// <summary>
/// A small expression language for plugin score rules. It is deliberately not arbitrary
/// JavaScript: variables, arithmetic, comparisons and a few pure helpers only.
/// Variables: rating (the value produced by the previous rule in the chain),
/// originalRating (the unmodified input rating of the chain), constant, score, level.
/// Branches are evaluated eagerly: both sides of <c>?:</c> and all arguments of <c>if(...)</c>
/// are evaluated before the condition selects a result.
/// </summary>
public sealed class NativeScoreExpression
{
    private const int MaxLength = 512;
    private readonly string _source;

    private NativeScoreExpression(string source) => _source = source;

    public static bool TryCompile(string? source, out NativeScoreExpression? expression) =>
        TryCompile(source, out expression, out _);

    /// <summary>
    /// Validates syntax, identifiers and function arity without depending on a sample input's
    /// numeric result. A syntactically valid expression such as <c>rating / (score - 1) + 100</c>
    /// must compile even when a placeholder evaluation would divide by zero; only its runtime
    /// result (finite or not) decides whether the rule falls back to the incoming rating.
    /// </summary>
    public static bool TryCompile(string? source, out NativeScoreExpression? expression, out string? error)
    {
        expression = null;
        error = null;
        if (string.IsNullOrWhiteSpace(source))
        {
            error = "Expression is empty.";
            return false;
        }
        if (source.Length > MaxLength)
        {
            error = $"Expression is longer than {MaxLength} characters.";
            return false;
        }
        try
        {
            // Validation only: the parsed value is deliberately ignored here.
            _ = new Parser(source).ParseAll(new Parser.Context(0, 0, 0, 0, 0));
            expression = new NativeScoreExpression(source);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
    }

    public double Evaluate(double rating, double constant, double? score, double level = 0, double? originalRating = null)
    {
        try
        {
            return new Parser(_source).ParseAll(new Parser.Context(rating, constant, score ?? 0, level, originalRating ?? rating));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return double.NaN;
        }
    }

    private sealed class Parser
    {
        internal readonly record struct Context(double Rating, double Constant, double Score, double Level, double OriginalRating);
        private readonly string _text;
        private Context _context;
        private int _pos;

        public Parser(string text) => _text = text;

        public double ParseAll(Context context)
        {
            _context = context;
            var value = ParseExpression();
            SkipWhitespace();
            if (_pos < _text.Length) throw new FormatException("Unexpected token.");
            return value;
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos])) _pos++;
        }

        private bool Take(char ch)
        {
            SkipWhitespace();
            if (_pos < _text.Length && _text[_pos] == ch)
            {
                _pos++;
                return true;
            }
            return false;
        }

        private void Expect(char ch)
        {
            if (!Take(ch)) throw new FormatException($"Expected {ch}.");
        }

        private double ParseExpression()
        {
            var condition = ParseComparison();
            SkipWhitespace();
            if (_pos < _text.Length && _text[_pos] == '?')
            {
                _pos++;
                var whenTrue = ParseExpression();
                Expect(':');
                var whenFalse = ParseExpression();
                return condition != 0 && !double.IsNaN(condition) ? whenTrue : whenFalse;
            }
            return condition;
        }

        private double ParseComparison()
        {
            var left = ParseAdditive();
            SkipWhitespace();
            if (_pos >= _text.Length) return left;
            var op = _text[_pos];
            string? comparison = null;
            if (op is '<' or '>' or '=' or '!')
            {
                if (_pos + 1 < _text.Length && _text[_pos + 1] == '=')
                {
                    comparison = _text.Substring(_pos, 2);
                    _pos += 2;
                }
                else if (op is '<' or '>')
                {
                    comparison = op.ToString();
                    _pos++;
                }
                else
                {
                    throw new FormatException("Unexpected comparison operator.");
                }
            }
            if (comparison is null) return left;
            var right = ParseAdditive();
            return comparison switch
            {
                "<" => left < right ? 1 : 0,
                "<=" => left <= right ? 1 : 0,
                ">" => left > right ? 1 : 0,
                ">=" => left >= right ? 1 : 0,
                "==" => left == right ? 1 : 0,
                "!=" => left != right ? 1 : 0,
                _ => throw new FormatException("Unknown comparison."),
            };
        }

        private double ParseAdditive()
        {
            var value = ParseMultiplicative();
            while (true)
            {
                SkipWhitespace();
                if (_pos >= _text.Length || (_text[_pos] != '+' && _text[_pos] != '-')) return value;
                var op = _text[_pos++];
                var right = ParseMultiplicative();
                value = op == '+' ? value + right : value - right;
            }
        }

        private double ParseMultiplicative()
        {
            var value = ParseUnary();
            while (true)
            {
                SkipWhitespace();
                if (_pos >= _text.Length || (_text[_pos] != '*' && _text[_pos] != '/' && _text[_pos] != '%')) return value;
                var op = _text[_pos++];
                var right = ParseUnary();
                value = op switch
                {
                    '*' => value * right,
                    '/' => right == 0 ? double.NaN : value / right,
                    _ => right == 0 ? double.NaN : value % right,
                };
            }
        }

        private double ParseUnary()
        {
            SkipWhitespace();
            if (_pos < _text.Length && (_text[_pos] == '+' || _text[_pos] == '-'))
            {
                var op = _text[_pos++];
                var value = ParseUnary();
                return op == '-' ? -value : value;
            }
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            SkipWhitespace();
            if (_pos >= _text.Length) throw new FormatException("Unexpected end of expression.");
            var ch = _text[_pos];
            if (ch == '(')
            {
                _pos++;
                var value = ParseExpression();
                Expect(')');
                return value;
            }
            if (ch == '.' || char.IsDigit(ch))
            {
                var start = _pos;
                while (_pos < _text.Length && (char.IsDigit(_text[_pos]) || _text[_pos] == '.')) _pos++;
                if (_pos < _text.Length && (_text[_pos] == 'e' || _text[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _text.Length && (_text[_pos] == '+' || _text[_pos] == '-')) _pos++;
                    while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
                }
                if (!double.TryParse(_text[start.._pos], NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    || !double.IsFinite(number)) throw new FormatException("Invalid number.");
                return number;
            }
            if (char.IsLetter(ch) || ch == '_')
            {
                var start = _pos;
                while (_pos < _text.Length && (char.IsLetterOrDigit(_text[_pos]) || _text[_pos] == '_')) _pos++;
                var identifier = _text[start.._pos];
                SkipWhitespace();
                if (_pos < _text.Length && _text[_pos] == '(')
                {
                    _pos++;
                    var args = new List<double>();
                    if (!Take(')'))
                    {
                        while (true)
                        {
                            args.Add(ParseExpression());
                            if (Take(')')) break;
                            Expect(',');
                        }
                    }
                    return Call(identifier, args);
                }
                return identifier.ToLowerInvariant() switch
                {
                    "rating" => _context.Rating,
                    "originalrating" => _context.OriginalRating,
                    "constant" => _context.Constant,
                    "score" => _context.Score,
                    "level" => _context.Level,
                    _ => throw new FormatException($"Unknown variable '{identifier}'."),
                };
            }
            throw new FormatException("Unexpected character.");
        }

        private static double Call(string name, List<double> args)
        {
            bool Has(int count) => args.Count == count;
            var key = name.ToLowerInvariant();
            return key switch
            {
                "min" when Has(2) => Math.Min(args[0], args[1]),
                "max" when Has(2) => Math.Max(args[0], args[1]),
                "abs" when Has(1) => Math.Abs(args[0]),
                "round" when Has(1) => Math.Round(args[0], MidpointRounding.AwayFromZero),
                "floor" when Has(1) => Math.Floor(args[0]),
                "ceil" when Has(1) => Math.Ceiling(args[0]),
                "clamp" when Has(3) => args[1] > args[2] ? double.NaN : Math.Clamp(args[0], args[1], args[2]),
                "if" when Has(3) => args[0] != 0 && !double.IsNaN(args[0]) ? args[1] : args[2],
                "min" or "max" or "round" or "floor" or "ceil" => throw new FormatException(
                    $"Function '{name}' received {args.Count} argument(s); expected {(key is "min" or "max" ? 2 : 1)}."),
                "clamp" or "if" => throw new FormatException(
                    $"Function '{name}' received {args.Count} argument(s); expected 3."),
                _ => throw new FormatException($"Unknown function '{name}'."),
            };
        }
    }
}
