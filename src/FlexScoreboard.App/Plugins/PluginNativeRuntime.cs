using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;

namespace FlexScoreboard.Plugins;

/// <summary>
/// Explicit high-trust plugin extension. The manifest must opt in with a native
/// section; managed assemblies expose a synchronous public static method matching
/// (string hook, string payload) or (string payload), and unmanaged libraries export
/// a cdecl UTF-8 JSON function. Code loaded here runs in the host process by user choice.
/// </summary>
internal static class PluginNativeRuntime
{
    private static readonly ConcurrentDictionary<string, PluginRuntimeState> States = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object StatesGate = new();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr NativeInvoke(IntPtr input);

    private sealed class PluginRuntimeState
    {
        public readonly object Gate = new();
        public ManagedEntry? Managed;
        public UnmanagedEntry? Unmanaged;
    }

    private sealed record ManagedEntry(string Path, string Hash, PluginLoadContext Context, Assembly Assembly);
    private sealed record UnmanagedEntry(string Path, string Hash, string Export, IntPtr Handle, NativeInvoke Invoke);

    private sealed class PluginLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;

    public PluginLoadContext(string path) : base("FlexScoreboard.Plugin:" + Path.GetFileName(path), isCollectible: true)
        {
            _resolver = new AssemblyDependencyResolver(path);
        }

        protected override Assembly? Load(AssemblyName name)
        {
            var dependency = _resolver.ResolveAssemblyToPath(name);
            if (dependency is null) return null;
            using var stream = File.OpenRead(dependency);
            return LoadFromStream(stream);
        }

