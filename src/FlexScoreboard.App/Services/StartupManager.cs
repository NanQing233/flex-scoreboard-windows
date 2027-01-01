using Windows.ApplicationModel;

namespace FlexScoreboard.Services;

public enum AppStartupState
{
    Unavailable,
    Disabled,
    DisabledByUser,
    DisabledByPolicy,
    Enabled,
    EnabledByPolicy,
}

/// <summary>
/// Controls the single packaged Windows startup task. Only the app (FlexScoreboard.exe) is registered
/// at login; the backend is started by the app itself and is never a startup item.
/// </summary>
public static class StartupManager
{
    private const string TaskId = "FlexScoreboardStartup";

    public static async Task<AppStartupState> GetStateAsync()
    {
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            return Map(task.State);
        }
        catch
        {
            return AppStartupState.Unavailable;
        }
    }

    public static async Task<AppStartupState> SetEnabledAsync(bool enabled)
    {
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            if (enabled)
            {
                return Map(await task.RequestEnableAsync());
            }

            task.Disable();
            return Map(task.State);
        }
        catch
        {
            return AppStartupState.Unavailable;
        }
    }

    public static bool IsEnabled(AppStartupState state) =>
        state is AppStartupState.Enabled or AppStartupState.EnabledByPolicy;

    public static string Hint(AppStartupState state) => state switch
    {
        AppStartupState.Enabled or AppStartupState.EnabledByPolicy
            => "登录 Windows 后只启动本应用，本地服务由应用自行拉起。",
        AppStartupState.DisabledByUser
            => "已被系统禁用，请在任务管理器 > 启动应用里重新启用。",
        AppStartupState.DisabledByPolicy
            => "当前系统策略不允许开机自启。",
        AppStartupState.Disabled
            => "登录 Windows 后只启动本应用，本地服务由应用自行拉起。",
        _ => "当前环境无法读取开机自启状态。",
    };

    private static AppStartupState Map(StartupTaskState state) => state switch
    {
        StartupTaskState.Enabled => AppStartupState.Enabled,
        StartupTaskState.Disabled => AppStartupState.Disabled,
        StartupTaskState.DisabledByUser => AppStartupState.DisabledByUser,
        StartupTaskState.EnabledByPolicy => AppStartupState.EnabledByPolicy,
        StartupTaskState.DisabledByPolicy => AppStartupState.DisabledByPolicy,
        _ => AppStartupState.Unavailable,
    };
}
