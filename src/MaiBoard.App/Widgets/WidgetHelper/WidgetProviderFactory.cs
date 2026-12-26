// Adapted from Microsoft WindowsAppSDK-Samples (MIT License):
// Samples/Widgets/cs-console-packaged/WidgetHelper/WidgetProviderFactory.cs

using Microsoft.Windows.Widgets.Providers;
using System.Runtime.InteropServices;
using WinRT;

namespace WidgetHelper
{
namespace Com
{
    internal static class Guids
    {
        public const string IClassFactory = "00000001-0000-0000-C000-000000000046";
        public const string IUnknown = "00000000-0000-0000-C000-000000000046";
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid(Guids.IClassFactory)]
    internal interface IClassFactory
    {
        [PreserveSig]
        int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject);

        [PreserveSig]
        int LockServer(bool fLock);
    }

    internal static class ClassObject
    {
        [DllImport("ole32.dll")]
        private static extern int CoRegisterClassObject(
            [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
            [MarshalAs(UnmanagedType.IUnknown)] object pUnk,
            uint dwClsContext,
            uint flags,
            out uint lpdwRegister);

        [DllImport("ole32.dll")]
        private static extern int CoRevokeClassObject(uint dwRegister);

        public static void Register(Guid clsid, object punk, out uint cookie)
        {
            var result = CoRegisterClassObject(clsid, punk, 0x4, 0x1, out cookie);
            if (result != 0)
            {
                Marshal.ThrowExceptionForHR(result);
            }
        }

        public static int Revoke(uint cookie) => CoRevokeClassObject(cookie);
    }
}

internal sealed class WidgetProviderFactory<T> : Com.IClassFactory
    where T : IWidgetProvider, new()
{
    private const int ClassENoAggregation = unchecked((int)0x80040110);
    private const int ENoInterface = unchecked((int)0x80004002);

    public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
    {
        ppvObject = IntPtr.Zero;
        if (pUnkOuter != IntPtr.Zero)
        {
            return ClassENoAggregation;
        }

        IntPtr provider = IntPtr.Zero;
        try
        {
            provider = MarshalInspectable<IWidgetProvider>.FromManaged(new T());
            var hr = Marshal.QueryInterface(provider, in riid, out ppvObject);
            if (hr != 0)
            {
                ppvObject = IntPtr.Zero;
            }

            return hr;
        }
        catch (Exception ex)
        {
            return Marshal.GetHRForException(ex);
        }
        finally
        {
            if (provider != IntPtr.Zero)
            {
                Marshal.Release(provider);
            }
        }
    }

    int Com.IClassFactory.LockServer(bool fLock) => 0;
}
}
