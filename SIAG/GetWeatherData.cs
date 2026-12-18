// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using DataModel;
using Newtonsoft.Json;
using SIAG.Model;

namespace SIAG
{
    public class GetWeatherData
    {
        //public const string source = "siag";
        //public const string source = "opendata";

        #region Weather general

        //Gets SIAG Weather Data (RAW DATA)
        public static async Task<string> GetSiagWeatherData(
            string lang,
            string siaguser,
            string siagpswd,
            bool json,
            string source,
            string? id = null
        )
        {
            //Request on Siag Service
            HttpResponseMessage weatherresponse = await GetWeatherFromSIAG.RequestAsync(
                lang,
                siaguser,
                siagpswd,
                source,
                json,
                id
            );
            //Reading Content and returning
            return await weatherresponse.Content.ReadAsStringAsync();
        }

        //Parses to ODH Format
        public static Task<WeatherLinked> ParseSiagWeatherDataToODHWeather(
            string lang,
            string xmldir,
            string weatherresponsetask,
            bool json,
            string source
        )
        {
            var weatherinfo = XDocument.Load(xmldir + "Weather.xml");

            if (json)
            {
                return Task.FromResult(
                    ParseWeather.ParsemyWeatherJsonResponse(
                        lang,
                        weatherinfo,
                        weatherresponsetask,
                        source
                    )
                );
            }

            XDocument myweatherresponse = XDocument.Parse(weatherresponsetask);
            return Task.FromResult(
                ParseWeather.ParsemyWeatherResponse(lang, weatherinfo, myweatherresponse, source)
            );
        }

        #endregion

