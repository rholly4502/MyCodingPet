using System;
using System.Runtime.InteropServices;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Privacy-safe OS activity checks using Win32 APIs (no keyboard/mouse content captured):
    /// - Fullscreen / presentation / D3D game detection via SHQueryUserNotificationState
    /// - Idle duration detection via GetLastInputInfo
    /// </summary>
    internal static class SystemActivityService
    {
        private enum QueryUserNotificationState
        {
            NotPresent = 1,
            Busy = 2,
            RunningD3DFullScreen = 3,
            PresentationMode = 4,
            AcceptsNotifications = 5,
            QuietTime = 6,
            App = 7,
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out QueryUserNotificationState state);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LastInputInfo plii);

        public static bool IsFullscreenOrPresentationActive()
        {
            try
            {
                if (SHQueryUserNotificationState(out var state) != 0)
                {
                    return false;
                }

                return state == QueryUserNotificationState.Busy ||
                       state == QueryUserNotificationState.RunningD3DFullScreen ||
                       state == QueryUserNotificationState.PresentationMode;
            }
            catch
            {
                return false;
            }
        }

        public static TimeSpan GetSystemIdleDuration()
        {
            try
            {
                var info = new LastInputInfo
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(LastInputInfo)),
                };
                if (!GetLastInputInfo(ref info))
                {
                    return TimeSpan.Zero;
                }

                var nowTicks = unchecked((uint)Environment.TickCount);
                var elapsedMs = unchecked(nowTicks - info.dwTime);
                return TimeSpan.FromMilliseconds(elapsedMs);
            }
            catch
            {
                return TimeSpan.Zero;
            }
        }
    }
}
