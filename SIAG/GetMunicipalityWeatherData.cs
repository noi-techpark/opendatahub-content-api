// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using DataModel;
using SIAG.Model;

namespace SIAG
{
    /// <summary>
    /// SIAG municipality weather ("Gemeindewetter"), replaces the discontinued district weather.
    /// The service offers only single municipalities and is updated twice a day
    /// </summary>
    public static class GetMunicipalityWeatherData
    {
        public const string serviceurlmunicipality =
            @"https://weather.services.siag.it/api/v2/municipality/MunicipalityBulletin/";

        private const int MaxParallelRequests = 8;

        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

        private static readonly HttpClient client = new HttpClient()
        {
            Timeout = TimeSpan.FromSeconds(20),
        };

        private static readonly ConcurrentDictionary<
            string,
            (DateTime expires, SiagMunicipalityBulletin? bulletin)
        > cache = new();

        /// <summary>
        /// Gets the bulletins of the passed municipalities, in the passed order.
        /// Municipalities unknown to SIAG are skipped. Pass only existing ISTAT codes, results are cached by code
        /// </summary>
        public static async Task<IReadOnlyCollection<SiagMunicipalityBulletin>> GetBulletinsAsync(
            IEnumerable<string> istatcodes,
            CancellationToken cancellationToken
        )
        {
            using var throttle = new SemaphoreSlim(MaxParallelRequests);

            var bulletins = await Task.WhenAll(
                istatcodes.Select(async code =>
                {
                    await throttle.WaitAsync(cancellationToken);
                    try
                    {
                        return await GetBulletinAsync(code, cancellationToken);
                    }
                    finally
                    {
                        throttle.Release();
                    }
                })
            );

            return bulletins.OfType<SiagMunicipalityBulletin>().ToList();
        }

        private static async Task<SiagMunicipalityBulletin?> GetBulletinAsync(
            string istatcode,
            CancellationToken cancellationToken
        )
        {
            if (cache.TryGetValue(istatcode, out var cached) && cached.expires > DateTime.UtcNow)
                return cached.bulletin;

            using var response = await client.GetAsync(
                serviceurlmunicipality + Uri.EscapeDataString(istatcode) + "?format=json",
                cancellationToken
            );

            SiagMunicipalityBulletin? bulletin = null;

            if (response.StatusCode != HttpStatusCode.NotFound)
            {
                response.EnsureSuccessStatusCode();
                bulletin = ParseBulletin(
                    await response.Content.ReadAsStringAsync(cancellationToken)
                );
            }

            cache[istatcode] = (DateTime.UtcNow.Add(CacheDuration), bulletin);

            return bulletin;
        }

        private static readonly TimeZoneInfo SouthTyrolTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

        //Local time in South Tyrol without offset, as the old SIAG district weather delivered it
        private static DateTime ToSouthTyrolTime(DateTime date) =>
            DateTime.SpecifyKind(
                TimeZoneInfo.ConvertTime(date, SouthTyrolTimeZone),
                DateTimeKind.Unspecified
            );

