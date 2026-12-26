using System.Globalization;

namespace MaiBoard.Services;

/// <summary>Product name shown in the window, About card and errors; localized for English UI.</summary>
public static class AppBrand
{
    public static bool IsEnglish =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase);

    public static string Name => IsEnglish ? "Flex Scoreboard" : "Flex 查分板";
}
