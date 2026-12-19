using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Manages per-user Windows Startup registration under HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
    /// Requires no administrator privileges and launches MyCodingPet Desktop quietly in the system tray (--tray).
    /// </summary>
    internal static class StartupService
    {
        private const string RunRegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppValueName = "MyCodingPetDesktop";

        public static bool IsEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: false);
                return key?.GetValue(AppValueName) is string value && !string.IsNullOrWhiteSpace(value);
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunRegistryKeyPath, writable: true);
                if (key == null)
                {
                    return false;
                }

                if (enabled)
                {
                    var exePath = ResolveExecutablePath();
                    if (string.IsNullOrWhiteSpace(exePath))
                    {
                        return false;
                    }

                    key.SetValue(AppValueName, $"\"{exePath}\" --tray", RegistryValueKind.String);
                    return true;
                }

                key.DeleteValue(AppValueName, throwOnMissingValue: false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string? ResolveExecutablePath()
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }

            try
            {
                return Process.GetCurrentProcess().MainModule?.FileName;
            }
            catch
            {
                return null;
            }
        }
    }
}
