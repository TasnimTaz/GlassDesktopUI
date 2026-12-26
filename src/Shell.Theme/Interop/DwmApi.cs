using System.Runtime.InteropServices;

namespace Shell.Theme.Interop;

internal static class DwmApi
{
    [DllImport("dwmapi.dll", PreserveSig = true)]
    internal static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int value,
        int valueSize);
}
