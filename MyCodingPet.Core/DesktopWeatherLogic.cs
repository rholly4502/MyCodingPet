using System;
using System.Globalization;

namespace MyCodingPet.Services
{
    public enum DesktopWeatherMode
    {
        Off = 0,
        AutoAmbience = 1,
        Rain = 2,
        Snow = 3,
        Sakura = 4,
        Autumn = 5,
        LiveCity = 6,
    }

    public enum ActiveWeatherVisual
    {
        None = 0,
        Clear = 1,
        Rain = 2,
        Storm = 3,
        Snow = 4,
        Sakura = 5,
        Autumn = 6,
        Windy = 7,
    }

    public readonly struct WeatherCityPreset
    {
        public WeatherCityPreset(string id, string displayName, double latitude, double longitude)
        {
            Id = id;
            DisplayName = displayName;
            Latitude = latitude;
            Longitude = longitude;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public double Latitude { get; }
        public double Longitude { get; }
    }

    public readonly struct LiveWeatherReading
    {
        public LiveWeatherReading(int weatherCode, double temperatureC, double windSpeedKmh, ActiveWeatherVisual visual, string summary)
        {
            WeatherCode = weatherCode;
            TemperatureC = temperatureC;
            WindSpeedKmh = windSpeedKmh;
            Visual = visual;
            Summary = summary ?? string.Empty;
        }

        public int WeatherCode { get; }
        public double TemperatureC { get; }
        public double WindSpeedKmh { get; }
        public ActiveWeatherVisual Visual { get; }
        public string Summary { get; }
    }

    /// <summary>
    /// Pure weather configuration, curated city presets (no auto-location/GPS),
    /// Open-Meteo response parser, wind drift physics, and adaptive FPS throttling math.
    /// </summary>
    public static class DesktopWeatherLogic
    {
        public static readonly WeatherCityPreset[] CuratedCities =
        {
            new WeatherCityPreset("jakarta", "Jakarta, ID", -6.2088, 106.8456),
            new WeatherCityPreset("bandung", "Bandung, ID", -6.9175, 107.6191),
            new WeatherCityPreset("surabaya", "Surabaya, ID", -7.2575, 112.7521),
            new WeatherCityPreset("yogyakarta", "Yogyakarta, ID", -7.7956, 110.3695),
            new WeatherCityPreset("bali", "Denpasar / Bali, ID", -8.6705, 115.2126),
            new WeatherCityPreset("medan", "Medan, ID", 3.5952, 98.6722),
            new WeatherCityPreset("makassar", "Makassar, ID", -5.1477, 119.4327),
            new WeatherCityPreset("semarang", "Semarang, ID", -6.9667, 110.4167),
            new WeatherCityPreset("singapore", "Singapura", 1.3521, 103.8198),
            new WeatherCityPreset("tokyo", "Tokyo, JP", 35.6762, 139.6503),
            new WeatherCityPreset("seoul", "Seoul, KR", 37.5665, 126.9780),
            new WeatherCityPreset("london", "London, UK", 51.5072, -0.1276),
        };

        public static WeatherCityPreset GetCityById(string? id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                var trimmed = id!.Trim();
                for (var i = 0; i < CuratedCities.Length; i++)
                {
                    if (string.Equals(CuratedCities[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return CuratedCities[i];
                    }
                }
            }
            return CuratedCities[0]; // Jakarta default
        }

        public static string NextCityId(string? currentId)
        {
            var cur = GetCityById(currentId);
            for (var i = 0; i < CuratedCities.Length; i++)
            {
                if (string.Equals(CuratedCities[i].Id, cur.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return CuratedCities[(i + 1) % CuratedCities.Length].Id;
                }
            }
            return CuratedCities[0].Id;
        }

        public static DesktopWeatherMode NextWeatherMode(DesktopWeatherMode current)
        {
            var next = ((int)current + 1) % 7;
            return (DesktopWeatherMode)next;
        }

        public static string ModeEmoji(DesktopWeatherMode mode) => mode switch
        {
            DesktopWeatherMode.Off => "🌤",
            DesktopWeatherMode.AutoAmbience => "🎵",
            DesktopWeatherMode.Rain => "🌧",
            DesktopWeatherMode.Snow => "❄️",
            DesktopWeatherMode.Sakura => "🌸",
            DesktopWeatherMode.Autumn => "🍃",
            DesktopWeatherMode.LiveCity => "🌍",
            _ => "🌤",
        };

        public static string ModeShortLabel(DesktopWeatherMode mode) => mode switch
        {
            DesktopWeatherMode.Off => "OFF",
            DesktopWeatherMode.AutoAmbience => "Ambience",
            DesktopWeatherMode.Rain => "Hujan",
            DesktopWeatherMode.Snow => "Salju",
            DesktopWeatherMode.Sakura => "Sakura",
            DesktopWeatherMode.Autumn => "Gugur",
            DesktopWeatherMode.LiveCity => "Kota",
            _ => "OFF",
        };

        public static ActiveWeatherVisual MapWmoCodeToVisual(int wmoCode, double windSpeedKmh)
        {
            if (wmoCode >= 95) return ActiveWeatherVisual.Storm;
            if ((wmoCode >= 71 && wmoCode <= 77) || wmoCode == 85 || wmoCode == 86) return ActiveWeatherVisual.Snow;
            if ((wmoCode >= 51 && wmoCode <= 67) || (wmoCode >= 80 && wmoCode <= 82)) return ActiveWeatherVisual.Rain;
            if (windSpeedKmh >= 26.0) return ActiveWeatherVisual.Windy;
            return ActiveWeatherVisual.Clear;
        }

        public static string VisualSummaryLabel(ActiveWeatherVisual visual, double? tempC = null)
        {
            var baseLabel = visual switch
            {
                ActiveWeatherVisual.Storm => "⛈️ Badai/Hujan Deras",
                ActiveWeatherVisual.Rain => "🌧 Hujan",
                ActiveWeatherVisual.Snow => "❄️ Salju",
                ActiveWeatherVisual.Sakura => "🌸 Sakura",
                ActiveWeatherVisual.Autumn => "🍃 Musim Gugur",
                ActiveWeatherVisual.Windy => "🌬 Berangin",
                ActiveWeatherVisual.Clear => "☀️ Cerah",
                _ => "OFF",
            };
            return tempC.HasValue
                ? string.Format(CultureInfo.InvariantCulture, "{0} ({1:0.#}°C)", baseLabel, tempC.Value)
                : baseLabel;
        }

        /// <summary>
        /// Parses Open-Meteo current weather JSON payload:
        /// {"current":{"temperature_2m":29.4,"weather_code":61,"wind_speed_10m":12.6}}
        /// </summary>
        public static LiveWeatherReading? ParseOpenMeteoCurrentJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            var currentIdx = json!.IndexOf("\"current\"", StringComparison.Ordinal);
            var slice = currentIdx >= 0 ? json.Substring(currentIdx) : json;

            if (!TryExtractJsonNumber(slice, "\"weather_code\"", out var wmoRaw))
            {
                return null;
            }

            TryExtractJsonNumber(slice, "\"temperature_2m\"", out var tempC);
            TryExtractJsonNumber(slice, "\"wind_speed_10m\"", out var windKmh);

            var wmo = (int)Math.Round(wmoRaw);
            var visual = MapWmoCodeToVisual(wmo, windKmh);
            var summary = VisualSummaryLabel(visual, tempC);
            return new LiveWeatherReading(wmo, tempC, windKmh, visual, summary);
        }

        /// <summary>
        /// Computes gentle lateral wind velocity (px/sec) for gliding pets and weather particles.
        /// </summary>
        public static double ComputeWindDriftPxPerSec(ActiveWeatherVisual visual, double windSpeedKmh, double nowSec)
        {
            var baseDrift = visual switch
            {
                ActiveWeatherVisual.Storm => -42.0,
                ActiveWeatherVisual.Rain => -20.0,
                ActiveWeatherVisual.Windy => -32.0,
                ActiveWeatherVisual.Sakura => 18.0,
                ActiveWeatherVisual.Autumn => 24.0,
                ActiveWeatherVisual.Snow => 10.0,
                _ => 0.0,
            };

            if (Math.Abs(baseDrift) < 0.01 && windSpeedKmh < 12.0)
            {
                return 0.0;
            }

            if (Math.Abs(baseDrift) < 0.01)
            {
                baseDrift = -Math.Min(35.0, (windSpeedKmh - 10.0) * 1.1);
            }

            var gust = 0.72 + 0.28 * Math.Sin(nowSec * 0.65);
            return baseDrift * gust;
        }

        /// <summary>
        /// Computes adaptive frame interval (seconds) to cap unnecessary 120Hz/144Hz/240Hz rendering
        /// and reduce CPU/GPU usage when sleeping, in quiet focus, low power, or running on battery.
        /// </summary>
        public static double ComputeAdaptiveFrameIntervalSeconds(
            bool allSleeping,
            bool hasActiveParticles,
            bool reducedMotion,
            bool lowPowerMode,
            bool isQuietOrCalm,
            bool onBattery)
        {
            if (allSleeping && !hasActiveParticles)
            {
                return 0.14; // ~7 FPS gentle breathing while sleeping
            }

            if (reducedMotion)
            {
                return 0.06; // ~16 FPS
            }

            if (lowPowerMode)
            {
                return 0.04; // 25 FPS
            }

            if (onBattery || isQuietOrCalm)
            {
                return 1.0 / 30.0; // 30 FPS smooth battery-friendly / quiet focus
            }

            return 1.0 / 60.0; // 60 FPS cap (eliminates wasteful 144Hz/240Hz ticks)
        }

        private static bool TryExtractJsonNumber(string text, string keyToken, out double value)
        {
            value = 0.0;
            var idx = text.IndexOf(keyToken, StringComparison.Ordinal);
            if (idx < 0) return false;
            var colon = text.IndexOf(':', idx + keyToken.Length);
            if (colon < 0) return false;

            var pos = colon + 1;
            while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
            var start = pos;
            while (pos < text.Length && (char.IsDigit(text[pos]) || text[pos] == '.' || text[pos] == '-' || text[pos] == '+' || text[pos] == 'e' || text[pos] == 'E'))
            {
                pos++;
            }

            if (pos <= start) return false;
            return double.TryParse(
                text.Substring(start, pos - start),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }
    }
}