        protected override IntPtr LoadUnmanagedDll(string name)
        {
            var dependency = _resolver.ResolveUnmanagedDllToPath(name);
            return dependency is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(dependency);
        }
    }

    public static object? Invoke(InstalledPlugin plugin, string hook, JsonElement payload)
    {
        var native = plugin.Manifest.Native
            ?? throw new PluginInstallException("这个插件没有声明 native 扩展。");
        var input = payload.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? "{}"
            : payload.GetRawText();
        var key = Path.GetFullPath(plugin.RootPath);
        PluginRuntimeState state;
        lock (StatesGate)
        {
            state = States.GetOrAdd(key, static _ => new PluginRuntimeState());
        }
        lock (state.Gate)
        {
            // ReleaseForRoot removes the entry before taking this gate. If it won the race
            // while this call was fetching/waiting for the state, do not load a new image
            // into a state that is no longer tracked.
            if (!States.TryGetValue(key, out var current) || !ReferenceEquals(current, state))
                throw new PluginInstallException("插件已更新或卸载，请重试。");
            if (!string.IsNullOrWhiteSpace(native.Library))
                return InvokeUnmanaged(state, plugin.RootPath, native, input);
            if (!string.IsNullOrWhiteSpace(native.Assembly))
                return InvokeManaged(state, plugin.RootPath, native, hook, input);
        }
        throw new PluginInstallException("native 配置缺少 assembly 或 library。");
    }

    private static object? InvokeManaged(PluginRuntimeState state, string root, PluginNativeContribution native, string hook, string input)
    {
        var path = PluginManifestIO.ResolveFile(root, native.Assembly);
        if (!File.Exists(path)) throw new PluginInstallException("native 程序集不存在：" + native.Assembly);
        var hash = HashFile(path);
        if (state.Managed is null
            || !string.Equals(state.Managed.Path, path, StringComparison.OrdinalIgnoreCase)
            || state.Managed.Hash != hash)
        {
            if (state.Managed is not null)
            {
                state.Managed.Context.Unload();
                state.Managed = null;
            }
            var context = new PluginLoadContext(path);
            // Load from memory rather than mapping by path. Windows can keep an old
            // image mapping for the same path after an in-place plugin update, which
            // would otherwise execute the previous DLL even after a fresh hash check.
            using var stream = File.OpenRead(path);
            var assembly = context.LoadFromStream(stream);
            state.Managed = new ManagedEntry(path, hash, context, assembly);
        }

        var loaded = state.Managed!;
        var type = loaded.Assembly.GetType(native.Type, throwOnError: false)
            ?? throw new PluginInstallException("找不到 native 类型：" + native.Type);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(candidate => candidate.Name == native.Method
                && !candidate.IsGenericMethodDefinition
                && SupportedSignature(candidate.GetParameters(), out _))
            .OrderBy(candidate => candidate.GetParameters().Length == 2 ? 1 : 0)
            .ToList();
        if (methods.Count == 0)
            throw new PluginInstallException("找不到 native 静态入口：" + native.Method + "（需要 (string, string) 或 (string) 同步方法）。");
        var method = methods[0];
        var args = method.GetParameters().Length == 2
            ? new object?[] { hook, input }
            : new object?[] { input };
        object? result;
        try
        {
            result = method.Invoke(null, args);
            if (result is Task task)
            {
                task.GetAwaiter().GetResult();
                result = task.GetType().GetProperty("Result")?.GetValue(task);
            }
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new PluginInstallException(ex.InnerException.Message, ex.InnerException);
        }
        catch (ArgumentException ex)
        {
            throw new PluginInstallException("native 入口签名不匹配：" + ex.Message, ex);
        }
        return Normalize(result);
    }

    private static bool SupportedSignature(ParameterInfo[] parameters, out bool twoArgs)
    {
        twoArgs = false;
        if (parameters.Length == 1)
            return parameters[0].ParameterType == typeof(string);
        if (parameters.Length == 2)
        {
            twoArgs = true;
            return parameters[0].ParameterType == typeof(string) && parameters[1].ParameterType == typeof(string);
        }
        return false;
    }

    private static object? InvokeUnmanaged(PluginRuntimeState state, string root, PluginNativeContribution native, string input)
    {
        var path = PluginManifestIO.ResolveFile(root, native.Library);
        if (!File.Exists(path)) throw new PluginInstallException("native 库不存在：" + native.Library);
        var hash = HashFile(path);
        var export = native.Export ?? string.Empty;
        if (state.Unmanaged is null
            || !string.Equals(state.Unmanaged.Path, path, StringComparison.OrdinalIgnoreCase)
            || state.Unmanaged.Hash != hash
            || !string.Equals(state.Unmanaged.Export, export, StringComparison.Ordinal))
        {
            if (state.Unmanaged is not null)
            {
                NativeLibrary.Free(state.Unmanaged.Handle);
                state.Unmanaged = null;
            }
            if (!NativeLibrary.TryLoad(path, out var handle))
                throw new PluginInstallException("无法加载 native 库：" + path);
            if (string.IsNullOrWhiteSpace(export)
                || !NativeLibrary.TryGetExport(handle, export, out var address))
            {
                NativeLibrary.Free(handle);
                throw new PluginInstallException("找不到 native 导出函数：" + export);
            }
            state.Unmanaged = new UnmanagedEntry(path, hash, export, handle, Marshal.GetDelegateForFunctionPointer<NativeInvoke>(address));
        }

        // The unmanaged ABI intentionally receives only the payload JSON. The hook is
        // available to managed entry points; unmanaged callers route work inside the payload.
        var utf8 = Marshal.StringToCoTaskMemUTF8(input);
        try
        {
            var pointer = state.Unmanaged!.Invoke(utf8);
            return Normalize(pointer == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(pointer));
        }
        finally
        {
            Marshal.FreeCoTaskMem(utf8);
        }
    }

    /// <summary>
    /// Releases a plugin's loaded native resources before its directory is moved or
    /// deleted. Waits for any active invocation of that plugin to finish.
    /// </summary>
    public static void ReleaseForRoot(string root)
    {
        var key = Path.GetFullPath(root);
        lock (StatesGate)
        {
            if (!States.TryRemove(key, out var state)) return;
            lock (state.Gate)
            {
                if (state.Managed is not null)
                {
                    state.Managed.Context.Unload();
                    state.Managed = null;
                }
                if (state.Unmanaged is not null)
                {
                    NativeLibrary.Free(state.Unmanaged.Handle);
                    state.Unmanaged = null;
                }
            }
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static object? Normalize(object? result)
    {
        if (result is null) return null;
        if (result is not string text) return result;
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return text;
        }
    }
}
