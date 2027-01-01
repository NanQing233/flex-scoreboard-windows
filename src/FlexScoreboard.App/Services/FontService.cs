using System.Runtime.InteropServices;

namespace FlexScoreboard.Services;

/// <summary>
/// Installed font family names for the settings list.
/// Style faces such as "Segoe UI Semibold" are omitted when the plain family is also installed.
/// Widget cards are drawn by the system widget host and cannot take an arbitrary family.
/// </summary>
public static class FontService
{
    private static readonly string[] StyleSuffixes =
    [
        " Bold Italic", " SemiBold Italic", " Semibold Italic", " ExtraBold Italic",
        " Medium Italic", " Light Italic", " Thin Italic", " Black Italic",
        " Extra Bold", " Ultra Bold", " SemiBold", " Semibold", " ExtraBold",
        " Bold", " Italic", " Itali", " Ital", " Oblique", " Light", " Medium", " Thin", " Black",
        " Regular", " Roman", " 粗体", " 细体", " 特粗", " 纤细", " 斜体", " 常规",
    ];

    public static IReadOnlyList<string> InstalledFamilies()
    {
        var names = EnumerateFaces();
        return names
            .Where(name => !IsStyleOfInstalledFamily(name, names))
            .ToList();
    }

    private static bool IsStyleOfInstalledFamily(string name, ISet<string> families)
    {
        foreach (var suffix in StyleSuffixes)
        {
            if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var family = name[..^suffix.Length].TrimEnd();
            if (family.Length > 0 && families.Contains(family))
            {
                return true;
            }
        }

        return false;
    }

    private static SortedSet<string> EnumerateFaces()
    {
        var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var callback = new EnumFontProc((elf, _, _, _) =>
        {
            try
            {
                var face = Marshal.PtrToStringUni(IntPtr.Add(elf, 28));
                if (!string.IsNullOrWhiteSpace(face) && face[0] != '@')
                {
                    names.Add(face);
                }
            }
            catch
            {
            }

            return 1;
        });

        var logFont = Marshal.AllocHGlobal(92);
        var hdc = IntPtr.Zero;
        try
        {
            for (var i = 0; i < 92; i++)
            {
                Marshal.WriteByte(logFont, i, 0);
            }

            Marshal.WriteByte(logFont, 23, 1);
            hdc = GetDC(IntPtr.Zero);
            EnumFontFamiliesExW(hdc, logFont, callback, IntPtr.Zero, 0);
        }
        catch
        {
        }
        finally
        {
            if (hdc != IntPtr.Zero)
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }

            Marshal.FreeHGlobal(logFont);
            GC.KeepAlive(callback);
        }

        return names;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int EnumFontProc(IntPtr elf, IntPtr metric, uint fontType, IntPtr param);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int EnumFontFamiliesExW(IntPtr hdc, IntPtr logFont, EnumFontProc proc, IntPtr param, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
}
