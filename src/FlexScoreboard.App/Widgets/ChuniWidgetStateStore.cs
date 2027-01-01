using System.Text;
using System.Text.Json;
using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Widgets;

/// <summary>Shared state file for all Chunithm widgets; same hand-off pattern as the maimai state.</summary>
public static class ChuniWidgetStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static string StatePath => Path.Combine(WidgetStateStore.Folder, "chuni-widget-state.json");

    public static ChuniWidgetState CreateSample() => ChuniWidgetStateFactory.CreateSample();

    public static ChuniWidgetState CreateLoggedOut() => ChuniWidgetStateFactory.CreateLoggedOut();

    public static void Publish(ChuniWidgetState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Directory.CreateDirectory(WidgetStateStore.Folder);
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

    public static ChuniWidgetState? TryRead()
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
            var state = JsonSerializer.Deserialize<ChuniWidgetState>(json, JsonOptions);
            if (state is null || string.IsNullOrWhiteSpace(state.PlayerName)) return null;
            return state;
        }
        catch
        {
            return null;
        }
    }
}
