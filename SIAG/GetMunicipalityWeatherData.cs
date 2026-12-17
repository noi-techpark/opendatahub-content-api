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
