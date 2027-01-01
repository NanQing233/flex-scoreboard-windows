using System.Text;
using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Widgets;

/// <summary>
/// File-based hand-off between the WinUI main window and the out-of-process widget provider.
/// Both run in the same MSIX package, so ApplicationData.Current.LocalFolder is shared.
/// </summary>
public static class WidgetStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static string Folder
    {
        get
        {
            try
            {
                return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
            }
            catch
            {
                return AppContext.BaseDirectory;
            }
        }
    }

    public static string StatePath => Path.Combine(Folder, "widget-state.json");

    public static B15WidgetState CreateSample()
    {
        return WidgetStateFactory.FromStore(FlexScoreboardStore.CreateSample());
    }

    public static B15WidgetState CreateLoggedOut() => WidgetStateFactory.CreateLoggedOut();

    public static void Publish(B15WidgetState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Directory.CreateDirectory(Folder);
        var json = JsonSerializer.Serialize(state, JsonOptions);
        var tempPath = $"{StatePath}.tmp-{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tempPath, json, new UTF8Encoding(false));
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    File.Move(tempPath, StatePath, overwrite: true);
                    return;
                }
                catch (IOException) when (attempt < 4)
                {
                    Thread.Sleep(25);
                }
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch
            {
            }
        }
    }

    public static B15WidgetState? TryRead()
    {
        try
        {
            if (!File.Exists(StatePath)) return null;
            string json;
            using (var stream = new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                json = reader.ReadToEnd();
            }

            if (string.IsNullOrWhiteSpace(json)) return null;
            var state = JsonSerializer.Deserialize<B15WidgetState>(json, JsonOptions);
            if (state is null || state.Best15 is null || string.IsNullOrWhiteSpace(state.PlayerName)) return null;
            return state;
        }
        catch
        {
            return null;
        }
    }
}
