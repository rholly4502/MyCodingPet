using System;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    internal readonly struct DesktopWeatherSnapshot
    {
        public DesktopWeatherSnapshot(
            DesktopWeatherMode mode,
            ActiveWeatherVisual visual,
            double windSpeedKmh,
            double? temperatureC,
            string cityDisplayName,
            string statusLabel)
        {
            Mode = mode;
            Visual = visual;
            WindSpeedKmh = windSpeedKmh;
            TemperatureC = temperatureC;
            CityDisplayName = cityDisplayName ?? string.Empty;
            StatusLabel = statusLabel ?? string.Empty;
        }

        public DesktopWeatherMode Mode { get; }
        public ActiveWeatherVisual Visual { get; }
        public double WindSpeedKmh { get; }
        public double? TemperatureC { get; }
        public string CityDisplayName { get; }
        public string StatusLabel { get; }
    }

    /// <summary>
    /// Opt-in Desktop Weather provider.
    /// - Default mode is OFF (zero network traffic, zero weather particles).
    /// - Offline modes (AutoAmbience, Rain, Snow, Sakura, Autumn) never touch the network.
    /// - LiveCity mode fetches Open-Meteo using only the user's explicitly selected city preset
    ///   (NO GPS / NO IP geolocation) and caches results for 30 minutes.
    /// </summary>
    internal static class DesktopWeatherService
    {
        private const double LiveCacheSeconds = 1800.0; // 30 minutes

        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8),
        };

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly object Sync = new object();

        private static int _fetchInFlight;
        private static string _cachedCityId = string.Empty;
        private static double _lastFetchSec = -9999.0;
        private static LiveWeatherReading? _cachedReading;

        public static event EventHandler? WeatherUpdated;

        static DesktopWeatherService()
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("MyCodingPet-Desktop/4.0");
        }

        public static DesktopWeatherSnapshot GetCurrentSnapshot()
        {
            var state = DesktopPetStore.State;
            var mode = Enum.IsDefined(typeof(DesktopWeatherMode), state.DesktopWeatherMode)
                ? (DesktopWeatherMode)state.DesktopWeatherMode
                : DesktopWeatherMode.Off;
            var city = DesktopWeatherLogic.GetCityById(state.DesktopWeatherCityId);

            switch (mode)
            {
                case DesktopWeatherMode.Off:
                    return new DesktopWeatherSnapshot(mode, ActiveWeatherVisual.None, 0.0, null, city.DisplayName, "Cuaca: OFF");

                case DesktopWeatherMode.AutoAmbience:
                    {
                        var amb = FocusAmbienceService.Mode;
                        var visual = amb == FocusAmbienceMode.SoftRain
                            ? ActiveWeatherVisual.Rain
                            : amb == FocusAmbienceMode.BrownNoise
                                ? ActiveWeatherVisual.Windy
                                : ActiveWeatherVisual.None;
                        var label = visual == ActiveWeatherVisual.None
                            ? "Cuaca: Ikut Ambience (diam)"
                            : $"Cuaca: {DesktopWeatherLogic.VisualSummaryLabel(visual)} (Ambience)";
                        return new DesktopWeatherSnapshot(mode, visual, visual == ActiveWeatherVisual.Windy ? 26.0 : 0.0, null, city.DisplayName, label);
                    }

                case DesktopWeatherMode.Rain:
                    return new DesktopWeatherSnapshot(mode, ActiveWeatherVisual.Rain, 18.0, null, city.DisplayName, "🌧 Hujan (Preset)");

                case DesktopWeatherMode.Snow:
                    return new DesktopWeatherSnapshot(mode, ActiveWeatherVisual.Snow, 8.0, null, city.DisplayName, "❄️ Salju (Preset)");

                case DesktopWeatherMode.Sakura:
                    return new DesktopWeatherSnapshot(mode, ActiveWeatherVisual.Sakura, 14.0, null, city.DisplayName, "🌸 Sakura (Preset)");

                case DesktopWeatherMode.Autumn:
                    return new DesktopWeatherSnapshot(mode, ActiveWeatherVisual.Autumn, 18.0, null, city.DisplayName, "🍃 Daun Gugur (Preset)");

                case DesktopWeatherMode.LiveCity:
                    {
                        LiveWeatherReading? reading;
                        bool needsFetch;
                        var nowSec = Clock.Elapsed.TotalSeconds;
                        lock (Sync)
                        {
                            var sameCity = string.Equals(_cachedCityId, city.Id, StringComparison.OrdinalIgnoreCase);
                            reading = sameCity ? _cachedReading : null;
                            needsFetch = !sameCity || (nowSec - _lastFetchSec) >= LiveCacheSeconds;
                        }

                        if (needsFetch)
                        {
                            TriggerLiveCityFetch(city);
                        }

                        if (reading.HasValue)
                        {
                            var r = reading.Value;
                            return new DesktopWeatherSnapshot(
                                mode,
                                r.Visual,
                                r.WindSpeedKmh,
                                r.TemperatureC,
                                city.DisplayName,
                                $"🌍 {city.DisplayName}: {r.Summary}");
                        }

                        return new DesktopWeatherSnapshot(
                            mode,
                            ActiveWeatherVisual.Clear,
                            0.0,
                            null,
                            city.DisplayName,
                            $"🌍 {city.DisplayName}: Memuat...");
                    }

                default:
                    return new DesktopWeatherSnapshot(DesktopWeatherMode.Off, ActiveWeatherVisual.None, 0.0, null, city.DisplayName, "Cuaca: OFF");
            }
        }

        public static void ForceRefreshLiveCity()
        {
            var state = DesktopPetStore.State;
            if ((DesktopWeatherMode)state.DesktopWeatherMode != DesktopWeatherMode.LiveCity)
            {
                return;
            }

            var city = DesktopWeatherLogic.GetCityById(state.DesktopWeatherCityId);
            lock (Sync)
            {
                _lastFetchSec = -9999.0;
            }
            TriggerLiveCityFetch(city);
        }

        private static void TriggerLiveCityFetch(WeatherCityPreset city)
        {
            if (Interlocked.CompareExchange(ref _fetchInFlight, 1, 0) != 0)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    var lat = city.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
                    var lon = city.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
                    var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code,wind_speed_10m";

                    using var resp = await Http.GetAsync(url).ConfigureAwait(false);
                    if (resp.IsSuccessStatusCode)
                    {
                        var json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var parsed = DesktopWeatherLogic.ParseOpenMeteoCurrentJson(json);
                        if (parsed.HasValue)
                        {
                            lock (Sync)
                            {
                                _cachedCityId = city.Id;
                                _cachedReading = parsed.Value;
                                _lastFetchSec = Clock.Elapsed.TotalSeconds;
                            }
                            WeatherUpdated?.Invoke(null, EventArgs.Empty);
                            return;
                        }
                    }

                    // Back off for 5 minutes on network/HTTP failure so we never spam retries
                    lock (Sync)
                    {
                        _cachedCityId = city.Id;
                        _lastFetchSec = Clock.Elapsed.TotalSeconds - LiveCacheSeconds + 300.0;
                    }
                }
                catch
                {
                    lock (Sync)
                    {
                        _cachedCityId = city.Id;
                        _lastFetchSec = Clock.Elapsed.TotalSeconds - LiveCacheSeconds + 300.0;
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _fetchInFlight, 0);
                }
            });
        }
    }
}
