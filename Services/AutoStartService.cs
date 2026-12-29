using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AntigravityUsageTracker.Services;

public static class AutoStartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "AntigravityUsageTracker";
    private const string ShortcutFileName = "AntigravityUsageTracker.lnk";

    public static string DefaultStartupDir =>
        Environment.GetFolderPath(Environment.SpecialFolder.Startup);

    public static string ShortcutPath(string? startupDir = null) =>
        Path.Combine(string.IsNullOrWhiteSpace(startupDir) ? DefaultStartupDir : startupDir, ShortcutFileName);

    public static bool IsEnabled() => IsEnabled(startupDir: null, checkRegistry: true);

    public static bool IsEnabled(string? startupDir, bool checkRegistry = true)
    {
        if (checkRegistry)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                if (key?.GetValue(ValueName) is string) return true;
            }
            catch (Exception ex) { ErrorLog.Write("AutoStart.IsEnabled", ex); }
        }

        try { return File.Exists(ShortcutPath(startupDir)); }
        catch (Exception ex) { ErrorLog.Write("AutoStart.IsEnabled.Shortcut", ex); return false; }
    }

    public static bool SetEnabled(bool enabled, string? exePath = null) =>
        SetEnabled(enabled, exePath, startupDir: null, useRegistry: true);

    /// <summary>
    /// Enables or disables auto-start via HKCU\...\Run, falling back to a Startup folder shortcut if registry access fails.
    /// </summary>
    public static bool SetEnabled(bool enabled, string? exePath, string? startupDir, bool useRegistry = true)
    {
        if (enabled)
        {
            exePath ??= Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath)) return false;

            if (useRegistry && TrySetRegistry(exePath))
            {
                TryDeleteShortcut(startupDir);
                return true;
            }

            return TryCreateShortcut(exePath, startupDir);
        }

        bool regOk = !useRegistry || TryDeleteRegistry();
        bool lnkOk = TryDeleteShortcut(startupDir);
        return regOk && lnkOk;
    }

    private static bool TrySetRegistry(string exePath)
    {
        try
        {
            if (!Path.IsPathRooted(exePath) || exePath.Contains('"')) return false;
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            key.SetValue(ValueName, "\"" + exePath + "\"");
            return true;
        }
        catch (Exception ex)
        {
            ErrorLog.Write("AutoStart.SetEnabled.Registry", ex);
            return false;
        }
    }

    private static bool TryDeleteRegistry()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex)
        {
            ErrorLog.Write("AutoStart.DeleteRegistry", ex);
            return false;
        }
    }

    private static bool TryCreateShortcut(string exePath, string? startupDir)
    {
        object? shell = null;
        object? shortcut = null;
        try
        {
            string lnk = ShortcutPath(startupDir);
            string? dir = Path.GetDirectoryName(lnk);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return false;
            shell = Activator.CreateInstance(shellType);
            if (shell == null) return false;

            shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [lnk]);
            if (shortcut == null) return false;

            var scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, [exePath]);
            string? workDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(workDir))
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, [workDir]);
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            return File.Exists(lnk);
        }
        catch (Exception ex)
        {
            ErrorLog.Write("AutoStart.CreateShortcut", ex);
            return false;
        }
        finally
        {
            if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
            if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
    }

    private static bool TryDeleteShortcut(string? startupDir)
    {
        try
        {
            string lnk = ShortcutPath(startupDir);
            if (File.Exists(lnk)) File.Delete(lnk);
            return true;
        }
        catch (Exception ex)
        {
            ErrorLog.Write("AutoStart.DeleteShortcut", ex);
            return false;
        }
    }
}
