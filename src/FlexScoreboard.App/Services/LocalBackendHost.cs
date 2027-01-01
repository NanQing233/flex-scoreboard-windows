using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Windows.Storage;

namespace FlexScoreboard.Services;

/// <summary>
/// Owns the bundled local ASP.NET Core backend process. The app starts it on launch, keeps
/// the DPAPI-encrypted OAuth token in the package LocalState so existing sessions survive
/// updates, and kills the process when the app exits (including a Job Object kill-on-close
/// fallback for crashes). The backend is never registered for Windows startup.
/// </summary>
public static class LocalBackendHost
{
    private const string BackendRelativeExe = @"Backend\FlexScoreboard.Backend.exe";
    private const string TokenFileName = "oauth-tokens.bin";
    private const uint JobObjectExtendedLimitInformation = 9;
    private const uint JobObjectLimitKillOnJobClose = 0x2000;

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly HttpClient HealthClient = new() { Timeout = TimeSpan.FromMilliseconds(900) };
    private static readonly object LogGate = new();
    private static readonly Lazy<string> HostTokenValue = new(() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    private static Process? _process;
    private static IntPtr _job = IntPtr.Zero;
    private static uint _jobPid;
    private static string? _appliedServiceMode;
    private static string? _appliedServiceAddress;
    private static string? _redactedProxyAddress;
    private static string? _previousRedactedProxyAddress;

    public static string DataDirectory
    {
        get
        {
            try
            {
                return ApplicationData.Current.LocalFolder.Path;
            }
            catch
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "FlexScoreboard");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }

    public static string TokenFile => Path.Combine(DataDirectory, TokenFileName);
    public static string LogFile => Path.Combine(DataDirectory, "backend.log");
    public static string? LastError { get; private set; }

    public static bool IsRunning => _process is { HasExited: false };

    /// <summary>Per-process secret sent by the desktop client to authenticate mutating backend requests.</summary>
    public static string HostToken => HostTokenValue.Value;

    public static async Task EnsureStartedAsync(CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_process is { HasExited: false })
            {
                // 只重启本应用启动的进程。用户另开、且健康检查对不上本应用的进程，仍走下面的原有判断。
                if (await IsHealthyAsync(cancellationToken).ConfigureAwait(false)
                    && ProxySettings.Current.Application.Matches(_appliedServiceMode, _appliedServiceAddress))
                {
                    return;
                }

                StopOwnedProcess();
            }

            LastError = null;
            Directory.CreateDirectory(DataDirectory);

            // If an earlier instance/crashed launch left the service behind, reuse its PID from
            // /health only long enough to terminate it; the new service is owned by this app.
            var existingPid = await TryGetHealthyPidAsync(cancellationToken).ConfigureAwait(false);
            if (existingPid is > 0 and var pid)
            {
                TryKillPreviousBackend(pid);
                await WaitUntilPortClosedAsync(cancellationToken).ConfigureAwait(false);
            }

            MigrateLegacyToken();
            StartOwnedProcess(cancellationToken);
            await WaitUntilHealthyAsync(cancellationToken).ConfigureAwait(false);
            LastError = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LastError = ex.Message;
            StopOwnedProcess();
            throw new BackendException(ex.Message, inner: ex);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>Synchronous cleanup safe to call from AppWindow.Closing / tray exit / ProcessExit.</summary>
    public static void Stop()
    {
        try
        {
            StopOwnedProcess();
        }
        catch
        {
            // Shutdown cleanup must never block closing the app.
        }
    }

    private static void MigrateLegacyToken()
    {
        if (File.Exists(TokenFile)) return;

        var candidates = new List<string>();
        var legacyOverride = Environment.GetEnvironmentVariable("FLEXSCOREBOARD_LEGACY_TOKEN_FILE");
        if (!string.IsNullOrWhiteSpace(legacyOverride)) candidates.Add(legacyOverride.Trim());
        candidates.Add(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FlexScoreboard",
            TokenFileName));
        candidates.Add(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MaiBoard",
            TokenFileName));

