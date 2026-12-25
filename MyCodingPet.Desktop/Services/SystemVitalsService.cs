using System;
using System.Runtime.InteropServices;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Ultra-lightweight offline Win32 CPU/RAM sampler (zero NuGet, zero background threads).
    /// Only sampled every ~5 seconds when the user opts in via DesktopSystemVitalsEnabled.
    /// </summary>
    internal static class SystemVitalsService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint Low;
            public uint High;
            public ulong ToUInt64() => ((ulong)High << 32) | Low;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        private static bool _hasBaseline;
        private static ulong _prevIdle;
        private static ulong _prevKernel;
        private static ulong _prevUser;

        public static double LastCpuPercent { get; private set; }
        public static double LastRamPercent { get; private set; }

        public static void ResetBaseline()
        {
            _hasBaseline = false;
            _prevIdle = 0UL;
            _prevKernel = 0UL;
            _prevUser = 0UL;
            LastCpuPercent = 0.0;
            LastRamPercent = 0.0;
        }

        public static (double CpuPercent, double RamPercent) Sample()
        {
            try
            {
                if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
                {
                    var idle = idleFt.ToUInt64();
                    var kernel = kernelFt.ToUInt64();
                    var user = userFt.ToUInt64();

                    if (_hasBaseline)
                    {
                        var dIdle = idle >= _prevIdle ? idle - _prevIdle : 0UL;
                        var dKernel = kernel >= _prevKernel ? kernel - _prevKernel : 0UL;
                        var dUser = user >= _prevUser ? user - _prevUser : 0UL;
                        var total = dKernel + dUser;
                        if (total > 0UL)
                        {
                            var busy = total > dIdle ? total - dIdle : 0UL;
                            LastCpuPercent = Math.Max(0.0, Math.Min(100.0, busy * 100.0 / total));
                        }
                    }

                    _prevIdle = idle;
                    _prevKernel = kernel;
                    _prevUser = user;
                    _hasBaseline = true;
                }

                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
                if (GlobalMemoryStatusEx(ref mem))
                {
                    LastRamPercent = Math.Max(0.0, Math.Min(100.0, mem.dwMemoryLoad));
                }
            }
            catch
            {
                // Ignore restricted Win32 API environments.
            }

            return (LastCpuPercent, LastRamPercent);
        }
    }
}
