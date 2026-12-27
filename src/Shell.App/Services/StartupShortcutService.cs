using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Shell.App.Services;

/// <summary>
/// Manages a user Startup folder shortcut (.lnk) without writing to the registry.
/// </summary>
public sealed class StartupShortcutService
{
    private const string ShortcutFileName = "GlassDesktopUI.lnk";

    public StartupShortcutService(string? startupDirectory = null, string? targetExecutablePath = null)
    {
        StartupDirectory = startupDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        TargetExecutablePath = targetExecutablePath ?? Environment.ProcessPath ?? string.Empty;
    }

    public string StartupDirectory { get; }
    public string TargetExecutablePath { get; }
    public string ShortcutPath => Path.Combine(StartupDirectory, ShortcutFileName);

    public bool IsEnabled() => File.Exists(ShortcutPath);

    public bool SetEnabled(bool enabled)
    {
        try
        {
            if (!enabled)
            {
                if (File.Exists(ShortcutPath))
                {
                    File.Delete(ShortcutPath);
                }

                return true;
            }

            if (string.IsNullOrWhiteSpace(TargetExecutablePath) || !File.Exists(TargetExecutablePath))
            {
                return false;
            }

            Directory.CreateDirectory(StartupDirectory);
            CreateShortcut(ShortcutPath, TargetExecutablePath);
            return File.Exists(ShortcutPath);
        }
        catch
        {
            return false;
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath)
    {
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(targetPath);
            string? workDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(workDir))
            {
                link.SetWorkingDirectory(workDir);
            }

            link.SetDescription("Glass Desktop UI");
            var persist = (IPersistFile)link;
            persist.Save(shortcutPath, fRemember: true);
        }
        finally
        {
            if (Marshal.IsComObject(link))
            {
                Marshal.ReleaseComObject(link);
            }
        }
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