        /// <summary>
        /// Fills the district weather with the municipality weather of the main municipality of the district.
        /// Like the old SIAG district weather, the forecast starts today and contains up to 6 days (today + 5).
        /// There is no data for Freeze, Thunderstorm and Part1-4, they are set to 0
        /// </summary>
        public static WeatherDistrictLinked ParseDistrictWeather(
            string lang,
            GetWeatherData.BezirkInfo district,
            SiagMunicipalityBulletin bulletin,
            string source
        )
        {
            var desclang = new[] { "de", "it", "en" }.Contains(lang) ? lang : "en";
            var today = ToSouthTyrolTime(DateTime.UtcNow).Date;
            var municipality = bulletin.municipality;

            DateTime Day(DateTime date) => ToSouthTyrolTime(date).Date;

            var forecasts = (municipality.symbols24?.data ?? Array.Empty<DatumString>())
                .Where(x => !String.IsNullOrEmpty(x.value) && Day(x.date) >= today)
                .OrderBy(x => x.date)
                .Take(6)
                .Select(symbol =>
                {
                    var day = Day(symbol.date);
                    int? Value(IEnumerable<Datum>? data) =>
                        data?.Where(x => Day(x.date) == day).Select(x => (int?)x.value).FirstOrDefault();

                    var iconnumber = ParseWeather.GetWeatherCodeAsInteger(symbol.value);
                    var precipitation = Value(municipality.precSum24?.data) ?? 0;

                    return new BezirksForecast()
                    {
                        Date = day,
                        WeatherCode = ParseWeather.GetWeatherCodeTrimmed(symbol.value),
                        WeatherDesc = ParseWeather.GetMappedWeatherDesc(desclang, symbol.value),
                        WeatherImgUrl = String.IsNullOrEmpty(iconnumber)
                            ? null
                            : $"https://api-weather.services.siag.it/api/v2/graphics/icons/imgsource/wetter/icon_{iconnumber}.png",
                        //Old SIAG district symbol ids: a = 30, b = 31, ...
                        SymbolId = String.IsNullOrEmpty(iconnumber) ? 0 : 29 + Convert.ToInt32(iconnumber),
                        MaxTemp = Value(municipality.tempMax24?.data) ?? 0,
                        MinTemp = Value(municipality.tempMin24?.data) ?? 0,
                        RainFrom = precipitation,
                        RainTo = precipitation,
                        Freeze = 0,
                        Thunderstorm = 0,
                        Part1 = 0,
                        Part2 = 0,
                        Part3 = 0,
                        Part4 = 0,
                        Reliability = null,
                    };
                })
                .ToList();

            return new WeatherDistrictLinked()
            {
                Id = district.Id,
                DistrictName = district.Name[desclang],
                Language = lang,
                Date = ToSouthTyrolTime(bulletin.info.fileCreationDate),
                LicenseInfo = Helper.LicenseHelper.GetLicenseforWeather(source),
                BezirksForecast = forecasts,
            };
        }

        private static string? FixImageUrl(string? url) =>
            url?.Replace(
                "https://daten.buergernetz.bz.it/services/weather/",
                "https://api-weather.services.siag.it/api/v2/"
            );

        /// <summary>
        /// Converts the bulletin to the WeatherForecast format, Id is the ISTAT code
        /// </summary>
        public static WeatherForecast ParseMunicipalityWeather(
            string lang,
            SiagMunicipalityBulletin bulletin
        )
        {
            var forecast = ParseWeather.ParseWeatherForecastFromJsonFile(
                lang,
                bulletin.municipality,
                bulletin.info
            );

            //The parser sets the outdated buergernetz image url
            foreach (var daily in forecast.ForeCastDaily ?? new List<Forecast24Hours>())
                daily.WeatherImgUrl = FixImageUrl(daily.WeatherImgUrl);
            foreach (var threehours in forecast.Forecast3HoursInterval ?? new List<Forecast3Hours>())
                threehours.WeatherImgUrl = FixImageUrl(threehours.WeatherImgUrl);

            return new WeatherForecast()
            {
                Id = forecast.MunicipalityIstatCode,
                Date = forecast.Date,
                FirstImport = forecast.FirstImport,
                LastChange = forecast.LastChange,
                Language = forecast.Language,
                LicenseInfo = forecast.LicenseInfo,
                Shortname = forecast.Shortname,
                MunicipalityIstatCode = forecast.MunicipalityIstatCode,
                MunicipalityName = forecast.MunicipalityName,
                ForeCastDaily = forecast.ForeCastDaily,
                Forecast3HoursInterval = forecast.Forecast3HoursInterval,
            };
        }

        public static SiagMunicipalityBulletin? ParseBulletin(string json)
        {
            var bulletin = JObject.Parse(json);

            //SIAG sends the daily temperatures as -1.0, the model expects whole numbers
            foreach (var field in new[] { "tempMin24", "tempMax24" })
            {
                foreach (
                    var value in bulletin
                        .SelectTokens($"municipality.{field}.data[*].value")
                        .OfType<JValue>()
                        .Where(x => x.Type == JTokenType.Float)
                )
                {
                    value.Value = (long)
                        Math.Round(value.Value<double>(), MidpointRounding.AwayFromZero);
                }
            }

            return bulletin.ToObject<SiagMunicipalityBulletin>();
        }
    }

    public class SiagMunicipalityBulletin
    {
        public SiagForecastInfo info { get; set; } = default!;
        public SiagMunicipality municipality { get; set; } = default!;
    }
}