        public static async Task<WeatherLinked?> GetCurrentStationWeatherAsync(
            string lang,
            string stationid,
            string stationidtype,
            string xmldir,
            string siaguser,
            string siagpswd,
            bool json,
            string source
        )
        {
            try
            {
                HttpResponseMessage weatherresponse = await GetWeatherFromSIAG.RequestAsync(
                    lang,
                    siaguser,
                    siagpswd,
                    source
                );

                //Content auslesen und XDocument Parsen
                var weatherresponsetask = await weatherresponse.Content.ReadAsStringAsync();
                XDocument myweatherresponse = XDocument.Parse(weatherresponsetask);

                var weatherinfo = XDocument.Load(xmldir + "Weather.xml");

                //Testen
                //string mystationid = (from x in weatherinfo.Root.Elements("Station")
                //                      let y = x.Elements(stationidtype + "s").SelectMany(y => y.Elements(stationidtype).Elements("ID").Select(u => u.Value))
                //                      where y == stationid
                //                      select x.Attribute("Id").Value).FirstOrDefault();

                string? mystationid = null;

                if (stationidtype == "Id")
                    mystationid = stationid;
                else
                    mystationid = weatherinfo
                        .Root?.Elements("Station")
                        .Where(x =>
                            x.Elements(stationidtype + "s")
                                .Elements(stationidtype)
                                .Attributes("ID")
                                .Select(y => y.Value)
                                .Contains(stationid)
                        )
                        .Select(u => u.Attribute("Id")?.Value)
                        .FirstOrDefault();

                if (mystationid != null)
                {
                    var myweather = ParseWeather.ParsemyStationWeatherResponse(
                        lang,
                        weatherinfo,
                        myweatherresponse,
                        mystationid,
                        source
                    );

                    return myweather;
                }
                else
                {
                    return null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        #region District Weather

        public class BezirkInfo
        {
            public int Id { get; set; }

            //ISTAT code of the municipality whose weather is used for the district
            public string WeatherMunicipalityIstatCode { get; set; } = "";

            public Dictionary<string, string> Name { get; set; } = new Dictionary<string, string>();
        }

        //Checks if the passed district id is configured
        public static bool BezirkExists(string bezirksid, string xmldir) =>
            XDocument
                .Load(xmldir + "BezirkWeather.xml")
                .Root?.Elements("Bezirk")
                .Any(x => x.Attribute("ID")?.Value == bezirksid) == true;

        public static async Task<IEnumerable<string>> GetCurrentBezirkWeatherAsync(
            string lang,
            string bezirksid,
            string tvrid,
            string regid,
            string xmldir,
            string siaguser,
            string siagpswd,
            bool json,
            string source
        )
        {
            var currentbezirksidlist = GetBezirkIds(bezirksid, tvrid, regid, xmldir);

            var bezirksweatherlist = new List<string>();

            if (currentbezirksidlist.Count > 0)
            {
                foreach (var currentbezirksid in currentbezirksidlist)
                {
                    HttpResponseMessage weatherresponse =
                        await GetWeatherFromSIAG.RequestBezirksWeatherAsync(
                            lang,
                            currentbezirksid,
                            siaguser,
                            siagpswd,
                            source,
                            json
                        );

                    //Content auslesen und XDocument Parsen
                    var weatherresponsestr = await weatherresponse.Content.ReadAsStringAsync();

                    bezirksweatherlist.Add(weatherresponsestr);
                }
            }

            return bezirksweatherlist;
        }

        //District ids by district id list (separator ','), TV or Region, all districts if nothing is passed
        public static List<string> GetBezirkIds(
            string? bezirksid,
            string? tvrid,
            string? regid,
            string xmldir
        )
        {
            var currentbezirksidlist = new List<string>();

            if (!String.IsNullOrEmpty(bezirksid))
            {
                foreach (var bezirkid in bezirksid.Split(","))
                {
                    currentbezirksidlist.Add(bezirkid);
                }
            }
            else if (!String.IsNullOrEmpty(tvrid))
            {
                var bezirkweatherinfo = XDocument.Load(xmldir + "BezirkWeather.xml");

                var currentbezirksid = (
                    from x in bezirkweatherinfo.Root?.Elements("Bezirk")
                    from y in x.Element("TVList")?.Elements("TV") ?? Enumerable.Empty<XElement>()
                    where y.Attribute("ID")?.Value == tvrid
                    select x.Attribute("ID")?.Value
                ).FirstOrDefault();

                if (!String.IsNullOrEmpty(currentbezirksid))
                    currentbezirksidlist.Add(currentbezirksid);
            }
            else if (!String.IsNullOrEmpty(regid))
            {
                var bezirkweatherinfo = XDocument.Load(xmldir + "BezirkWeather.xml");

                var currentbezirksid = (
                    from x in bezirkweatherinfo.Root?.Elements("Bezirk")
                    from y in x.Element("RegionList")?.Elements("Region")
                        ?? Enumerable.Empty<XElement>()
                    where y.Attribute("ID")?.Value == regid
                    select x.Attribute("ID")?.Value
                ).FirstOrDefault();

                if (!String.IsNullOrEmpty(currentbezirksid))
                    currentbezirksidlist.Add(currentbezirksid);
            }
            else
            {
                var bezirkweatherinfo = XDocument.Load(xmldir + "BezirkWeather.xml");

                currentbezirksidlist = (
                    from x in bezirkweatherinfo.Root?.Elements("Bezirk")
                    select x.Attribute("ID")?.Value
                ).ToList();
            }

            return currentbezirksidlist;
        }

        //District infos (names, municipality used for the weather) by district id
        public static Dictionary<string, BezirkInfo> GetBezirkInfos(string xmldir) =>
            XDocument
                .Load(xmldir + "BezirkWeather.xml")
                .Root!.Elements("Bezirk")
                .ToDictionary(
                    x => x.Attribute("ID")!.Value,
                    x => new BezirkInfo()
                    {
                        Id = Convert.ToInt32(x.Attribute("ID")!.Value),
                        WeatherMunicipalityIstatCode = x.Attribute("WeatherMunicipalityIstatCode")!.Value,
                        Name = new Dictionary<string, string>()
                        {
                            { "de", x.Attribute("NameDe")!.Value },
                            { "it", x.Attribute("NameIt")!.Value },
                            { "en", x.Attribute("NameEn")!.Value },
                        },
                    }
                );

        public static async Task<
            IEnumerable<WeatherDistrictLinked?>
        > ParseSiagBezirkWeatherDataToODHWeather(
            IEnumerable<string> weatherresponse,
            string lang,
            bool json,
            string source
        )
        {
            var bezirksweatherlist = new List<WeatherDistrictLinked>();

            foreach (var weatherresponsestr in weatherresponse)
            {
                WeatherDistrictLinked myweatherdistrictlinked = default(WeatherDistrictLinked);

                if (json)
                    myweatherdistrictlinked = ParseWeather.ParsemyBezirksWeatherJsonResponse(
                        lang,
                        weatherresponsestr,
                        source
                    );
                else
                {
                    XDocument myweatherresponse = XDocument.Parse(weatherresponsestr);
                    myweatherdistrictlinked = ParseWeather.ParsemyBezirksWeatherResponse(
                        lang,
                        myweatherresponse,
                        source
                    );
                }

                bezirksweatherlist.Add(myweatherdistrictlinked);
            }

            return bezirksweatherlist;
        }

        #endregion

        #region Realtime Weather

        public static async Task<IEnumerable<WeatherRealTimeLinked>> GetCurrentRealTimeWEatherAsync(
            string lang
        )
        {
            HttpResponseMessage weatherresponse =
                await GetWeatherFromSIAG.RequestRealtimeWeatherAsync(lang);

            //Content auslesen und XDocument Parsen
            var weatherresponsetask = await weatherresponse.Content.ReadAsStringAsync();

            dynamic? stuff = JsonConvert.DeserializeObject(weatherresponsetask);

            if (stuff is not { })
                return Enumerable.Empty<WeatherRealTimeLinked>();

            List<WeatherRealTimeLinked> myrealtimeweatherlist = new List<WeatherRealTimeLinked>();

            CultureInfo myculture = new CultureInfo("de-DE");

            foreach (var row in stuff.rows)
            {
                if (row.t != "--")
                {
                    WeatherRealTimeLinked myrealtimeweather = new WeatherRealTimeLinked();
                    myrealtimeweather.Id = row.id;
                    myrealtimeweather.altitude = Convert.ToDouble(
                        row.altitude,
                        CultureInfo.InvariantCulture
                    );
                    myrealtimeweather.latitude = Convert.ToDouble(
                        row.latitude.Value.Replace(',', '.'),
                        CultureInfo.InvariantCulture
                    );
                    myrealtimeweather.longitude = Convert.ToDouble(
                        row.longitude.Value.Replace(',', '.'),
                        CultureInfo.InvariantCulture
                    );
                    myrealtimeweather.categoryId = row.categoryId;
                    myrealtimeweather.code = row.code;
                    myrealtimeweather.dd = row.dd;
                    myrealtimeweather.ff = row.ff;
                    myrealtimeweather.hs = row.hs;
                    myrealtimeweather.id = row.id;
                    myrealtimeweather.lastUpdated = Convert.ToDateTime(row.lastUpdated);
                    myrealtimeweather.lwdType = row.lwdType;
                    myrealtimeweather.n = row.n;
                    myrealtimeweather.p = row.p;
                    myrealtimeweather.q = row.q;
                    myrealtimeweather.rh = row.rh;
                    myrealtimeweather.sd = row.sd;
                    myrealtimeweather.gs = row.gs;
                    myrealtimeweather.wt = row.wt;
                    myrealtimeweather.t = row.t;
                    myrealtimeweather.vaxcode = row.vaxcode;
                    myrealtimeweather.visibility = row.visibility;
                    myrealtimeweather.w = row.w;
                    myrealtimeweather.wMax = row.wMax;
                    myrealtimeweather.zoomLevel = row.zoomlevel;

                    List<RealTimeMeasurements> myrealtimemeasurments =
                        new List<RealTimeMeasurements>();

                    foreach (var measurement in row.measurements)
                    {
                        RealTimeMeasurements mymeasurement = new RealTimeMeasurements();
                        mymeasurement.code = measurement.code;
                        mymeasurement.description = measurement.description;
                        mymeasurement.imageUrl = measurement.imageUrl;

                        myrealtimemeasurments.Add(mymeasurement);
                    }
                    myrealtimeweather.measurements = myrealtimemeasurments.ToList();

                    myrealtimeweather.name = row.name;

                    myrealtimeweatherlist.Add(myrealtimeweather);
                }
            }

            return myrealtimeweatherlist.ToList();
        }

        public static async Task<WeatherRealTimeLinked?> GetCurrentRealTimeWEatherSingleAsync(
            string lang,
            string stationid
        )
        {
            HttpResponseMessage weatherresponse =
                await GetWeatherFromSIAG.RequestRealtimeWeatherAsync(lang);

            //Content auslesen und XDocument Parsen
            var weatherresponsetask = await weatherresponse.Content.ReadAsStringAsync();

            dynamic? stuff = JsonConvert.DeserializeObject(weatherresponsetask);

            List<WeatherRealTimeLinked> myrealtimeweatherlist = new List<WeatherRealTimeLinked>();

            CultureInfo myculture = new CultureInfo("de-DE");

            var row = ((IEnumerable?)stuff?.rows)
                ?.Cast<dynamic>()
                .Where(p => p.id == stationid)
                .FirstOrDefault();

            if (row?.t != "--")
            {
                WeatherRealTimeLinked myrealtimeweather = new WeatherRealTimeLinked();

                myrealtimeweather.Id = row.id;
                myrealtimeweather.altitude = Convert.ToDouble(
                    row.altitude,
                    CultureInfo.InvariantCulture
                );
                myrealtimeweather.latitude = Convert.ToDouble(
                    row.latitude.Value.Replace(',', '.'),
                    CultureInfo.InvariantCulture
                );
                myrealtimeweather.longitude = Convert.ToDouble(
                    row.longitude.Value.Replace(',', '.'),
                    CultureInfo.InvariantCulture
                );
                myrealtimeweather.categoryId = row.categoryId;
                myrealtimeweather.code = row.code;
                myrealtimeweather.dd = row.dd;
                myrealtimeweather.ff = row.ff;
                myrealtimeweather.hs = row.hs;
                myrealtimeweather.id = row.id;
                myrealtimeweather.lastUpdated = Convert.ToDateTime(row.lastUpdated);
                myrealtimeweather.lwdType = row.lwdType;
                myrealtimeweather.n = row.n;
                myrealtimeweather.p = row.p;
                myrealtimeweather.q = row.q;
                myrealtimeweather.rh = row.rh;
                myrealtimeweather.sd = row.sd;
                myrealtimeweather.gs = row.gs;
                myrealtimeweather.wt = row.wt;
                myrealtimeweather.t = row.t;
                myrealtimeweather.vaxcode = row.vaxcode;
                myrealtimeweather.visibility = row.visibility;
                myrealtimeweather.w = row.w;
                myrealtimeweather.wMax = row.wMax;
                myrealtimeweather.zoomLevel = row.zoomlevel;

                List<RealTimeMeasurements> myrealtimemeasurments = new List<RealTimeMeasurements>();

                foreach (var measurement in row.measurements)
                {
                    RealTimeMeasurements mymeasurement = new RealTimeMeasurements();
                    mymeasurement.code = measurement.code;
                    mymeasurement.description = measurement.description;
                    mymeasurement.imageUrl = measurement.imageUrl;

                    myrealtimemeasurments.Add(mymeasurement);
                }
                myrealtimeweather.measurements = myrealtimemeasurments.ToList();

                myrealtimeweather.name = row.name;

                return myrealtimeweather;
            }
            else
                return null;
        }

        #endregion

        #region WeatherForecast

        public static async Task<IEnumerable<WeatherForecastLinked?>> GetWeatherForeCastAsync(
            string lang,
            ICollection<string> municipalitycode,
            SiagWeatherForecastModel siagweatherforecast
        )
        {
            var weatherforecastpermun = new List<WeatherForecastLinked>();

            foreach (var municipality in siagweatherforecast.municipalities)
            {
                if (
                    (municipalitycode == null || municipalitycode.Count == 0)
                    || municipalitycode.Contains(municipality.code)
                )
                {
                    weatherforecastpermun.Add(
                        ParseWeather.ParseWeatherForecastFromJsonFile(
                            lang,
                            municipality,
                            siagweatherforecast.info
                        )
                    );
                }
            }

            return weatherforecastpermun;
        }

        #endregion
    }
}
