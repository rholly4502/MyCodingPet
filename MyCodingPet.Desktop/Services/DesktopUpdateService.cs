using System;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// On-demand GitHub Releases update checker for MyCodingPet Desktop.
    /// Compares current assembly version against latest release tag without downloading/executing binaries automatically.
    /// </summary>
    internal static class DesktopUpdateService
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/rholly4502/MyCodingPet/releases/latest";

        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"MyCodingPet-Desktop/{CurrentVersion}");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        public static string CurrentVersion
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v != null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "4.0.0";
            }
        }

        public static async Task<(bool Ok, ReleaseUpdateInfo? Info, string Message)> CheckForUpdateAsync(CancellationToken ct = default)
        {
            try
            {
                using var res = await Http.GetAsync(LatestReleaseApiUrl, ct).ConfigureAwait(false);
                if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    return (true, null, $"Kamu memakai v{CurrentVersion} (belum ada GitHub Release publik yang diterbitkan).");
                }

                if (!res.IsSuccessStatusCode)
                {
                    return (false, null, $"Gagal cek update (HTTP {(int)res.StatusCode}).");
                }

                var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var parsed = RoomWeatherAndUpdateLogic.ParseGitHubLatestReleaseJson(json, CurrentVersion);
                if (!parsed.HasValue)
                {
                    return (false, null, "Format respons GitHub Releases tidak dikenali.");
                }

                var info = parsed.Value;
                var msg = info.IsNewer
                    ? $"🎉 Update baru tersedia: {info.TagName} (saat ini v{CurrentVersion})! Klik untuk buka halaman rilis."
                    : $"✅ Sudah versi terbaru (v{CurrentVersion} / rilis terbaru {info.TagName}).";
                return (true, info, msg);
            }
            catch (TaskCanceledException)
            {
                return (false, null, "Cek update timeout — coba lagi nanti.");
            }
            catch (Exception ex)
            {
                return (false, null, $"Gagal cek update: {ex.Message}");
            }
        }

        public static void OpenReleasePage(string? url)
        {
            var target = string.IsNullOrWhiteSpace(url)
                ? "https://github.com/rholly4502/MyCodingPet/releases"
                : url!.Trim();

            if (!target.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch
            {
                // Ignore browser launch errors
            }
        }
    }
}
