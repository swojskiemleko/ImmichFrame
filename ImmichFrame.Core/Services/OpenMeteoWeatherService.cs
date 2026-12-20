using System.Globalization;
using System.Text.Json;
using ImmichFrame.Core.Helpers;
using ImmichFrame.Core.Interfaces;
using ImmichFrame.Core.Models;

/// <summary>
/// Weather from Open-Meteo (free, no API key). Used when no OpenWeatherMap key is set,
/// so the family frame shows the temperature with only WeatherLatLong configured.
/// </summary>
public class OpenMeteoWeatherService : IWeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly IGeneralSettings _settings;
    private readonly IApiCache _cache = new ApiCache(TimeSpan.FromMinutes(10));

    public OpenMeteoWeatherService(IGeneralSettings settings)
    {
        _settings = settings;
    }

    public async Task<IWeather?> GetWeather()
    {
        var latLong = _settings.WeatherLatLong;
        if (string.IsNullOrWhiteSpace(latLong) || !latLong.Contains(',')) return null;
        var parts = latLong.Split(',');
        if (!double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            return null;
        return await _cache.GetOrAddAsync("open-meteo", () => GetWeather(lat, lon));
    }

    public async Task<IWeather?> GetWeather(double latitude, double longitude)
    {
        var imperial = string.Equals(_settings.UnitSystem, "imperial", StringComparison.OrdinalIgnoreCase);
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={latitude}&longitude={longitude}&current=temperature_2m,weather_code&timezone=auto{(imperial ? "&temperature_unit=fahrenheit" : "")}");
        try
        {
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
            var current = doc.RootElement.GetProperty("current");
            var code = current.GetProperty("weather_code").GetInt32();
            return new Weather
            {
                Location = "",
                Temperature = current.GetProperty("temperature_2m").GetDouble(),
                Unit = imperial ? "imperial" : "metric",
                TemperatureUnit = imperial ? "°F" : "°C",
                Description = Describe(code),
                IconId = code.ToString(CultureInfo.InvariantCulture)
            };
        }
        catch
        {
            return null;
        }
    }

    // WMO weather codes, in Polish (the family frame is Polish).
    private static string Describe(int code) => code switch
    {
        0 => "Bezchmurnie",
        1 or 2 => "Częściowe zachmurzenie",
        3 => "Pochmurno",
        45 or 48 => "Mgła",
        51 or 53 or 55 or 56 or 57 => "Mżawka",
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => "Deszcz",
        71 or 73 or 75 or 77 or 85 or 86 => "Śnieg",
        95 or 96 or 99 => "Burza",
        _ => ""
    };
}

/// <summary>Uses OpenWeatherMap when a key is configured, otherwise Open-Meteo.</summary>
public class FamilyWeatherService : IWeatherService
{
    private readonly IGeneralSettings _settings;
    private readonly OpenWeatherMapService _owm;
    private readonly OpenMeteoWeatherService _meteo;

    public FamilyWeatherService(IGeneralSettings settings)
    {
        _settings = settings;
        _owm = new OpenWeatherMapService(settings);
        _meteo = new OpenMeteoWeatherService(settings);
    }

    private IWeatherService Pick() => string.IsNullOrWhiteSpace(_settings.WeatherApiKey) ? _meteo : _owm;

    public Task<IWeather?> GetWeather() => Pick().GetWeather();

    public Task<IWeather?> GetWeather(double latitude, double longitude) => Pick().GetWeather(latitude, longitude);
}
