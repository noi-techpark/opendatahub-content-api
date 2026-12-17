// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using DataModel;
using Helper;
using Helper.Converters;
using Helper.Generic;
using Helper.Identity;
using Helper.Location;
using Helper.Tagging;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OdhApiCore.Swagger;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using OdhApiCore.Responses;
using OdhNotifier;
using SqlKata.Execution;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OdhApiCore.Controllers
{
    /// <summary>
    /// Events Api (data provided by LTS) SOME DATA Available as OPENDATA
    /// </summary>
    [EnableCors("CorsPolicy")]
    [NullStringParameterActionFilter]
    public class EventController : OdhController
    {
        public EventController(
            IWebHostEnvironment env,
            ISettings settings,
            ILogger<EventController> logger,
            QueryFactory queryFactory,
            IOdhPushNotifier odhpushnotifier
        )
            : base(env, settings, logger, queryFactory, odhpushnotifier) { }

        #region SWAGGER Exposed API

        /// <summary>
        /// GET Event List
        /// </summary>
        /// <param name="pagenumber">Pagenumber</param>
        /// <param name="pagesize">Elements per Page, (default:10)</param>
        /// <param name="seed">Seed '1 - 10' for Random Sorting, '0' generates a Random Seed, 'null' disables Random Sorting, (default:null)</param>
        /// <param name="idlist">IDFilter (Separator ',' List of Event IDs, 'null' = No Filter), (default:'null')</param>
        /// <param name="locfilter">Locfilter SPECIAL Separator ',' possible values: reg + REGIONID = (Filter by Region), reg + REGIONID = (Filter by Region), tvs + TOURISMVEREINID = (Filter by Tourismverein), mun + MUNICIPALITYID = (Filter by Municipality), fra + FRACTIONID = (Filter by Fraction), 'null' = (No Filter), (default:'null') <a href="https://github.com/noi-techpark/odh-docs/wiki/Geosorting-and-Locationfilter-usage#location-filter-locfilter" target="_blank">Wiki locfilter</a></param>
        /// <param name="rancfilter">Rancfilter, Return only Events with this Ranc assigned (1 = not visible, 3 = visible, 4 = important, 5 = top-event),(default: 'null')</param>
        /// <param name="topicfilter">Topic ID Filter (Filter by Topic ID) BITMASK refers to 'v1/EventTopics',(default: 'null')</param>
        /// <param name="orgfilter">Organization Filter (Filter by Organizer RID)</param>
        /// <param name="odhtagfilter">ODH Taglist Filter (refers to Array SmgTags) (String, Separator ',' more Tags possible, available Tags reference to 'v1/ODHTag?validforentity=event'), (default:'null')</param>
        /// <param name="tagfilter">Filter on Tags. (Endpoint on v1/Tag) Syntax =and/or(Tag.Id,Tag.Id,Tag.Id) example or(summer,hiking) - and(themed hikes,family hikings) - or(hiking) - and(summer) - Combining and/or is not supported at the moment, default: 'null')</param>
        /// <param name="begindate">BeginDate of Events (Format: yyyy-MM-dd) default or Unix Timestamp, (default: 'null'). Returns Events with at least one EventDate ending after the passed date (still running or upcoming). If no time is passed, the date is interpreted as 00:00 of that day, so Events which ended earlier on the same day are included. Example begindate=today: Events of today, ongoing and future Events. Combined with enddate, returns Events with at least one EventDate overlapping the period begindate-enddate</param>
        /// <param name="enddate">EndDate of Events (Format: yyyy-MM-dd) default or Unix Timestamp, (default: 'null'). Returns Events with at least one EventDate starting on or before the passed date (if no time is passed, the whole day is included). Without begindate there is no lower limit, so all past Events are included. Example enddate=today: all Events which have started until today. Combined with begindate, returns Events with at least one EventDate overlapping the period begindate-enddate</param>
        /// <param name="datetimeformat">not provided, use default format, for unix timestamp pass "uxtimestamp"</param>
        /// <param name="sort">Sorting Mode of Events ('asc': Ascending simple sort by next begindate, 'desc': simple descent sorting by next begindate, 'upcoming': Sort Events by next EventDate matching passed startdate, 'upcomingspecial': Sort Events by next EventDate matching passed startdate, multiple day events are showed at bottom, default: if no sort mode passed, sort by shortname )</param>
        /// <param name="active">Active Events Filter (possible Values: 'true' only Active Events, 'false' only Disabled Events), (default:'null')</param>
        /// <param name="odhactive">ODH Active (Published) Events Filter (Refers to field OdhActive) Events Filter (possible Values: 'true' only published Events, 'false' only not published Events), (default:'null')</param>
        /// <param name="source">Filter by Source (Separator ','), (Sources available 'lts','trevilab','drin'),(default: 'null')</param>
        /// <param name="latitude">GeoFilter FLOAT Latitude Format: '46.624975', 'null' = disabled, (default:'null') <a href='https://github.com/noi-techpark/odh-docs/wiki/Geosorting-and-Locationfilter-usage#geosorting-functionality' target="_blank">Wiki geosort</a></param>
        /// <param name="longitude">GeoFilter FLOAT Longitude Format: '11.369909', 'null' = disabled, (default:'null') <a href='https://github.com/noi-techpark/odh-docs/wiki/Geosorting-and-Locationfilter-usage#geosorting-functionality' target="_blank">Wiki geosort</a></param>
        /// <param name="radius">Radius INTEGER to Search in Meters. Only Object withhin the given point and radius are returned and sorted by distance. Random Sorting is disabled if the GeoFilter Informations are provided, (default:'null') <a href='https://github.com/noi-techpark/odh-docs/wiki/Geosorting-and-Locationfilter-usage#geosorting-functionality' target="_blank">Wiki geosort</a></param>
        /// <param name="polygon">valid WKT (Well-known text representation of geometry) Format, Examples (POLYGON ((30 10, 40 40, 20 40, 10 20, 30 10))) / By Using the GeoShapes Api (v1/GeoShapes) and passing Country.Type.Id OR Country.Type.Name Example (it.municipality.3066) / Bounding Box Filter bbc: 'Bounding Box Contains', 'bbi': 'Bounding Box Intersects', followed by a List of Comma Separated Longitude Latitude Tuples, 'null' = disabled, (default:'null') <a href='https://github.com/noi-techpark/odh-docs/wiki/Geosorting-and-Locationfilter-usage#polygon-filter-functionality' target="_blank">Wiki geosort</a></param>
        /// <param name="publishedon">Published On Filter (Separator ',' List of publisher IDs), (default:'null')</param>
        /// <param name="updatefrom">Returns data changed after this date Format (yyyy-MM-dd), (default: 'null')</param>
        /// <param name="language">Language field selector, displays data and fields in the selected language (default:'null' all languages are displayed)</param>
        /// <param name="langfilter">Language filter (returns only data available in the selected Language, Separator ',' possible values: 'de,it,en,nl,sc,pl,fr,ru', 'null': Filter disabled)</param>
        /// <param name="fields">Select fields to display, More fields are indicated by separator ',' example fields=Id,Active,Shortname (default:'null' all fields are displayed). <a href="https://github.com/noi-techpark/odh-docs/wiki/Common-parameters%2C-fields%2C-language%2C-searchfilter%2C-removenullvalues%2C-updatefrom#fields" target="_blank">Wiki fields</a></param>
        /// <param name="searchfilter">String to search for, Title in all languages are searched, (default: null) <a href="https://github.com/noi-techpark/odh-docs/wiki/Common-parameters%2C-fields%2C-language%2C-searchfilter%2C-removenullvalues%2C-updatefrom#searchfilter" target="_blank">Wiki searchfilter</a></param>
        /// <param name="rawfilter"><a href="https://github.com/noi-techpark/opendatahub-docs/wiki/Using-rawfilter-and-rawsort-on-the-Open-Data-Hub-Content-Api#rawfilter" target="_blank">Wiki rawfilter</a></param>
        /// <param name="rawsort"><a href="https://github.com/noi-techpark/opendatahub-docs/wiki/Using-rawfilter-and-rawsort-on-the-Open-Data-Hub-Content-Api#rawsort" target="_blank">Wiki rawsort</a></param>
        /// <param name="removenullvalues">Remove all Null values from json output. Useful for reducing json size. By default set to false. Documentation on <a href='https://github.com/noi-techpark/odh-docs/wiki/Common-parameters,-fields,-language,-searchfilter,-removenullvalues,-updatefrom#removenullvalues' target="_blank">Opendatahub Wiki</a></param>
        /// <param name="getasidarray">Get result only as Array of Ids, (default:false)  Documentation on <a href='https://github.com/noi-techpark/odh-docs/wiki/Common-parameters,-fields,-language,-searchfilter,-removenullvalues,-updatefrom#removenullvalues' target="_blank">Opendatahub Wiki</a></param>
        /// <returns>Collection of Event Objects</returns>
        /// <response code="200">List created</response>
        /// <response code="400">Request Error</response>
        /// <response code="500">Internal Server Error</response>
        [ProducesResponseType(typeof(JsonResult<EventLinked>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[OdhCacheOutput(ClientTimeSpan = 0, ServerTimeSpan = 3600, CacheKeyGenerator = typeof(CustomCacheKeyGenerator), MustRevalidate = true)]
        //[Authorize]
        [HttpGet, Route("Event")]
        public async Task<IActionResult> Get(
            string? language = null,
            uint pagenumber = 1,
            PageSize pagesize = null!,
            string? idlist = null,
            string? locfilter = null,
            string? rancfilter = null,
            string? topicfilter = null,
            string? orgfilter = null,
            string? odhtagfilter = null,
            string? tagfilter = null,
            LegacyBool active = null!,
            LegacyBool odhactive = null!,
            string? begindate = null,
            string? enddate = null,
            string? datetimeformat = null,
            string? sort = null,
            string? updatefrom = null,
            bool? denormalize = false,
            bool? optimizedates = false,
            string? seed = null,
            string? publishedon = null,
            string? langfilter = null,
            string? source = null,
            string? latitude = null,
            string? longitude = null,
            string? radius = null,
            string? polygon = null,
            [ModelBinder(typeof(CommaSeparatedArrayBinder))] string[]? fields = null,
            string? searchfilter = null,
            string? rawfilter = null,
            string? rawsort = null,
            bool removenullvalues = false,
            bool getasidarray = false,
            CancellationToken cancellationToken = default
        )
        {
            var geosearchresult = Helper.GeoSearchHelper.GetPGGeoSearchResult(
                latitude,
                longitude,
                radius
            );
            var polygonsearchresult = await Helper.GeoSearchHelper.GetPolygon(
                polygon,
                QueryFactory
            );

            return await GetFiltered(
                fields: fields ?? Array.Empty<string>(),
                language: language,
                pagenumber: pagenumber,
                pagesize: pagesize,
                idfilter: idlist,
                rancfilter: rancfilter,
                searchfilter: searchfilter,
                locfilter: locfilter,
                topicfilter: topicfilter,
                orgfilter: orgfilter,
                begindate: begindate,
                enddate: enddate,
                datetimeformat: datetimeformat,
                denormalize: denormalize,
                optimizedates: optimizedates,
                sort: sort,
                active: active,
                smgactive: odhactive,
                smgtags: odhtagfilter,
                tagfilter: tagfilter,
                seed: seed,
                lastchange: updatefrom,
                langfilter: langfilter,
                source: source,
                publishedon: publishedon,
                polygonsearchresult: polygonsearchresult,
                geosearchresult: geosearchresult,
                rawfilter: rawfilter,
                rawsort: rawsort,
                removenullvalues: removenullvalues,
                getasidarray: getasidarray,
                cancellationToken: cancellationToken
            );
        }

        /// <summary>
        /// GET Event Single
        /// </summary>
        /// <param name="id">ID of the Event</param>
        /// <param name="language">Language field selector, displays data and fields in the selected language (default:'null' all languages are displayed)</param>
        /// <param name="fields">Select fields to display, More fields are indicated by separator ',' example fields=Id,Active,Shortname (default:'null' all fields are displayed). <a href="https://github.com/noi-techpark/odh-docs/wiki/Common-parameters%2C-fields%2C-language%2C-searchfilter%2C-removenullvalues%2C-updatefrom#fields" target="_blank">Wiki fields</a></param>
        /// <param name="removenullvalues">Remove all Null values from json output. Useful for reducing json size. By default set to false. Documentation on <a href='https://github.com/noi-techpark/odh-docs/wiki/Common-parameters,-fields,-language,-searchfilter,-removenullvalues,-updatefrom#removenullvalues' target="_blank">Opendatahub Wiki</a></param>
        /// <returns>Event Object</returns>
        /// <response code="200">Object created</response>
        /// <response code="400">Request Error</response>
        /// <response code="500">Internal Server Error</response>
        [ProducesResponseType(typeof(EventLinked), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpGet, Route("Event/{id}", Name = "SingleEvent")]
        public async Task<IActionResult> GetEventSingle(
            string id,
            string? language,
            [ModelBinder(typeof(CommaSeparatedArrayBinder))] string[]? fields = null,
            bool removenullvalues = false,
            CancellationToken cancellationToken = default
        )
        {
            return await GetSingle(
                id,
                language,
                fields: fields ?? Array.Empty<string>(),
                removenullvalues: removenullvalues,
                cancellationToken
            );
        }

        /// <summary>
        /// GET Event Topic List
        /// </summary>
        /// <param name="language">Language field selector, displays data and fields in the selected language (default:'null' all languages are displayed)</param>
        /// <param name="fields">Select fields to display, More fields are indicated by separator ',' example fields=Id,Active,Shortname (default:'null' all fields are displayed). <a href="https://github.com/noi-techpark/odh-docs/wiki/Common-parameters%2C-fields%2C-language%2C-searchfilter%2C-removenullvalues%2C-updatefrom#fields" target="_blank">Wiki fields</a></param>
        /// <param name="searchfilter">String to search for, Title in all languages are searched, (default: null) <a href="https://github.com/noi-techpark/odh-docs/wiki/Common-parameters%2C-fields%2C-language%2C-searchfilter%2C-removenullvalues%2C-updatefrom#searchfilter" target="_blank">Wiki searchfilter</a></param>
        /// <param name="rawfilter"><a href="https://github.com/noi-techpark/opendatahub-docs/wiki/Using-rawfilter-and-rawsort-on-the-Open-Data-Hub-Content-Api#rawfilter" target="_blank">Wiki rawfilter</a></param>
        /// <param name="rawsort"><a href="https://github.com/noi-techpark/opendatahub-docs/wiki/Using-rawfilter-and-rawsort-on-the-Open-Data-Hub-Content-Api#rawsort" target="_blank">Wiki rawsort</a></param>
        /// <param name="removenullvalues">Remove all Null values from json output. Useful for reducing json size. By default set to false. Documentation on <a href='https://github.com/noi-techpark/odh-docs/wiki/Common-parameters,-fields,-language,-searchfilter,-removenullvalues,-updatefrom#removenullvalues' target="_blank">Opendatahub Wiki</a></param>
        /// <returns>Collection of EventTypes Object</returns>
        /// <response code="200">List created</response>
        /// <response code="400">Request Error</response>
        /// <response code="500">Internal Server Error</response>
        [Obsolete("Deprecated, Use the Tags api (https://tourism.api.opendatahub.com/v1/Tag?types=eventtopic)")]
        [ProducesResponseType(typeof(IEnumerable<EventTypes>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpGet, Route("EventTopics")]
        public async Task<IActionResult> GetAllEventTopicListAsync(
            string? language,
            uint? pagenumber = null,
            PageSize pagesize = null!,
            string? idlist = null,
            string? seed = null,
            [ModelBinder(typeof(CommaSeparatedArrayBinder))] string[]? fields = null,
            string? searchfilter = null,
            string? rawfilter = null,
            string? rawsort = null,
            bool removenullvalues = false,
            CancellationToken cancellationToken = default
        )
        {
            return await GetEventTopicListAsync(
                pagenumber,
                pagesize,
                idlist,
                seed,
                language,
                fields: fields ?? Array.Empty<string>(),
                searchfilter,
                rawfilter,
                rawsort,
                removenullvalues,
                cancellationToken
            );
        }

        /// <summary>
        /// GET Event Topic Single
        /// </summary>
        /// <param name="id">ID of the Event</param>
        /// <param name="language">Language field selector, displays data and fields in the selected language (default:'null' all languages are displayed)</param>
        /// <param name="fields">Select fields to display, More fields are indicated by separator ',' example fields=Id,Active,Shortname (default:'null' all fields are displayed). <a href="https://github.com/noi-techpark/odh-docs/wiki/Common-parameters%2C-fields%2C-language%2C-searchfilter%2C-removenullvalues%2C-updatefrom#fields" target="_blank">Wiki fields</a></param>
        /// <param name="removenullvalues">Remove all Null values from json output. Useful for reducing json size. By default set to false. Documentation on <a href='https://github.com/noi-techpark/odh-docs/wiki/Common-parameters,-fields,-language,-searchfilter,-removenullvalues,-updatefrom#removenullvalues' target="_blank">Opendatahub Wiki</a></param>
        /// <returns>EventTypes Object</returns>
        /// <response code="200">List created</response>
        /// <response code="400">Request Error</response>
        /// <response code="500">Internal Server Error</response>
        [Obsolete("Deprecated, Use the Tags api (https://tourism.api.opendatahub.com/v1/Tag/{id})")]
        [ProducesResponseType(typeof(EventTypes), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpGet, Route("EventTopics/{id}", Name = "SingleEventTopics")]
        public async Task<IActionResult> GetAllEventTopicSingleAsync(
            string id,
            string? language,
            [ModelBinder(typeof(CommaSeparatedArrayBinder))] string[]? fields = null,
            bool removenullvalues = false,
            CancellationToken cancellationToken = default
        )
        {
            return await GetEventTopicSingleAsync(
                id,
                language,
                fields: fields ?? Array.Empty<string>(),
                removenullvalues: removenullvalues,
                cancellationToken
            );
        }

        #endregion

        #region GETTER

        private Task<IActionResult> GetFiltered(
            string[] fields,
            string? language,
            uint pagenumber,
            int? pagesize,
            string? idfilter,
            string? rancfilter,
            string? searchfilter,
            string? locfilter,
            string? orgfilter,
            string? topicfilter,
            string? begindate,
            string? enddate,
            string? datetimeformat,
            string? sort,
            bool? active,
            bool? smgactive,
            string? smgtags,
            string? tagfilter,
            string? seed,
            bool? denormalize,
            bool? optimizedates,
            string? lastchange,
            string? langfilter,
            string? source,
            string? publishedon,
            GeoPolygonSearchResult? polygonsearchresult,
            PGGeoSearchResult geosearchresult,
            string? rawfilter,
            string? rawsort,
            bool removenullvalues,
            bool getasidarray,
            CancellationToken cancellationToken
        )
        {
            return DoAsyncReturn(async () =>
            {
                //Additional Read Filters to Add Check
                AdditionalFiltersToAdd.TryGetValue("Read", out var additionalfilter);

                EventHelper myeventhelper = await EventHelper.CreateAsync(
                    QueryFactory,
                    idfilter,
                    locfilter,
                    rancfilter,
                    topicfilter,
                    orgfilter,
                    begindate,                    
                    enddate,
                    datetimeformat,
                    active,
                    smgactive,
                    smgtags,
                    tagfilter,
                    lastchange,
                    langfilter,
                    source,
                    publishedon,
                    cancellationToken
                );

                string? sortifseednull = EventHelper.GetEventSortExpression(
                    sort,
                    myeventhelper.begin,
                    myeventhelper.end,
                    ref seed
                );

                var query = QueryFactory
                    .Query()
                    .When(getasidarray, x => x.Select("id"))
                    .When(!getasidarray, x => x.SelectRaw("data"))
                    .From("events")
                    .EventWhereExpression(
                        idlist: myeventhelper.idlist,
                        ranclist: myeventhelper.rancidlist,
                        orglist: myeventhelper.orgidlist,
                        smgtaglist: myeventhelper.smgtaglist,
                        tagdict: myeventhelper.tagdict,
                        districtlist: myeventhelper.districtlist,
                        municipalitylist: myeventhelper.municipalitylist,
                        tourismvereinlist: myeventhelper.tourismvereinlist,
                        regionlist: myeventhelper.regionlist,
                        topiclist: myeventhelper.topicrids,
                        sourcelist: myeventhelper.sourcelist,
                        languagelist: myeventhelper.languagelist,
                        begindate: myeventhelper.begin,
                        enddate: myeventhelper.end,
                        activefilter: myeventhelper.active,
                        smgactivefilter: myeventhelper.smgactive,
                        publishedonlist: myeventhelper.publishedonlist,
                        searchfilter: searchfilter,
                        language: language,
                        lastchange: myeventhelper.lastchange,
                        additionalfilter: additionalfilter,
                        userroles: UserRolesToFilter
                    )
                    .ApplyRawFilter(rawfilter)
                    .When(
                        polygonsearchresult != null,
                        x =>
                            x.WhereRaw(
                                PostgresSQLHelper.GetGeoWhereInPolygon_GeneratedColumns(
                                    polygonsearchresult.wktstring,
                                    polygonsearchresult.polygon,
                                    polygonsearchresult.srid,
                                    polygonsearchresult.operation,
                                    polygonsearchresult.reduceprecision
                                )
                            )
                    )
                    .ApplyOrdering_GeneratedColumns(
                        ref seed,
                        geosearchresult,
                        rawsort,
                        sortifseednull
                    )
                    //Unique tiebreaker, otherwise events with equal sort values (e.g. empty Shortname) are returned in random order
                    .OrderBy("id");

                //IF getasidarray set simply return array of ids
                if (getasidarray)
                {
                    return await query.GetAsync<string>();
                }

                // Get paginated data
                var data = await query.PaginateAsync<JsonRaw>(
                    page: (int)pagenumber,
                    perPage: pagesize ?? 25
                );

                //If we want to have the data denormalized use the function to denormalize events
                var list = denormalize == true
                    ? data.List
                        .SelectMany(jr => DeNormalizeEventLinked(JsonConvert.DeserializeObject<EventLinked>(jr.Value), myeventhelper.begin, myeventhelper.end, optimizedates, myeventhelper.publishedonlist)!)
                        .OrderBy(jw => jw.DateBegin)
                        .Select(jr => new JsonRaw(jr))
                    : data.List;


                var dataTransformed = list.Select(raw =>
                    raw.TransformRawData(
                        language,
                        fields,
                        filteroutNullValues: removenullvalues,
                        urlGenerator: UrlGenerator,
                        fieldstohide: null
                    )
                );

                uint totalpages = (uint)data.TotalPages;
                uint totalcount = (uint)data.Count;

                return ResponseHelpers.GetResult(
                    pagenumber,
                    totalpages,
                    totalcount,
                    seed,
                    dataTransformed,
                    Url
                );

            });
        }

        //Helper Method to Denormalize Event
        public static IEnumerable<EventLinked> DeNormalizeEventLinked(
            EventLinked eventLinked,
            DateTime? start,
            DateTime? end,
            bool? removeinactiverooms,
            IReadOnlyCollection<string>? publishedonlist = null
        )
        {
            bool filterpublishedon = publishedonlist != null && publishedonlist.Count > 0;

            // Denormalize by EventDate and add only Elements with EndDate higher than the provided enddate
            var byEventDate = eventLinked.DenormalizeBy(
                e => e.EventDate,
                (e, val) => e.EventDate = val,
                //Start + Enddate, check if room.EndDate >= start AND room.StartDate <= end
                //If removeinactiverooms set to true remove all room.Active = false
                //If publishedonlist set keep rooms without PublishedOn (null) or with at least one matching PublishedOn (OR)
                item => ((DateTime)(item.To.Date + (item.End ?? TimeSpan.Zero))) >= start
                    && ((DateTime)(item.From.Date + (item.Begin ?? TimeSpan.Zero))) <= end
                    && (removeinactiverooms != true || item.Active == true)
                    && (!filterpublishedon || (item.PublishedOn == null || item.PublishedOn.Any(p => publishedonlist!.Contains(p, StringComparer.OrdinalIgnoreCase)))),
                item => item.From
            );
            return byEventDate;
        }

        /// <summary>
        /// GET Single Event
        /// </summary>
        /// <param name="id">ID of the Event</param>
        /// <returns>Event Object</returns>
        private Task<IActionResult> GetSingle(
            string id,
            string? language,
            string[] fields,
            bool removenullvalues,
            CancellationToken cancellationToken
        )
        {
            return DoAsyncReturn(async () =>
            {
                //Additional Read Filters to Add Check
                AdditionalFiltersToAdd.TryGetValue("Read", out var additionalfilter);

                var query = QueryFactory
                    .Query("events")
                    .Select("data")
                    .Where("gen_id", id)
                    //.WhereRaw("data#>>'\\{Id\\}' = $$", id.ToUpper()) SLOW
                    .When(
                        !String.IsNullOrEmpty(additionalfilter),
                        q => q.FilterAdditionalDataByCondition(additionalfilter)
                    )
                    .FilterDataByAccessRoles(UserRolesToFilter)
                    .FilterReducedDataByRoles(UserRolesToFilter);

                var data = await query.FirstOrDefaultAsync<JsonRaw?>();

                return data?.TransformRawData(
                    language,
                    fields,
                    filteroutNullValues: removenullvalues,
                    urlGenerator: UrlGenerator,
                    fieldstohide: null
                );
            });
        }

        #endregion

        #region CATEGORIES

        /// <summary>
        /// GET Event Topics List
        /// </summary>
        /// <returns>Collection of EventTypes Object</returns>
        private Task<IActionResult> GetEventTopicListAsync(
            uint? pagenumber,
            int? pagesize,
            string? idfilter,
            string? seed,
            string? language,
            string[] fields,
            string? searchfilter,
            string? rawfilter,
            string? rawsort,
            bool removenullvalues,
            CancellationToken cancellationToken
        )
        {
            return DoAsyncReturn(async () =>
            {
                var query = QueryFactory
                    .Query("eventtypes")
                    .SelectRaw("data")
                    .When(idfilter != null, q => q.IdUpperFilter(CommonListCreator.CreateIdList(idfilter?.ToUpper())))
                    .SearchFilter(
                        PostgresSQLWhereBuilder.TypeDescFieldsToSearchFor(language),
                        searchfilter
                    )
                    .ApplyRawFilter(rawfilter)
                    .OrderOnlyByRawSortIfNotNull(rawsort);

                if (pagenumber.HasValue)
                {
                    // Get paginated data
                    var data = await query.PaginateAsync<JsonRaw>(
                        page: (int)pagenumber,
                        perPage: pagesize ?? 25
                    );

                    var dataTransformed = data.List.Select(raw =>
                        raw.TransformRawData(
                            language,
                            fields,
                            filteroutNullValues: removenullvalues,
                            urlGenerator: UrlGenerator,
                            fieldstohide: null
                        )
                    );

                    uint totalpages = (uint)data.TotalPages;
                    uint totalcount = (uint)data.Count;

                    return ResponseHelpers.GetResult(
                        pagenumber.Value,
                        totalpages,
                        totalcount,
                        seed,
                        dataTransformed,
                        Url
                    );
                }
                else
                {
                    var data = await query.GetAsync<JsonRaw?>();

                    return data.Select(raw =>
                        raw?.TransformRawData(
                            language,
                            fields,
                            filteroutNullValues: removenullvalues,
                            urlGenerator: UrlGenerator,
                            fieldstohide: null
                        )
                    );
                }
            });
        }

        /// <summary>
        /// GET Event Topic Single
        /// </summary>
        /// <returns>EventTypes Object</returns>
        private Task<IActionResult> GetEventTopicSingleAsync(
            string id,
            string? language,
            string[] fields,
            bool removenullvalues,
            CancellationToken cancellationToken
        )
        {
            return DoAsyncReturn(async () =>
            {
                var query = QueryFactory
                    .Query("eventtypes")
                    .Select("data")
                    .Where("id", id.ToUpper());

                var data = await query.FirstOrDefaultAsync<JsonRaw?>();

                return data?.TransformRawData(
                    language,
                    fields,
                    filteroutNullValues: removenullvalues,
                    urlGenerator: UrlGenerator,
                    fieldstohide: null
                );
            });
        }

        #endregion

        #region POST PUT DELETE

        /// <summary>
        /// POST Insert new Event
        /// </summary>
        /// <param name="odhevent">Event Object</param>
        /// <returns>Http Response</returns>
        //[ApiExplorerSettings(IgnoreApi = true)]
        //[InvalidateCacheOutput(nameof(GetEventList))]
        [AuthorizeODH(PermissionAction.Create)]
        //[Authorize(Roles = "DataWriter,DataCreate,EventManager,EventCreate")]
        [ProducesResponseType(typeof(UpdateResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpPost, Route("Event")]
        public Task<IActionResult> Post(
            [FromBody] EventLinked odhevent,
            bool generateid = true,
            bool generategpsfromvenue = false
        )
        {
            return DoAsyncReturn(async () =>
            {
                //Additional Filters on the Action Create
                AdditionalFiltersToAdd.TryGetValue("Create", out var additionalfilter);

                //Generate Id or use the assigned
                if (generateid)
                    odhevent.Id = Helper.IdGenerator.GenerateIDFromType(odhevent);
                else if (String.IsNullOrEmpty(odhevent.Id))
                    throw new Exception("Id is null");

                //DateBegin/DateEnd are calculated from EventDate, at least one entry is required
                if (odhevent.EventDate == null || odhevent.EventDate.Count == 0)
                    throw new Exception("At least one EventDate is required");

                //GENERATE HasLanguage
                odhevent.CheckMyInsertedLanguages(new List<string> { "de", "en", "it" });

                //If no GpsInfo is set and a Venue is assigned, take the Venue's GpsInfo
                if (generategpsfromvenue)
                    await odhevent.AssignVenueGpsIfMissing(QueryFactory);

                //POPULATE LocationInfo
                odhevent.LocationInfo = await odhevent.UpdateLocationInfoExtension(QueryFactory);

                //Add Venue Source to TagIds if a Venue is assigned (skip if Venue Shortname is "Other")
                await odhevent.AddVenueSourceToTagIds(QueryFactory);

                //DistanceCalculation
                await odhevent.UpdateDistanceCalculation(QueryFactory);

                //Populate Tags (Id/Source/Type)
                await odhevent.UpdateTagsExtension(QueryFactory);

                //TRIM all strings
                odhevent.TrimStringProperties();

                return await UpsertData<EventLinked>(
                    odhevent,
                    new DataInfo("events", CRUDOperation.Create),
                    new CompareConfig(true, true),
                    new CRUDConstraints(additionalfilter, UserRolesToFilter)
                );
            });
        }

        /// <summary>
        /// PUT Modify existing Event
        /// </summary>
        /// <param name="id">Event Id</param>
        /// <param name="odhevent">Event Object</param>
        /// <returns>Http Response</returns>
        //[ApiExplorerSettings(IgnoreApi = true)]
        //[InvalidateCacheOutput(nameof(GetEventList))]
        [AuthorizeODH(PermissionAction.Update)]
        //[Authorize(Roles = "DataWriter,DataModify,EventManager,EventModify,EventUpdate")]
        [ProducesResponseType(typeof(UpdateResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpPut, Route("Event/{id}")]
        public Task<IActionResult> Put(
            string id,
            [FromBody] EventLinked odhevent,
            bool generategpsfromvenue = false
        )
        {
            return DoAsyncReturn(async () =>
            {
                //Additional Filters on the Action Update
                AdditionalFiltersToAdd.TryGetValue("Update", out var additionalfilter);

                odhevent.Id = Helper.IdGenerator.CheckIdFromType<EventLinked>(id);

                //DateBegin/DateEnd are calculated from EventDate, at least one entry is required
                if (odhevent.EventDate == null || odhevent.EventDate.Count == 0)
                    throw new Exception("At least one EventDate is required");

                //GENERATE HasLanguage
                odhevent.CheckMyInsertedLanguages(new List<string> { "de", "en", "it" });

                //If no GpsInfo is set and a Venue is assigned, take the Venue's GpsInfo
                if (generategpsfromvenue)
                    await odhevent.AssignVenueGpsIfMissing(QueryFactory);

                //POPULATE LocationInfo
                odhevent.LocationInfo = await odhevent.UpdateLocationInfoExtension(QueryFactory);

                //Add Venue Source to TagIds if a Venue is assigned (skip if Venue Shortname is "Other")
                await odhevent.AddVenueSourceToTagIds(QueryFactory);

                //DistanceCalculation
                await odhevent.UpdateDistanceCalculation(QueryFactory);

                //Populate Tags (Id/Source/Type)
                await odhevent.UpdateTagsExtension(QueryFactory);

                //TRIM all strings
                odhevent.TrimStringProperties();

                return await UpsertData<EventLinked>(
                    odhevent,
                    new DataInfo("events", CRUDOperation.Update, true),
                    new CompareConfig(true, true),
                    new CRUDConstraints(additionalfilter, UserRolesToFilter)
                );
            });
        }

        /// <summary>
        /// DELETE Event by Id
        /// </summary>
        /// <param name="id">Event Id</param>
        /// <returns>Http Response</returns>
        //[ApiExplorerSettings(IgnoreApi = true)]
        //[InvalidateCacheOutput(nameof(GetEventList))]
        //[Authorize(Roles = "DataWriter,DataDelete,EventManager,EventDelete")]
        [AuthorizeODH(PermissionAction.Delete)]
        [ProducesResponseType(typeof(UpdateResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpDelete, Route("Event/{id}")]
        public Task<IActionResult> Delete(string id)
        {
            return DoAsyncReturn(async () =>
            {
                //Additional Filters on the Action Delete
                AdditionalFiltersToAdd.TryGetValue("Delete", out var additionalfilter);

                id = Helper.IdGenerator.CheckIdFromType<EventLinked>(id);

                return await DeleteData<EventLinked>(
                    id,
                    new DataInfo("events", CRUDOperation.Delete),
                    new CRUDConstraints(additionalfilter, UserRolesToFilter)
                );
            });
        }

        #endregion
    }
}