        foreach (var candidate in candidates)
        {
            try
            {
                if (!File.Exists(candidate)) continue;
                Directory.CreateDirectory(DataDirectory);
                File.Copy(candidate, TokenFile, overwrite: false);
                return;
            }
            catch
            {
                // Try the next candidate; a failed migration simply means the user logs in again.
            }
        }
    }

    private static void StartOwnedProcess(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var exe = Path.Combine(AppContext.BaseDirectory, BackendRelativeExe);
        if (!File.Exists(exe))
            throw new InvalidOperationException("未找到内置本地服务，请重新安装应用。");

        var baseAddress = App.Backend.BaseAddress;
        var listenUrl = baseAddress.ToString().TrimEnd('/');
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = DataDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.Environment["FLEXSCOREBOARD_BACKEND_URL"] = listenUrl;
        psi.Environment["FLEXSCOREBOARD_HOST_TOKEN"] = HostToken;
        psi.Environment["LXNS_OAUTH_TOKEN_FILE"] = TokenFile;
        psi.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = Path.Combine(DataDirectory, "backend-runtime");
        // Keep an explicitly configured OAuth config override; otherwise the backend uses its
        // standard C:\secrets\lxns-oauth.json default. Do not pass a legacy developer key.
        psi.Environment.Remove("LXNS_API_KEY_FILE");
        psi.Environment.Remove("LXNS_OAUTH_TOKEN_FILE_OVERRIDE");
        var serviceProxy = ProxySettings.Current.Application;
        RememberProxyForLogRedaction(serviceProxy.Address);
        serviceProxy.ApplyTo(psi);

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => AppendLog(e.Data);
        process.ErrorDataReceived += (_, e) => AppendLog(e.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _process = process;
        _appliedServiceMode = serviceProxy.Mode;
        _appliedServiceAddress = serviceProxy.Address;
        AttachToKillOnCloseJob(process);
    }

    private static async Task WaitUntilHealthyAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(18);
        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_process is null || _process.HasExited)
                throw new InvalidOperationException("本地服务启动失败，请查看应用数据目录中的 backend.log。");
            if (await IsHealthyAsync(cancellationToken).ConfigureAwait(false)) return;
            await Task.Delay(180, cancellationToken).ConfigureAwait(false);
        }

        throw new InvalidOperationException("本地服务启动超时，请查看应用数据目录中的 backend.log。");
    }

    private static async Task WaitUntilPortClosedAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(4);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (!await IsHealthyAsync(cancellationToken).ConfigureAwait(false)) return;
            await Task.Delay(150, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<bool> IsHealthyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await HealthClient
                .GetAsync(new Uri(App.Backend.BaseAddress, "health"), cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return false;
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            return doc.RootElement.TryGetProperty("status", out var status)
                && string.Equals(status.GetString(), "ok", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<int?> TryGetHealthyPidAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await HealthClient
                .GetAsync(new Uri(App.Backend.BaseAddress, "health"), cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            if (doc.RootElement.TryGetProperty("pid", out var pid) && pid.TryGetInt32(out var value) && value > 0)
                return value;
        }
        catch
        {
        }

        return null;
    }

    private static void TryKillPreviousBackend(int pid)
    {
        try
        {
            using var previous = Process.GetProcessById(pid);
            var name = previous.ProcessName;
            // Only terminate a process unambiguously named as one of our backend executables.
            // Never kill an arbitrary `dotnet` process that merely holds the port or reused a
            // PID reported by an unrelated local service's /health response.
            if (!name.Equals("FlexScoreboard.Backend", StringComparison.OrdinalIgnoreCase)
                && !name.Equals("MaiBoard.Backend", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            previous.Kill(entireProcessTree: true);
            previous.WaitForExit(2500);
        }
        catch
        {
            // Already gone or not ours; the port wait/start error below is the final arbiter.
        }
    }

    private static void StopOwnedProcess()
    {
        _appliedServiceMode = null;
        _appliedServiceAddress = null;
        var process = Interlocked.Exchange(ref _process, null);
        if (process is not null)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                }
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        if (_job != IntPtr.Zero)
        {
            // Closing the last job handle terminates any remaining child even if the app crashed.
            CloseHandle(_job);
            _job = IntPtr.Zero;
        }
    }

    private static void AttachToKillOnCloseJob(Process process)
    {
        try
        {
            var job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return;
            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
            {
                BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
                {
                    LimitFlags = JobObjectLimitKillOnJobClose,
                },
            };
            var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
            var ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(info, ptr, false);
                if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ptr, (uint)size)
                    || !AssignProcessToJobObject(job, process.Handle))
                {
                    CloseHandle(job);
                    return;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }

            _job = job;
            _jobPid = (uint)process.Id;
        }
        catch
        {
            // Best-effort hardening; explicit Stop() still runs on normal exit.
        }
    }

    private static void RememberProxyForLogRedaction(string? address)
    {
        if (string.IsNullOrEmpty(address)) return;
        if (string.Equals(address, _redactedProxyAddress, StringComparison.Ordinal)
            || string.Equals(address, _previousRedactedProxyAddress, StringComparison.Ordinal))
        {
            return;
        }

        _previousRedactedProxyAddress = _redactedProxyAddress;
        _redactedProxyAddress = address;
    }

    private static bool ContainsProxyAddress(string line)
        => Contains(_redactedProxyAddress, line) || Contains(_previousRedactedProxyAddress, line);

    private static bool Contains(string? secret, string text)
        => !string.IsNullOrEmpty(secret) && text.Contains(secret, StringComparison.OrdinalIgnoreCase);

    private static void AppendLog(string? line)
    {
        if (string.IsNullOrWhiteSpace(line) || ContainsProxyAddress(line)) return;
        try
        {
            lock (LogGate)
            {
                File.AppendAllText(LogFile, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {line}{Environment.NewLine}");
            }
        }
        catch
        {
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr hJob, uint infoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }
}
