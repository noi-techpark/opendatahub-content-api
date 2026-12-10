// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using DataModel;
using DataModel.helpers;
using Helper;
using Helper.Converters;
using Helper.Generic;
using Helper.JsonHelpers;
using Helper.Location;
using Helper.Tagging;
using LTSAPI;
using LTSAPI.Parser;
using Microsoft.FSharp.Control;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Driver;
using Newtonsoft.Json;
using OdhNotifier;
using SqlKata;
using SqlKata.Execution;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace OdhApiImporter.Helpers
{
    /// <summary>
    /// This class is used for different update operations on the data
    /// </summary>
    public class CustomDataOperation
    {
        private readonly QueryFactory QueryFactory;
        private readonly ISettings settings;

        public CustomDataOperation(ISettings settings, QueryFactory queryfactory)
        {
            this.QueryFactory = queryfactory;
            this.settings = settings;
        }

        #region MetaData

        public async Task<int> UpdateMetaDataApiRecordCount()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("metadata");

            var data = await query.GetObjectListAsync<TourismMetaData>();
            int i = 0;

            foreach (var metadata in data)
            {
                if (!String.IsNullOrEmpty(metadata.OdhType))
                {
                    metadata.RecordCount = await MetaDataApiRecordCount.GetRecordCountfromDB(
                        metadata.ApiFilter,
                        metadata.OdhType,
                        QueryFactory
                    );

                    //Save tp DB
                    var queryresult = await QueryFactory
                        .Query("metadata")
                        .Where("id", metadata.Id)
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = metadata.Id?.ToLower() ?? "",
                                data = new JsonRaw(metadata),
                            }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> ResaveMetaData(string host, bool correcturls)
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("metadata");

            var data = await query.GetObjectListAsync<TourismMetaData>();
            int i = 0;

            foreach (var metadata in data)
            {
                //fix swaggerurl mess
                //var swaggerurl = "swagger/index.html#" + metadata.SwaggerUrl.Split("#").LastOrDefault();

                //metadata.SwaggerUrl = swaggerurl;

                //modify domain

                //if (correcturls && !host.StartsWith("importer.tourism") && metadata.BaseUrl.StartsWith("https://api.tourism.testingmachine.eu"))
                //{
                //    metadata.BaseUrl = "https://tourism.api.opendatahub.com";
                //    if(!String.IsNullOrEmpty(metadata.SwaggerUrl))
                //        metadata.SwaggerUrl = metadata.SwaggerUrl.Replace("https://api.tourism.testingmachine.eu", "https://tourism.api.opendatahub.com");
                //}

                //if (correcturls && !host.StartsWith("importer.tourism") && metadata.ImageGallery != null && metadata.ImageGallery.Count() > 0)
                //{
                //    foreach (var image in metadata.ImageGallery)
                //    {
                //        if (image.ImageUrl.StartsWith("https://images.tourism.testingmachine.eu"))
                //        {
                //            image.ImageUrl = image.ImageUrl.Replace("https://images.tourism.testingmachine.eu", "https://images.opendatahub.com");
                //        }
                //    }
                //}


                //metadata.Type = metadata.OdhType;
                //metadata.LicenseInfo = new LicenseInfo() { Author = "https://noi.bz.it", ClosedData = false, License = "CC0", LicenseHolder = "https://noi.bz.it" };

                //Adding ApiType
                if (metadata.ApiUrl.Contains("tourism"))
                    metadata.ApiType = "content";
                else if (metadata.ApiUrl.Contains("mobility"))
                    metadata.ApiType = "timeseries";

                //Save tp DB
                var queryresult = await QueryFactory
                    .Query("metadata")
                    .Where("id", metadata.Id)
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = metadata.Id?.ToLower() ?? "",
                            data = new JsonRaw(metadata),
                        }
                    );

                i++;
            }

            return i;
        }

        #endregion

        #region Generic

        public async Task<int> ResaveSourcesOnType<T>(
            string odhtype,
            string sourcetofilter,
            string sourcetochange
        )
            where T : notnull
        {
            string table = ODHTypeHelper.TranslateTypeString2Table(odhtype);
            var mytype = ODHTypeHelper.TranslateTypeString2Type(odhtype);

            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From(table)
                .When(sourcetofilter != "null", x => x.WhereJsonb("Source", sourcetofilter))
                .When(sourcetofilter == "null", x => x.WhereRaw("data->>'Source' is null"));

            var data = await query.GetObjectListAsync<T>();

            int i = 0;

            foreach (var tag in data)
            {
                if (tag is IIdentifiable)
                {
                    if (tag is ISource)
                        ((ISource)tag).Source = sourcetochange;

                    //Save to DB
                    var queryresult = await QueryFactory
                        .Query(table)
                        .Where("id", ((IIdentifiable)tag).Id)
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = ((IIdentifiable)tag).Id ?? "",
                                data = new JsonRaw(tag),
                            }
                        );

                    i = i + queryresult;
                }
            }

            return i;
        }

        #endregion

        #region Articles

        public async Task<int> NewsFeedUpdate()
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("articles")
                .WhereRaw("gen_articletype @> ARRAY['newsfeednoi']");

            var articles = await query.GetObjectListAsync<ArticlesLinked>();
            int i = 0;

            foreach (var article in articles)
            {
                //if (article.Active == null)
                //{
                //    article.Active = false;

                //    //Save tp DB
                //    var queryresult = await QueryFactory.Query("articles").Where("id", article.Id)
                //         .UpdateAsync(new JsonBData() { id = article.Id, data = new JsonRaw(article) });

                //    i++;
                //}
            }

            return i;
        }

        public async Task<int> FillDBWithDummyNews()
        {
            int crudcount = 0;

            for (int i = 1; i <= 120; i++)
            {
                ArticlesLinked myarticle = new ArticlesLinked();
                myarticle.Id = Guid.NewGuid().ToString().ToUpper();
                myarticle.Type = "newsfeednoi";
                myarticle.Active = true;
                myarticle.Detail.TryAddOrUpdate(
                    "de",
                    new Detail()
                    {
                        Title = "TesttitleDE" + i,
                        BaseText = "testtextDE " + i,
                        Language = "de",
                        AdditionalText = "additionaltextde" + i,
                    }
                );
                myarticle.Detail.TryAddOrUpdate(
                    "it",
                    new Detail()
                    {
                        Title = "TesttitleIT" + i,
                        BaseText = "testtextIT " + i,
                        Language = "it",
                        AdditionalText = "additionaltextit" + i,
                    }
                );
                myarticle.Detail.TryAddOrUpdate(
                    "en",
                    new Detail()
                    {
                        Title = "TesttitleEN" + i,
                        BaseText = "testtextEN " + i,
                        Language = "en",
                        AdditionalText = "additionaltexten" + i,
                    }
                );

                myarticle.HasLanguage = new List<string>() { "de", "it", "en" };

                myarticle.LicenseInfo = new LicenseInfo()
                {
                    Author = "",
                    License = "CC0",
                    ClosedData = false,
                    LicenseHolder = "https://noi.bz.it",
                };

                myarticle.ContactInfos.TryAddOrUpdate(
                    "de",
                    new ContactInfos()
                    {
                        Email = "community@noi.bz.it",
                        LogoUrl = "https://databrowser.opendatahub.com/icons/NOI.png",
                        Language = "de",
                        CompanyName = "NOI Techpark",
                    }
                );
                myarticle.ContactInfos.TryAddOrUpdate(
                    "it",
                    new ContactInfos()
                    {
                        Email = "community@noi.bz.it",
                        LogoUrl = "https://databrowser.opendatahub.com/icons/NOI.png",
                        Language = "it",
                        CompanyName = "NOI Techpark",
                    }
                );
                myarticle.ContactInfos.TryAddOrUpdate(
                    "en",
                    new ContactInfos()
                    {
                        Email = "community@noi.bz.it",
                        LogoUrl = "https://databrowser.opendatahub.com/icons/NOI.png",
                        Language = "en",
                        CompanyName = "NOI Techpark",
                    }
                );

                myarticle.ArticleDate = DateTime.Now.Date.AddDays(i);

                if (i % 5 == 0)
                {
                    myarticle.ArticleDateTo = DateTime.Now.Date.AddMonths(i);
                }
                else
                    myarticle.ArticleDateTo = DateTime.MaxValue;

                myarticle.SmgActive = true;
                myarticle.Source = "noi";

                if (i % 3 == 0)
                {
                    myarticle.SmgTags = new List<string>() { "important" };
                }

                var pgcrudresult = await QueryFactory.UpsertData<ArticlesLinked>(
                    myarticle,
                    new DataInfo("articles", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("article.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                if (pgcrudresult.created != null)
                    crudcount = crudcount + pgcrudresult.created.Value;
            }

            return crudcount;
        }

        #endregion

        #region Weather

        public async Task<int> UpdateAllWeatherHistoryWithMetainfo()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("weatherdatahistory");

            var data = await query.GetObjectListAsync<WeatherHistoryLinked>();
            int i = 0;

            foreach (var weatherhistory in data)
            {
                //Setting ID
                if (weatherhistory.Id == null)
                    weatherhistory.Id = weatherhistory.Weather["de"].Id.ToString();

                //Get MetaInfo
                weatherhistory._Meta = MetadataHelper.GetMetadataobject<WeatherHistoryLinked>(
                    weatherhistory
                );

                //Setting MetaInfo
                weatherhistory._Meta.Reduced = false;

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("weatherdatahistory")
                    .Where("id", weatherhistory.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = weatherhistory.Id,
                            data = new JsonRaw(weatherhistory),
                        }
                    );

                i++;
            }

            return i;
        }

        #endregion

        #region Accommodation

        public async Task<int> AccommodationRoomModify()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("accommodationrooms");

            var accorooms = await query.GetObjectListAsync<AccommodationRoomLinked>();
            int i = 0;

            foreach (var accoroom in accorooms)
            {
                if (
                    accoroom.PublishedOn != null
                    && accoroom.PublishedOn.Count == 2
                    && accoroom.PublishedOn.FirstOrDefault() == "idm-marketplace"
                )
                {
                    accoroom.PublishedOn = new List<string>()
                    {
                        "suedtirol.info",
                        "idm-marketplace",
                    };

                    //Save tp DB
                    var queryresult = await QueryFactory
                        .Query("accommodationrooms")
                        .Where("id", accoroom.Id)
                        .UpdateAsync(
                            new JsonBData() { id = accoroom.Id, data = new JsonRaw(accoroom) }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> AccommodationModify(List<string> idlist, bool trim)
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("accommodations")
                .WhereIn("id", idlist);

            var accos = await query.GetObjectListAsync<AccommodationLinked>();
            int i = 0;

            foreach (var acco in accos)
            {
                if (trim)
                {
                    acco.AccoDetail["de"].Name = acco.AccoDetail["de"].Name.Trim();
                }
                else
                {
                    acco.AccoDetail["de"].Name = acco.AccoDetail["de"].Name + " ";
                }

                //Save tp DB
                var queryresult = await QueryFactory
                    .Query("accommodations")
                    .Where("id", acco.Id)
                    .UpdateAsync(new JsonBData() { id = acco.Id, data = new JsonRaw(acco) });

                i++;
            }

            return i;
        }

        public async Task<int> AccommodationModifyToV2(List<string>? idlist)
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("accommodations")
                .When(idlist != null, x => x.WhereIn("id", idlist));

            var accos = await query.GetObjectListAsync<AccommodationLinked>();
            int i = 0;

            foreach (var acco in accos)
            {
                var accov2 = new AccommodationV2();

                accov2.AccoBookingChannel = acco.AccoBookingChannel;
                accov2.AccoCategoryId = acco.AccoCategoryId;
                accov2.AccoDetail = acco.AccoDetail;
                accov2.AccoHGVInfo = acco.AccoHGVInfo;
                accov2.AccoOverview = acco.AccoOverview;

                var accoproperties = new AccoProperties();
                accoproperties.HasApartment = acco.HasApartment;
                accoproperties.HasRoom = acco.HasRoom;
                accoproperties.IsAccommodation = acco.IsAccommodation;
                accoproperties.IsBookable = acco.IsBookable;
                accoproperties.IsCamping = acco.IsCamping;
                accoproperties.IsGastronomy = acco.IsGastronomy;
                accoproperties.TVMember = acco.TVMember;

                accov2.AccoProperties = accoproperties;
                accov2.AccoRoomInfo = acco.AccoRoomInfo;
                accov2.AccoTypeId = acco.AccoTypeId;
                accov2.Active = acco.Active;
                accov2.BadgeIds = acco.BadgeIds;
                accov2.BoardIds = acco.BoardIds;

                //Todo fill tagids and tags?
                //accov2.TagIds =

                accov2.DistanceInfo = acco.DistanceInfo;
                accov2.DistrictId = acco.DistrictId;
                accov2.Features = acco.Features;
                accov2.FirstImport = acco.FirstImport;
                //todo hide this
                accov2.GastronomyId = acco.GastronomyId;
                accov2.GpsInfo = acco.GpsInfo;
                accov2.HasLanguage = acco.HasLanguage;

                //TODO Hide this
                accov2.HgvId = acco.HgvId;
                accov2.Id = acco.Id;
                accov2.ImageGallery = acco.ImageGallery;
                accov2.IndependentData = acco.IndependentData;
                accov2.LastChange = acco.LastChange;
                accov2.LicenseInfo = acco.LicenseInfo;
                accov2.LocationInfo = acco.LocationInfo;

                //TODO Hide this
                accov2.MainLanguage = acco.MainLanguage;

                accov2.Mapping = acco.Mapping;
                accov2.MarketingGroupIds = acco.MarketingGroupIds;
                accov2.MssResponseShort = acco.MssResponseShort;

                //TODO Hide this
                accov2.PublishedOn = acco.PublishedOn;

                accov2.Representation = acco.Representation;

                Review review = new Review();
                review.ReviewId = acco.TrustYouID;
                review.Results = acco.TrustYouResults;
                review.Provider = "trustyou";
                review.Active = acco.TrustYouActive;
                review.Score = acco.TrustYouScore;
                review.StateInteger = acco.TrustYouState;

                if (accov2.Review == null)
                    accov2.Review = new Dictionary<string, DataModel.Review>();

                if (!String.IsNullOrEmpty(acco.TrustYouID))
                    accov2.Review.TryAddOrUpdate("trustyou", review);

                accov2.Shortname = acco.Shortname;
                accov2.SmgActive = acco.SmgActive;
                accov2.SmgTags = acco.SmgTags;
                accov2.Source = acco.Source;
                accov2.SpecialFeaturesIds = acco.SpecialFeaturesIds;
                accov2.ThemeIds = acco.ThemeIds;
                accov2.TourismVereinId = acco.TourismVereinId;
                accov2._Meta = acco._Meta;

                //TODO Fill
                //accov2.OperationSchedule;
                //accov2.TagIds;
                //accov2.Tags;
                //accov2.RatePlan;

                //Save tp DB
                var queryresult = await QueryFactory
                    .Query("accommodations")
                    .Where("id", accov2.Id)
                    .UpdateAsync(new JsonBData() { id = accov2.Id, data = new JsonRaw(accov2) });

                i++;
            }

            return i;
        }

        #endregion

        #region ODHActivityPoi

        //public async Task<int> UpdateAllODHActivityPoiOldTags(string source)
        //{
        //    //Load all data from PG and resave
        //    var query = QueryFactory
        //        .Query()
        //        .SelectRaw("data")
        //        .From("smgpois")
        //        .Where("gen_source", source);

        //    var data = await query.GetObjectListAsync<ODHActivityPoiOld>();
        //    int i = 0;

        //    foreach (var stapoi in data)
        //    {
        //        if (stapoi.Tags != null)
        //        {
        //            //CopyClassHelper.CopyPropertyValues
        //            var tags = stapoi.Tags;

        //            stapoi.Tags = null;

        //            var stapoiv2 = (ODHActivityPoiLinked)stapoi;

        //            stapoiv2.Tags = new List<Tags>();
        //            foreach (var tagdict in tags)
        //            {
        //                foreach (var tagvalue in tagdict.Value)
        //                {
        //                    stapoiv2.Tags.Add(tagvalue);
        //                }
        //            }

        //            //Save tp DB
        //            //TODO CHECK IF THIS WORKS
        //            var queryresult = await QueryFactory
        //                .Query("smgpois")
        //                .Where("id", stapoiv2.Id)
        //                .UpdateAsync(
        //                    new JsonBData()
        //                    {
        //                        id = stapoiv2.Id?.ToLower() ?? "",
        //                        data = new JsonRaw(stapoiv2),
        //                    }
        //                );

        //            i++;
        //        }
        //    }

        //    return i;
        //}

        public async Task<int> UpdateAllODHActivityPoiTagIds(
            string? id,
            bool? forceupdate,
            int? takefirstn
        )
        {
            //Load all data from PG and resave TODO filter only where TagIds = null
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("smgpois")
                .When(forceupdate != true, x => x.WhereRaw($"data#>>'\\{{TagIds\\}}' IS NULL"))
                .When(!String.IsNullOrEmpty(id), x => x.Where("id", id))
                .When(takefirstn != null, x => x.Take(takefirstn.Value));

            var data = await query.GetObjectListAsync<ODHActivityPoiLinked>();
            int i = 0;

            foreach (var poi in data)
            {
                if (poi.TagIds != null && poi.TagIds.Count > 0)
                    poi.TagIds = poi.TagIds.Distinct().ToList();

                //Update the TagIds
                await GenericTaggingHelper.AddTagIdsToODHActivityPoi(
                    poi,
                    await GenericTaggingHelper.GetAllGenericTagsfromJson(settings.JsonConfig.Jsondir)
                );

                //Ensure LTSTagIds are into TagIds
                if (poi.LTSTags != null && poi.LTSTags.Count > 0)
                {
                    foreach (var ltstag in poi.LTSTags)
                    {
                        if (!poi.TagIds.Contains(ltstag.LTSRID))
                            poi.TagIds.Add(ltstag.LTSRID);
                    }
                }

                //Recreate Tags
                await poi.UpdateTagsExtension(QueryFactory);

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("smgpois")
                    .Where("id", poi.Id)
                    .UpdateAsync(new JsonBData() { id = poi.Id, data = new JsonRaw(poi) });

                i++;
            }

            return i;
        }

        public async Task<int> UpdateAllSTAVendingpoints()
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("smgpois")
                .Where("gen_source", "sta");

            var data = await query.GetObjectListAsync<ODHActivityPoiLinked>();
            int i = 0;

            foreach (var stapoi in data)
            {
                //Setting MetaInfo
                stapoi._Meta.Reduced = false;
                stapoi.Source = "sta";

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("smgpois")
                    .Where("id", stapoi.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = stapoi.Id?.ToLower() ?? "",
                            data = new JsonRaw(stapoi),
                        }
                    );

                i++;
            }

            return i;
        }

        //public async Task<int> UpdateAllSTAVendingpointsAdditionalProps()
        //{
        //    //Load all data from PG and resave
        //    var query = QueryFactory
        //        .Query()
        //        .SelectRaw("data")
        //        .From("smgpois")
        //        .Where("gen_source", "sta");

        //    var data = await query.GetObjectListAsync<ODHActivityPoiLinked>();
        //    int i = 0;

        //    foreach (var stapoi in data)
        //    {
        //        //Setting MetaInfo
        //        stapoi._Meta.Reduced = false;
        //        stapoi.Source = "sta";

        //        if (stapoi.SyncSourceInterface == "gtfsapi")
        //            stapoi.AdditionalProperties = new Dictionary<string, dynamic>();
        //        else
        //            AdditionalPropertiesHelper.FillStaVendingPointAdditionalProperties(stapoi);

        //        //Save tp DB
        //        //TODO CHECK IF THIS WORKS
        //        var queryresult = await QueryFactory
        //            .Query("smgpois")
        //            .Where("id", stapoi.Id)
        //            .UpdateAsync(
        //                new JsonBData()
        //                {
        //                    id = stapoi.Id,
        //                    data = new JsonRaw(stapoi),
        //                }
        //            );

        //        i++;
        //    }

        //    return i;
        //}

        public async Task<int> AddPublishedOnStatoODHActivityPoi(string xmlconfig)
        {


            //string select = $"data->>'Id' as \"Id\", data->'Detail'->'{language}'->>'Title' AS \"Detail.{language}.Title\", data->'ContactInfos'->'{language}'->>'City' AS \"ContactInfos.{language}.City\"";
            //string select =
            //    $"data->>'Id' as \"Id\", data->'Detail'->'{language}'->>'Title' AS \"Detail.{language}.Title\", data->'LocationInfo'->'MunicipalityInfo'->'Name'->>'{language}' AS \"ContactInfos.{language}.City\"";

            //string orderby = "data ->>'Shortname' ASC";
            //List<string> fieldselectorlist = new List<string>() { "Id", "Detail." + language + ".Title", "ContactInfos." + language + ".City" };

            var categoriestoretrieve = GetSTACategoriesToFilter(xmlconfig);

            var query = QueryFactory
                .Query()
                .Select("data")
                .From("smgpois")
                .ODHActivityPoiWhereExpression(
                    idlist: new List<string>(),
                    typelist: new List<string>(),
                    subtypelist: new List<string>(),
                    level3typelist: new List<string>(),
                    smgtaglist: categoriestoretrieve,
                    smgtaglistand: new List<string>(),
                    districtlist: new List<string>(),
                    municipalitylist: new List<string>(),
                    tourismvereinlist: new List<string>(),
                    regionlist: new List<string>(),
                    arealist: new List<string>(),
                    sourcelist: new List<string>(),
                    languagelist: new List<string>(),
                    highlight: null,
                    activefilter: true,
                    smgactivefilter: null,
                    categorycodeslist: new List<string>(),
                    dishcodeslist: new List<string>(),
                    ceremonycodeslist: new List<string>(),
                    facilitycodeslist: new List<string>(),
                    activitytypelist: new List<string>(),
                    poitypelist: new List<string>(),
                    difficultylist: new List<string>(),
                    distance: false,
                    distancemin: 0,
                    distancemax: 0,
                    duration: false,
                    durationmin: 0,
                    durationmax: 0,
                    altitude: false,
                    altitudemin: 0,
                    altitudemax: 0,
                    hasimage: null,
                    tagdict: null,
                    publishedonlist: new List<string>(),
                    searchfilter: null,
                    language: null,
                    lastchange: null,
                    additionalfilter: null,
                    userroles: new List<string>() { "STA" }
                );

            var data = await query.GetObjectSingleAsync<ODHActivityPoiLinked>();

            return 0;

        }

        public static List<string> GetSTACategoriesToFilter(string xmldir)
        {
            List<string> categories = new List<string>();

            var staconfig = XDocument.Load(xmldir + "STACategories.xml");

            categories.AddRange(
                staconfig
                    .Root?.Element("ODHActivityPois")
                    ?.Element("Categories")
                    ?.Elements("Item")
                    ?.Select(x => x.Value)
                    ?.ToList() ?? new List<string>()
            );
            categories.AddRange(
                staconfig
                    .Root?.Element("ODHActivityPois")
                    ?.Element("SubCategories")
                    ?.Elements("Item")
                    ?.Select(x => x.Value)
                    ?.ToList() ?? new List<string>()
            );
            categories.AddRange(
                staconfig
                    .Root?.Element("ODHActivityPois")
                    ?.Element("PoiCategories")
                    ?.Elements("Item")
                    ?.Select(x => x.Value)
                    ?.ToList() ?? new List<string>()
            );

            return categories;
        }


        public async Task<int> CleanODHActivityPoiNullTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("smgpois")
                .WhereRaw("data->'TagIds' @> '\\[null\\]'::jsonb")
                .Where("gen_source", "lts")
                .FilterReducedDataByRoles(new List<string>() { "IDM" });

            var data = await query.GetObjectListAsync<ODHActivityPoiLinked>();
            int i = 0;

            foreach (var stapoi in data)
            {
                bool save = false;

                if (stapoi.TagIds != null)
                {
                    if (stapoi.TagIds.Contains(null))
                    {
                        stapoi.TagIds.Remove(null);
                        save = true;
                    }


                    if (save)
                    {
                        //Save tp DB
                        //TODO CHECK IF THIS WORKS
                        var queryresult = await QueryFactory
                            .Query("smgpois")
                            .Where("id", stapoi.Id)
                            .UpdateAsync(
                                new JsonBData()
                                {
                                    id = stapoi.Id,
                                    data = new JsonRaw(stapoi),
                                }
                            );

                        i++;

                    }

                }
            }

            return i;
        }


        #endregion

        #region EventShort

        public async Task<int> CleanEventShortstEventDocumentField()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data.Where(x => x.Documents != null))
            {
                bool resave = false;

                List<string> keystoremove = new List<string>();

                foreach (var kvp in eventshort.Documents)
                {
                    if (kvp.Value == null || kvp.Value.Count == 0)
                    {
                        keystoremove.Add(kvp.Key);
                        resave = true;
                    }
                }
                foreach (string key in keystoremove)
                {
                    eventshort.Documents.Remove(key);
                }

                if (resave)
                {
                    //Save tp DB
                    //TODO CHECK IF THIS WORKS
                    var queryresult = await QueryFactory
                        .Query("eventeuracnoi")
                        .Where("id", eventshort.Id)
                        //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = eventshort.Id?.ToLower() ?? "",
                                data = new JsonRaw(eventshort),
                            }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortBrokenLinks()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                bool resave = false;

                if (eventshort.ImageGallery != null && eventshort.ImageGallery.Count > 0)
                {
                    //ImageGallery link
                    foreach (var image in eventshort.ImageGallery)
                    {
                        //https://tourism.opendatahub.com/imageresizer/ImageHandler.ashx?src=images/eventshort/

                        if (
                            image.ImageUrl.Contains(
                                "imageresizer/ImageHandler.ashx?src=images/eventshort/"
                            )
                        )
                        {
                            if (image.ImageUrl.StartsWith("https"))
                                image.ImageUrl = image.ImageUrl.Replace(
                                    "https://tourism.opendatahub.com/imageresizer/ImageHandler.ashx?src=images/eventshort/eventshort/",
                                    "https://tourism.images.opendatahub.com/api/Image/GetImage?imageurl="
                                );
                            else
                                image.ImageUrl = image.ImageUrl.Replace(
                                    "http://tourism.opendatahub.com/imageresizer/ImageHandler.ashx?src=images/eventshort/eventshort/",
                                    "https://tourism.images.opendatahub.com/api/Image/GetImage?imageurl="
                                );

                            resave = true;
                        }
                    }
                }

                if (eventshort.EventDocument != null && eventshort.EventDocument.Count > 0)
                {
                    //EventDocument link
                    foreach (var doc in eventshort.EventDocument)
                    {
                        if (doc.DocumentURL.Contains("imageresizer/images/eventshort/pdf/"))
                        {
                            if (doc.DocumentURL.StartsWith("https"))
                                doc.DocumentURL = doc.DocumentURL.Replace(
                                    "https://tourism.opendatahub.com/imageresizer/images/eventshort/pdf/",
                                    "https://tourism.images.opendatahub.com/api/File/GetFile/"
                                );
                            else
                                doc.DocumentURL = doc.DocumentURL.Replace(
                                    "http://tourism.opendatahub.com/imageresizer/images/eventshort/pdf/",
                                    "https://tourism.images.opendatahub.com/api/File/GetFile/"
                                );

                            resave = true;
                        }
                    }
                }

                if (resave)
                {
                    //Save tp DB
                    var queryresult = await QueryFactory
                        .Query("eventeuracnoi")
                        .Where("id", eventshort.Id)
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = eventshort.Id?.ToLower() ?? "",
                                data = new JsonRaw(eventshort),
                            }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortPublisherInfo(string id)
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi").When(id != "all", x => x.Where("id", id));

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                PublishedOnHelper.CreatePublishedOnList<EventShortLinked>(eventshort);

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortstEventDocumentField()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                var save = false;

                if (eventshort.EventDocument != null && eventshort.EventDocument.Count > 0)
                {
                    var eventshortdocsde = eventshort
                        .EventDocument.Where(x => x.Language == "de")
                        .Select(x => new Document
                        {
                            Language = x.Language,
                            DocumentName = "",
                            DocumentURL = x.DocumentURL,
                        })
                        .ToList();
                    if (eventshortdocsde != null && eventshortdocsde.Count > 0)
                    {
                        save = true;
                        eventshort.Documents.TryAddOrUpdate("de", eventshortdocsde);
                    }

                    var eventshortdocsit = eventshort
                        .EventDocument.Where(x => x.Language == "it")
                        .Select(x => new Document
                        {
                            Language = x.Language,
                            DocumentName = "",
                            DocumentURL = x.DocumentURL,
                        })
                        .ToList();
                    if (eventshortdocsit != null && eventshortdocsit.Count > 0)
                    {
                        save = true;
                        eventshort.Documents.TryAddOrUpdate("it", eventshortdocsit);
                    }

                    var eventshortdocsen = eventshort
                        .EventDocument.Where(x => x.Language == "en")
                        .Select(x => new Document
                        {
                            Language = x.Language,
                            DocumentName = "",
                            DocumentURL = x.DocumentURL,
                        })
                        .ToList();
                    if (eventshortdocsen != null && eventshortdocsen.Count > 0)
                    {
                        save = true;
                        eventshort.Documents.TryAddOrUpdate("en", eventshortdocsen);
                    }
                }

                if (save)
                {
                    //Save tp DB
                    //TODO CHECK IF THIS WORKS
                    var queryresult = await QueryFactory
                        .Query("eventeuracnoi")
                        .Where("id", eventshort.Id)
                        //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = eventshort.Id?.ToLower() ?? "",
                                data = new JsonRaw(eventshort),
                            }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortstActiveTodayField()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            //foreach (var eventshort in data)
            //{
            //    if (eventshort.Display1 == "Y")
            //        eventshort.ActiveToday = true;
            //    if (eventshort.Display1 == "N")
            //        eventshort.ActiveToday = false;

            //    //Save tp DB
            //    //TODO CHECK IF THIS WORKS
            //    var queryresult = await QueryFactory.Query("eventeuracnoi").Where("id", eventshort.Id)
            //        //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
            //        .UpdateAsync(new JsonBData() { id = eventshort.Id?.ToLower() ?? "", data = new JsonRaw(eventshort) });

            //    i++;
            //}

            return i;
        }

        public async Task<int> UpdateAllEventShortstonewDataModelV2()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                if (!String.IsNullOrEmpty(eventshort.EventTextDE))
                    eventshort.EventText.TryAddOrUpdate("de", eventshort.EventTextDE);
                //Beschreibung IT
                if (!String.IsNullOrEmpty(eventshort.EventTextIT))
                    eventshort.EventText.TryAddOrUpdate("it", eventshort.EventTextIT);
                //Beschreibung EN
                if (!String.IsNullOrEmpty(eventshort.EventTextEN))
                    eventshort.EventText.TryAddOrUpdate("en", eventshort.EventTextEN);

                if (!String.IsNullOrEmpty(eventshort.EventDescriptionDE))
                    eventshort.EventTitle.TryAddOrUpdate("de", eventshort.EventDescriptionDE);
                //Beschreibung IT
                if (!String.IsNullOrEmpty(eventshort.EventDescriptionIT))
                    eventshort.EventTitle.TryAddOrUpdate("it", eventshort.EventDescriptionIT);
                //Beschreibung EN
                if (!String.IsNullOrEmpty(eventshort.EventDescriptionEN))
                    eventshort.EventTitle.TryAddOrUpdate("en", eventshort.EventDescriptionEN);

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortstonewDataModel()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                if (eventshort.LastChange == null)
                    eventshort.LastChange = eventshort.ChangedOn;

                //Setting MetaInfo
                eventshort._Meta = MetadataHelper.GetMetadataobject<EventShortLinked>(
                    eventshort,
                    MetadataHelper.GetMetadataforEventShort
                );
                eventshort._Meta.LastUpdate = eventshort.LastChange;

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortstActiveFieldToTrue()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                eventshort.Active = true;

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortstHasLanguage()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                eventshort.CheckMyInsertedLanguages();

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> FillEventShortTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            //Load all eventshortdata from PG
            var queryeventshorttypes = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("eventshorttypes");

            var eventshorttypes = await queryeventshorttypes.GetObjectListAsync<SmgPoiTypes>();

            foreach (var eventshort in data)
            {
                if (
                    (eventshort.CustomTagging != null && eventshort.CustomTagging.Count > 0)
                    || (
                        eventshort.TechnologyFields != null && eventshort.TechnologyFields.Count > 0
                    )
                )
                {
                    if (eventshort.TagIds == null)
                        eventshort.TagIds = new List<string>();

                    //TODO TRANSFORM KEYS used in CustomTagging and TechnologyFields to IDs!


                    //Add CustomTagging + Technologyfields to Tags
                    foreach (var tag in eventshort.CustomTagging ?? new List<string>())
                    {
                        if (!String.IsNullOrEmpty(tag))
                        {
                            //Search by KEy
                            var toadd = eventshorttypes.Where(x => x.Key == tag).FirstOrDefault();
                            if (toadd != null)
                            {
                                if (!eventshort.TagIds.Contains(toadd.Id))
                                {
                                    eventshort.TagIds.Add(toadd.Id);
                                }
                            }
                        }
                    }
                    foreach (var technofields in eventshort.TechnologyFields ?? new List<string>())
                    {
                        if (!String.IsNullOrEmpty(technofields))
                        {
                            //Search by KEy
                            var toadd = eventshorttypes
                                .Where(x => x.Key == technofields)
                                .FirstOrDefault();
                            if (toadd != null)
                            {
                                if (!eventshort.TagIds.Contains(toadd.Id))
                                {
                                    eventshort.TagIds.Add(toadd.Id);
                                }
                            }
                        }
                    }

                    //Populate Tags (Id/Source/Type)
                    await eventshort.UpdateTagsExtension(QueryFactory);

                    //Save tp DB
                    var queryresult = await QueryFactory
                        .Query("eventeuracnoi")
                        .Where("id", eventshort.Id)
                        //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = eventshort.Id?.ToLower() ?? "",
                                data = new JsonRaw(eventshort),
                            }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> ResaveEventShortWithTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {
                if (
                    eventshort.TagIds != null
                    && eventshort.TagIds.Count != eventshort.TagIds.Distinct().Count()
                )
                {
                    eventshort.TagIds = eventshort.TagIds.Distinct().ToList();
                }

                //Save tp DB
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> UpdateAllEventShortsDetailDataModel()
        {
            //Load all data from PG and resave with Detail Object
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            foreach (var eventshort in data)
            {

                eventshort.Detail = new Dictionary<string, Detail>();

                foreach (var eventtitle in eventshort.EventTitle)
                {
                    Detail detail = new Detail();
                    detail.Language = eventtitle.Key;
                    detail.Title = eventtitle.Value;
                    eventshort.Detail.TryAddOrUpdate(eventtitle.Key, detail);
                }

                foreach (var eventtext in eventshort.EventText)
                {
                    Detail detail = new Detail();
                    if (eventshort.Detail.ContainsKey(eventtext.Key))
                        detail = eventshort.Detail[eventtext.Key];

                    detail.Language = eventtext.Key;
                    detail.BaseText = eventtext.Value;
                    eventshort.Detail.TryAddOrUpdate(eventtext.Key, detail);
                }


                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("eventeuracnoi")
                    .Where("id", eventshort.Id)
                    //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = eventshort.Id?.ToLower() ?? "",
                            data = new JsonRaw(eventshort),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> SaveEventShortsToEvents(string idlist, string lastchange)
        {
            //Load all data from PG and resave with Detail Object
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi")
                .IdIlikeFilter(!String.IsNullOrEmpty(idlist) ? idlist.Split(",") : new List<string>() { })
                .SourceFilter_GeneratedColumn(new List<string>() { "noi", "ebms", "eurac", "unibz", "nobis" })
                .LastChangedFilter_GeneratedColumn(lastchange);

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            var total = data.Count();

            foreach (var eventshort in data)
            {
                var eventv1 = EventEventShortConverter.ConvertEventShortToEventByType(eventshort, false, null, false).FirstOrDefault();

                if (eventv1 != null)
                {
                    //Check if present
                    var datapresent = await QueryFactory
                        .Query("events")
                        .Select("data")
                        .Where("id", eventv1.Id)
                        .FirstOrDefaultAsync<JsonRaw>();

                    if (datapresent != null)
                    {
                        //Save tp DB
                        //TODO CHECK IF THIS WORKS
                        var queryresult = await QueryFactory
                        .Query("events")
                        .Where("id", eventv1.Id)
                        //.UpdateAsync(new JsonBData() { id = eventshort.Id.ToLower(), data = new JsonRaw(eventshort) });
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = eventv1.Id?.ToLower() ?? "",
                                data = new JsonRaw(eventv1)
                            }
                         );

                        i += queryresult;
                    }
                    else
                    {
                        //Update to DB                        
                        var queryresult = await QueryFactory
                            .Query("events")
                            .InsertAsync(
                                new JsonBData()
                                {
                                    id = eventv1.Id?.ToLower(),
                                    data = new JsonRaw(eventv1)
                                }
                        );

                        i += queryresult;
                    }
                }
            }

            return i;
        }

        public async Task<int> SaveEventShortsToVenues()
        {
            //Load all data from PG and resave with Detail Object
            var query = QueryFactory
                .Query()
                .SelectRaw("data").From("eventeuracnoi")
                .SourceFilter_GeneratedColumn(new List<string>() { "noi", "ebms", "eurac", "unibz", "nobis" });

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            var venuelist = EventEventShortConverter.ConvertEventShortsToVenueList(data);

            var total = data.Count();

            foreach (var venue in venuelist)
            {                
                if (venue != null)
                {
                    //Check if present
                    var datapresent = await QueryFactory
                        .Query("venues")
                        .Select("data")
                        .Where("id", venue.Id)
                        .GetObjectSingleAsync<VenueV2>();

                    if (datapresent != null)
                    {
                        //preservce Mapping, Shortname and Detail                        
                        venue.Mapping = datapresent.Mapping;
                        venue.Detail = datapresent.Detail;
                        venue.Shortname = datapresent.Shortname;
                        venue.ContactInfos = datapresent.ContactInfos;
                        venue.GpsInfo = datapresent.GpsInfo;
                        venue.ImageGallery = datapresent.ImageGallery;
                        venue.Source = datapresent.Source;
                        venue.TagIds = datapresent.TagIds;
                        venue.Tags = datapresent.Tags;
                        venue.HasLanguage = datapresent.HasLanguage;
                        venue._Meta = datapresent._Meta;
                        venue.Active = datapresent.Active;
                        venue.DistanceInfo = datapresent.DistanceInfo;
                        //venue.DistrictId = datapresent.DistrictId;
                        venue.LocationInfo = datapresent.LocationInfo;
                        venue.OperationSchedule = datapresent.OperationSchedule;
                        venue.PublishedOn = datapresent.PublishedOn;
                        venue.FirstImport = datapresent.FirstImport;
                        venue.LicenseInfo = datapresent.LicenseInfo;
                        venue.RelatedContent = datapresent.RelatedContent;
                        venue.AdditionalProperties = datapresent.AdditionalProperties;                        

                        //Update to DB                        
                        var queryresult = await QueryFactory
                            .Query("venues")
                            .Where("id", venue.Id)
                            .UpdateAsync(
                                new JsonBData()
                                {
                                    id = venue.Id?.ToLower() ?? "",
                                    data = new JsonRaw(venue)
                                }
                        );

                        i += queryresult;
                    }
                    else
                    {


                        //Update to DB                        
                        var queryresult = await QueryFactory
                            .Query("venues")
                            .InsertAsync(
                                new JsonBData()
                                {
                                    id = venue.Id?.ToLower(),
                                    data = new JsonRaw(venue)
                                }
                        );

                        i += queryresult;
                    }                        
                }
            }

            return i;
        }

        public async Task<int> FillEventVideoUrlToEvents()
        {
            //Load all EventShorts that have a VideoUrl set
            var query = QueryFactory.Query().SelectRaw("data").From("eventeuracnoi");

            var data = await query.GetObjectListAsync<EventShortLinked>();
            int i = 0;

            var eventshortswithvideo = data.Where(x => !String.IsNullOrEmpty(x.VideoUrl)).ToList();

            foreach (var eventshort in eventshortswithvideo)
            {
                //The Event Id is built as "urn:event:<source>:<eventshort id without the 'eventshort-' prefix>"
                //(see EventEventShortConverter), so a suffix match is enough to find the corresponding Event
                var eventidsuffix = eventshort.Id.Replace("eventshort-", "");

                var eventdata = await QueryFactory
                    .Query("events")
                    .Select("data")
                    .WhereRaw("id ILIKE $$", "%" + eventidsuffix)
                    .GetObjectSingleAsync<EventLinked>();

                if (eventdata == null)
                    continue;

                if (eventdata.VideoItems == null)
                    eventdata.VideoItems = new Dictionary<string, ICollection<VideoItems>>();

                var languages =
                    eventshort.HasLanguage != null && eventshort.HasLanguage.Count > 0
                        ? eventshort.HasLanguage
                        : new List<string>() { "de", "it", "en" };

                foreach (var language in languages)
                {
                    var videoitem = new VideoItems() { Url = eventshort.VideoUrl, Language = language, Active = true };

                    if (
                        eventdata.VideoItems.TryGetValue(language, out var existingvideoitems)
                        && existingvideoitems != null
                    )
                        existingvideoitems.Add(videoitem);
                    else
                        eventdata.VideoItems[language] = new List<VideoItems>() { videoitem };
                }

                var queryresult = await QueryFactory
                    .Query("events")
                    .Where("id", eventdata.Id.ToLower())
                    .UpdateAsync(
                        new JsonBData() { id = eventdata.Id.ToLower(), data = new JsonRaw(eventdata) }
                    );

                i += queryresult;
            }

            return i;
        }

        #endregion

        #region Event

        /// <summary>
        /// Recalculates LocationInfo (+ the dependent DistanceInfo) for the given ids of type T, the same
        /// way LTSApiEventImportHelper/LTSApiPoiImportHelper do it on import
        /// (LocationInfoHelper.UpdateLocationInfoExtension / UpdateDistanceCalculation), and saves the
        /// result. table/reduced-id-suffix are resolved from the odhtype string via ODHTypeHelper - the
        /// suffix is uppercase "_REDUCED" for every type except "odhactivitypoi", which uses lowercase
        /// "_reduced" (matches the casing convention already used elsewhere for smgpois ids).
        /// Restricted at query level to LTS opendata ("reduced") data only (gen_source = "lts" AND
        /// gen_reduced = true), since that's the only Source/flag combination this was reported broken for;
        /// ids not matching that (or not found) are skipped and reported as failed. Entities that already
        /// have a LocationInfo.DistrictInfo.Id are left untouched (silently skipped, not counted as updated
        /// or failed) rather than recalculated. Of the remaining ones, only those where recalculation
        /// actually produced a different LocationInfo get saved (and counted as updated) - a no-op
        /// recalculation is silently skipped, not written to DB.
        /// </summary>
        public async Task<Tuple<int, string>> RecalculateLocationInfo<T>(string type, List<string> idlist)
            where T : IIdentifiable, IHasLocationInfoLinked, IDistanceInfoAware
        {
            var table = ODHTypeHelper.TranslateTypeString2Table(type);
            var reducedsuffix = type == "odhactivitypoi" ? "_reduced" : "_REDUCED";

            int i = 0;
            List<string> failed = new List<string>();

            foreach (var id in idlist)
            {
                var reducedid = id + reducedsuffix;

                var entitydata = await QueryFactory
                    .Query(table)
                    .Select("data")
                    .Where("id", reducedid)
                    .Where("gen_source", "lts")
                    .Where("gen_reduced", true)
                    .GetObjectSingleAsync<T>();

                if (entitydata == null)
                {
                    failed.Add(id);
                    continue;
                }

                //Don't touch it if a DistrictInfo is already set - only fix the ones missing it
                if (!String.IsNullOrEmpty(entitydata.LocationInfo?.DistrictInfo?.Id))
                    continue;

                //Snapshot as a string BEFORE recalculating: UpdateLocationInfo (called internally by
                //UpdateLocationInfoExtension for entities that already have partial LocationInfo) reuses and
                //mutates the same RegionInfo/TvInfo/MunicipalityInfo/DistrictInfo/AreaInfo object instances
                //in place, so keeping a reference to entitydata.LocationInfo and serializing it afterwards
                //would already reflect those mutations - not a true "before" snapshot.
                var oldlocationinfojson = JsonConvert.SerializeObject(entitydata.LocationInfo);

                //Recalculate LocationInfo the same way the LTS importers do on import
                entitydata.LocationInfo = await entitydata.UpdateLocationInfoExtension(QueryFactory);

                //Only save if the recalculation actually produced a different LocationInfo
                if (oldlocationinfojson == JsonConvert.SerializeObject(entitydata.LocationInfo))
                    continue;

                //DistanceCalculation depends on the (now recalculated) LocationInfo
                await entitydata.UpdateDistanceCalculation(QueryFactory);

                //Note: the DB row id carries the reduced suffix, but the Id inside the stored JSON stays
                //the plain, non-suffixed id (same as the non-reduced object) - do not touch entitydata.Id.
                var queryresult = await QueryFactory
                    .Query(table)
                    .Where("id", reducedid)
                    .UpdateAsync(
                        new JsonBData() { id = reducedid, data = new JsonRaw(entitydata) }
                    );

                if (queryresult > 0)
                    i++;
                else
                    failed.Add(id);
            }

            return Tuple.Create(i, String.Join(",", failed));
        }

        #endregion

        #region Wine

        public async Task<int> UpdateAllWineHasLanguage()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("wines");

            var data = await query.GetObjectListAsync<WineLinked>();
            int i = 0;

            foreach (var wine in data)
            {
                wine.CheckMyInsertedLanguages(new List<string>() { "de", "it", "en" });

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("wines")
                    .Where("id", wine.Id)
                    .UpdateAsync(
                        new JsonBData() { id = wine.Id?.ToLower() ?? "", data = new JsonRaw(wine) }
                    );

                i++;
            }

            return i;
        }

        #endregion

        #region ODHTags

        public async Task<int> UpdateAllODHTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("smgtags");

            var data = await query.GetObjectListAsync<ODHTagLinked>();
            int i = 0;

            foreach (var odhtag in data)
            {
                //Setting LicenseInfo
                //Adding LicenseInfo to ODHTag (not present on sinfo instance)
                odhtag.LicenseInfo = Helper.LicenseHelper.GetLicenseInfoobject<ODHTagLinked>(
                    odhtag,
                    Helper.LicenseHelper.GetLicenseforODHTag
                );

                //Save tp DB
                //TODO CHECK IF THIS WORKS
                var queryresult = await QueryFactory
                    .Query("smgtags")
                    .Where("id", odhtag.Id)
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = odhtag.Id?.ToLower() ?? "",
                            data = new JsonRaw(odhtag),
                        }
                    );

                i++;
            }

            return i;
        }

        public async Task<Tuple<int, List<IDictionary<string, NotifierResponse>>>> RemoveODHTagsFromEntity<T>(string type, string table, string tagname, IOdhPushNotifier odhpushnotifier)
            where T : IIdentifiable, IPublishedOn
        {

            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From(table)
                .SmgTagFilterOr_GeneratedColumn(new List<string>() { tagname })
                .FilterReducedDataByRoles(new List<string>() { "IDM" });

            var list = await query.GetObjectListAsync<T>();

            int i = 0;
            List<IDictionary<string, NotifierResponse>> pushresults = new List<IDictionary<string, NotifierResponse>>();

            foreach (var jdata in list)
            {
                if (jdata is ISmgTags)
                {
                    bool update = false;
                    if ((jdata as ISmgTags).SmgTags != null && (jdata as ISmgTags).SmgTags.Contains(tagname))
                    {
                        update = true;
                        (jdata as ISmgTags).SmgTags.Remove(tagname);
                    }

                    if (update)
                    {
                        //Save tp DB                        
                        var queryresult = await QueryFactory
                            .Query(table)
                            .Where("id", jdata.Id)
                            .UpdateAsync(
                                new JsonBData()
                                {
                                    id = jdata.Id,
                                    data = new JsonRaw(jdata),
                                }
                            );

                        //Push Data if changed
                        //push modified data to all published Channels
                        var pushed = await ImportUtils.CheckIfObjectChangedAndPush(
                            odhpushnotifier,
                            new UpdateDetail() { id = jdata.Id, objectchanged = 1, comparedobjects = 1, updated = 1, pushchannels = jdata.PublishedOn },
                            jdata.Id,
                            type,
                            null,
                            type + ".custommodify.update"
                        );

                        if (pushed != null)
                            pushresults.Add(pushed);

                        i++;
                    }
                }
            }

            return Tuple.Create(i, pushresults);
        }


        #endregion

        #region UpdateHistory

        /// <summary>
        /// Loads all data of the given table and removes every UpdateHistory entry
        /// whose UpdateSource matches the passed value. Used to clean up wrong/legacy
        /// UpdateSource entries (e.g. after an importer url change).
        /// </summary>
        public async Task<Tuple<int, int>> RemoveUpdateSourceFromHistory<T>(
            string table,
            string updatesourcetoremove
        )
            where T : IIdentifiable, IMetaData
        {
            //Load all data from PG
            var query = QueryFactory.Query().SelectRaw("data").From(table);

            var list = await query.GetObjectListAsync<T>();

            int recordschecked = list.Count();
            int recordsmodified = 0;

            foreach (var entity in list)
            {
                var updatehistory = entity._Meta?.UpdateInfo?.UpdateHistory;

                if (updatehistory == null || updatehistory.Count == 0)
                    continue;

                var toremove = updatehistory
                    .Where(h => h.UpdateSource == updatesourcetoremove)
                    .ToList();

                if (toremove.Count == 0)
                    continue;

                foreach (var historyentry in toremove)
                    updatehistory.Remove(historyentry);

                //Save to DB
                var queryresult = await QueryFactory
                    .Query(table)
                    .Where("id", entity.Id)
                    .UpdateAsync(
                        new JsonBData() { id = entity.Id ?? "", data = new JsonRaw(entity) }
                    );

                recordsmodified++;
            }

            return Tuple.Create(recordschecked, recordsmodified);
        }

        #endregion

        #region Tags

        public async Task<int> ResaveTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("tags");

            var data = await query.GetObjectListAsync<TagLinked>();
            int i = 0;

            foreach (var tag in data)
            {
                tag._Meta.Type = "tag";

                //Save to DB
                var queryresult = await QueryFactory
                    .Query("tags")
                    .Where("id", tag.Id)
                    .UpdateAsync(
                        new JsonBData() { id = tag.Id?.ToLower() ?? "", data = new JsonRaw(tag) }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> TagSourceFix()
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("tags")
                .TagTypesFilter(new List<string>() { "ltscategory", "odhcategory" });

            var data = await query.GetObjectListAsync<TagLinked>();
            int i = 0;

            foreach (var tag in data)
            {
                var source = "idm";

                tag.Source = source;
                tag._Meta.Source = source;

                //Save to DB
                var queryresult = await QueryFactory
                    .Query("tags")
                    .Where("id", tag.Id)
                    .UpdateAsync(
                        new JsonBData() { id = tag.Id?.ToLower() ?? "", data = new JsonRaw(tag) }
                    );

                i++;
            }

            return i;
        }

        public async Task<int> TagTypesFix()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("tags");

            var data = await query.GetObjectListAsync<TagLinked>();
            int i = 0;

            foreach (var tag in data)
            {
                if (tag.Types != null && tag.Types.Count > 0)
                {
                    tag.Types = tag.Types.Select(x => x.ToLower()).ToList();

                    //Save to DB
                    var queryresult = await QueryFactory
                        .Query("tags")
                        .Where("id", tag.Id)
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = tag.Id?.ToLower() ?? "",
                                data = new JsonRaw(tag),
                            }
                        );

                    i++;
                }
            }

            return i;
        }

        public async Task<int> TagParentIdFix()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("tags")
                    .TagTypesFilter(new List<string>() { "ltscategory", "odhcategory" });


            var data = await query.GetObjectListAsync<TagLinked>();
            int i = 0;

            foreach (var tag in data)
            {
                if (tag.Mapping != null && tag.Mapping.ContainsKey("lts"))
                {
                    if (tag.Mapping["lts"].ContainsKey("parent_id"))
                    {
                        if (tag.LTSTaggingInfo != null && tag.LTSTaggingInfo.ParentLTSRID != null)
                        {
                            tag.Mapping["lts"]["parent_id"] = tag.LTSTaggingInfo.ParentLTSRID;

                            //Save to DB
                            var queryresult = await QueryFactory
                                .Query("tags")
                                .Where("id", tag.Id)
                                .UpdateAsync(
                                    new JsonBData()
                                    {
                                        id = tag.Id?.ToLower() ?? "",
                                        data = new JsonRaw(tag),
                                    }
                                );

                            i++;
                        }

                    }


                }
            }

            return i;
        }

        
        public async Task<int> TagODHTagIdFix()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("tags")
                    .SourceFilter_GeneratedColumn(new List<string>() { "idm" });


            var data = await query.GetObjectListAsync<TagLinked>();
            int matchedtags = 0;
            int notmatchedtags = 0;

            foreach (var tag in data)
            {
                if (tag.Mapping != null && tag.Mapping.ContainsKey("lts"))
                {
                    if (tag.Mapping["lts"].ContainsKey("rid"))
                    {
                        if (tag.ODHTagIds != null && tag.ODHTagIds.Count > 0)
                        {
                            //Load LTS Tag
                            var singlequery = QueryFactory.Query().SelectRaw("data").From("tags").Where("id", tag.Mapping["lts"]["rid"].ToString());
                            var singledata = await singlequery.GetObjectSingleAsync<TagLinked>();

                            if (singledata != null)
                            {
                                string odhtagidtoadd = "";

                                //What todo if 2 ODHTags are present
                                foreach (var odhtagid in tag.ODHTagIds)
                                {
                                    var singleodhtagquery = QueryFactory.Query().SelectRaw("data").From("smgtags").Where("id", odhtagid);
                                    var singleodhtagdata = await singleodhtagquery.GetObjectSingleAsync<ODHTagLinked>();

                                    if (singleodhtagdata.Source.Contains("LTSCategory", StringComparer.OrdinalIgnoreCase))
                                        odhtagidtoadd = odhtagid;
                                }

                                if (!String.IsNullOrEmpty(odhtagidtoadd))
                                {
                                    singledata.ODHTagIds = new List<string>() { odhtagidtoadd };

                                    var queryresult = await QueryFactory
                                        .Query("tags")
                                        .Where("id", singledata.Id)
                                        .UpdateAsync(
                                            new JsonBData()
                                            {
                                                id = singledata.Id,
                                                data = new JsonRaw(singledata),
                                            }
                                        );

                                    matchedtags++;
                                }
                                else
                                {
                                    notmatchedtags++;
                                }
                            }
                            else
                                notmatchedtags++;
                        }
                        else
                            notmatchedtags++;
                    }
                    else
                        notmatchedtags++;
                }
                else
                    notmatchedtags++;
            }

            return matchedtags;
        }


        public async Task<int> EventTopicsToTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventtypes");

            var data = await query.GetObjectListAsync<EventTypes>();
            int i = 0;

            foreach (var topic in data)
            {
                TagLinked tag = new TagLinked();

                tag.Id = topic.Id;
                tag.Source = "lts";
                tag.TagName = topic.TypeDesc;
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "lts",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "event" };
                tag.MainEntity = "event";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "https://lts.it",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://lts.it",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { "eventtopic", "eventcategory" };

                tag.PublishDataWithTagOn = null;
                tag.Mapping = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return i;
        }

        public async Task<int> EventShortTypesToTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("eventshorttypes");

            var data = await query.GetObjectListAsync<SmgPoiTypes>();
            int i = 0;

            foreach (var topic in data)
            {
                TagLinked tag = new TagLinked();

                tag.Id = topic.Id;
                tag.Source = "noi";
                tag.TagName = topic.TypeDesc;
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "noi",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "event", "eventshort" };
                tag.MainEntity = "event";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "https://lts.it",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://lts.it",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { topic.Type.ToLower() };

                tag.PublishDataWithTagOn = null;
                tag.Mapping = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return i;
        }

        public async Task<int> GastronomyTypesToTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("gastronomytypes");

            var data = await query.GetObjectListAsync<GastronomyTypes>();
            int i = 0;

            foreach (var topic in data)
            {
                TagLinked tag = new TagLinked();

                tag.Id = topic.Id;
                tag.Source = "lts";
                tag.TagName = topic.TypeDesc;
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "lts",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "odhactivitypoi", "gastronomy" };
                tag.MainEntity = "odhactivitypoi";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "https://lts.it",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://lts.it",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { topic.Type.ToLower() };

                tag.PublishDataWithTagOn = null;
                tag.Mapping = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return i;
        }

        public async Task<int> VenueTypesToTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("venuetypes");

            var data = await query.GetObjectListAsync<DDVenueCodes>();
            int i = 0;

            foreach (var topic in data)
            {
                TagLinked tag = new TagLinked();

                tag.Id = topic.Id;
                tag.Source = "lts";
                tag.TagName = topic.TypeDesc;
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "lts",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "venue" };
                tag.MainEntity = "venue";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "https://lts.it",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://lts.it",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { "venue" + topic.Type.ToLower() };

                tag.PublishDataWithTagOn = null;
                tag.Mapping = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return i;
        }

        public async Task<int> VenueSeatTypesToTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("venuetypes").WhereRaw("data->>'Type' = 'seatType'");

            var data = await query.GetObjectListAsync<DDVenueCodes>();
            int i = 0;

            foreach (var topic in data)
            {
                TagLinked tag = new TagLinked();

                tag.Id = topic.Id;
                tag.Source = "lts";
                tag.TagName = topic.TypeDesc;
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "lts",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "venue" };
                tag.MainEntity = "venue";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "https://lts.it",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://lts.it",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { "seattype" };

                tag.PublishDataWithTagOn = null;
                tag.Mapping = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return i;
        }

        public async Task<int> ArticleTypesToTags()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("articletypes");

            var data = await query.GetObjectListAsync<ArticleTypes>();
            int i = 0;

            foreach (var topic in data)
            {
                TagLinked tag = new TagLinked();

                tag.Id = topic.Id;
                tag.Source = "idm"; //TO CHECK
                tag.TagName = topic.TypeDesc; //TO CHECK
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "idm",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "article" };
                tag.MainEntity = "article";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "https://lts.it",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://lts.it",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { topic.Type.ToLower() };

                tag.PublishDataWithTagOn = null;
                tag.Mapping = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return i;
        }

        //Tag Types and English Tag keys for the IDM Accommodation Types/Badges/Themes/SpecialFeatures come from the LTS Api importer package
        //(LTSAPI.Utils.AccommodationIdmTagMapping), the same mapping is used by the AccommodationParser to assign the TagIds

        /// <summary>
        /// Creates/Updates Tags (Source idm) out of the accommodationtypes table entries of Type Type, Badge, Theme and SpecialFeature.
        /// Tag Id = {tagtype}:{english key} (see LTSAPI.Utils.AccommodationIdmTagMapping), the original Key (used in AccoTypeId, BadgeIds, ThemeIds, SpecialFeaturesIds) and Bitmask are stored in Mapping.idm
        /// Entries without english key are returned as unmapped, already existing Tags not created by this method are not overwritten and returned as skipped
        /// </summary>
        public async Task<(int updated, List<string> skipped)> AccommodationTypesToTags()
        {
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("accommodationtypes")
                .WhereInJsonb(
                    global::LTSAPI.Utils.AccommodationIdmTagMapping.TagTypes.Keys.ToList(),
                    type => new { Type = type }
                );

            var data = await query.GetObjectListAsync<AccoTypes>();

            List<string> skipped = new List<string>();

            //Calculate the Tag Ids
            var tagids = new Dictionary<AccoTypes, string>();
            foreach (var accotype in data)
            {
                if (
                    accotype.Id == null
                    || accotype.Type == null
                    || !global::LTSAPI.Utils.AccommodationIdmTagMapping.TagTypes.ContainsKey(accotype.Type)
                )
                    continue;

                if (!global::LTSAPI.Utils.AccommodationIdmTagMapping.TagKeys.ContainsKey(accotype.Type + "|" + accotype.Id))
                {
                    skipped.Add("unmapped:" + accotype.Type + "|" + accotype.Id);
                    continue;
                }

                //null = not converted on purpose
                var tagid = global::LTSAPI.Utils.AccommodationIdmTagMapping.GetTagId(accotype.Type, accotype.Id);
                if (tagid == null)
                    continue;

                tagids.Add(accotype, tagid);
            }

            //Load already existing Tags with the same Ids
            var ids = tagids.Values.ToList();
            var existingtags = (
                await QueryFactory
                    .Query()
                    .SelectRaw("data")
                    .From("tags")
                    .WhereIn("id", ids)
                    .GetObjectListAsync<TagLinked>()
            ).Where(x => x.Id != null).ToDictionary(x => x.Id!, x => x);

            int i = 0;

            foreach (var (accotype, tagid) in tagids)
            {
                string tagtype = global::LTSAPI.Utils.AccommodationIdmTagMapping.TagTypes[accotype.Type!];

                existingtags.TryGetValue(tagid, out var existingtag);

                //Do not overwrite Tags maintained by other imports
                if (
                    existingtag != null
                    && (existingtag.Types == null || !existingtag.Types.Contains(tagtype))
                )
                {
                    skipped.Add(tagid);
                    continue;
                }

                TagLinked tag = new TagLinked();

                tag.Id = tagid;
                tag.Source = "idm";
                tag.Active = true;
                tag.TagName = accotype.TypeDesc;
                tag._Meta = new Metadata()
                {
                    Id = tag.Id,
                    LastUpdate = DateTime.Now,
                    Reduced = false,
                    Source = "idm",
                    Type = "tag",
                    UpdateInfo = new UpdateInfo()
                    {
                        UpdatedBy = "import",
                        UpdateSource = "importer",
                    },
                };
                tag.DisplayAsCategory = false;
                tag.ValidForEntity = new List<string>() { "accommodation" };
                tag.MainEntity = "accommodation";
                tag.LastChange = DateTime.Now;
                tag.LicenseInfo = new LicenseInfo()
                {
                    Author = "",
                    ClosedData = false,
                    License = "CC0",
                    LicenseHolder = "https://www.idm-suedtirol.com",
                };
                tag.Shortname = tag.TagName.ContainsKey("en")
                    ? tag.TagName["en"]
                    : tag.TagName.FirstOrDefault().Value;
                tag.FirstImport = existingtag?.FirstImport ?? DateTime.Now;
                tag.PublishedOn = null;
                tag.Types = new List<string>() { tagtype };

                //Key (used in AccoTypeId, BadgeIds, ThemeIds, SpecialFeaturesIds) and Bitmask (used by the filters)
                tag.Mapping = new Dictionary<string, IDictionary<string, string>>()
                {
                    {
                        "idm",
                        new Dictionary<string, string>()
                        {
                            { "key", accotype.Key ?? "" },
                            { "bitmask", accotype.Bitmask.ToString() },
                            { "type", accotype.Type! },
                        }
                    },
                };

                tag.PublishDataWithTagOn = null;
                tag.IDMCategoryMapping = null;
                tag.LTSTaggingInfo = null;
                tag.MappedTagIds = null;

                var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                    tag,
                    new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("tag.modify", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                i++;
            }

            return (i, skipped);
        }

        /// <summary>
        /// Sets the idm Accommodation Tags (Type, Category, Board, Badge, Theme, SpecialFeature) on TagIds and Tags of the Accommodations (all sources),
        /// with the same result the LTS Accommodation import (ltsapi-importer >= 5.0.3) and the Accommodation PUT/POST produce.
        /// The data is saved directly to the DB (no push, LastChange and _Meta are not changed), so the next import detects no change
        /// and does not push all Accommodations to the publishers (marketplace).
        /// Reduced (opendata) records: ThemeIds are removed (as the import does).
        /// Only the idm Tags are added/removed, all other TagIds/Tags are not touched.
        /// Run DataModify AccommodationTypesToTags before, otherwise the Tags cannot be added.
        /// </summary>
        public async Task<(int updated, int total, List<string> missingtags)> AccommodationAddIdmTags(string? id, int? takefirst)
        {
            //idm Accommodation Tags expected for the entries of the accommodationtypes table of this environment
            var accotypes = await QueryFactory
                .Query()
                .SelectRaw("data")
                .From("accommodationtypes")
                .GetObjectListAsync<AccoTypes>();

            var idmtagids = accotypes
                .Where(x => x.Type != null && x.Id != null)
                .Select(x => global::LTSAPI.Utils.AccommodationIdmTagMapping.GetTagId(x.Type!, x.Id!))
                .Where(x => x != null)
                .Select(x => x!)
                .Distinct()
                .ToList();

            var idmtags = (
                await QueryFactory
                    .Query()
                    .SelectRaw("data")
                    .From("tags")
                    .WhereIn("id", idmtagids)
                    .GetObjectListAsync<TagLinked>()
            ).Where(x => x.Id != null).ToDictionary(x => x.Id!, x => x);

            var missingtags = idmtagids.Where(x => !idmtags.ContainsKey(x)).ToList();

            //Tags not created yet (run AccommodationTypesToTags first), do nothing
            if (missingtags.Count > 0)
                return (0, 0, missingtags);

            int updated = 0;
            int total = 0;
            const int batchsize = 500;
            string? lastid = null;

            while (takefirst == null || total < takefirst)
            {
                int take = takefirst != null ? Math.Min(batchsize, takefirst.Value - total) : batchsize;

                var query = QueryFactory
                    .Query()
                    .SelectRaw("data")
                    .From("accommodations")
                    .When(
                        !String.IsNullOrEmpty(id),
                        q => q.WhereIn("id", new List<string>() { id!.ToUpper(), id!.ToUpper() + "_REDUCED" })
                    )
                    .When(lastid != null, q => q.Where("id", ">", lastid))
                    .OrderBy("id")
                    .Limit(take);

                var data = await query.GetObjectListAsync<AccommodationV2>();

                if (data.Count() == 0)
                    break;

                foreach (var acco in data)
                {
                    total++;

                    bool reduced = acco._Meta?.Reduced == true;
                    //Id of the record in the table (reduced records are stored with the suffix _REDUCED)
                    string rowid = acco.Id + (reduced ? "_REDUCED" : "");
                    lastid = rowid;

                    bool changed = false;

                    //Themes are not part of the reduced record (as in the import)
                    if (reduced && acco.ThemeIds != null)
                    {
                        acco.ThemeIds = null;
                        changed = true;
                    }

                    //Set the idm Tag Ids (adds the missing, removes the no longer valid idm Tags)
                    var tagidsbefore = acco.TagIds != null ? new HashSet<string>(acco.TagIds) : new HashSet<string>();
                    global::LTSAPI.Utils.AccommodationIdmTagMapping.AssignTags(acco);

                    var tagidsafter = acco.TagIds != null ? new HashSet<string>(acco.TagIds) : new HashSet<string>();
                    var addedtagids = tagidsafter.Where(x => !tagidsbefore.Contains(x)).ToList();
                    var removedtagids = tagidsbefore.Where(x => !tagidsafter.Contains(x)).ToList();

                    if (addedtagids.Count > 0 || removedtagids.Count > 0)
                    {
                        changed = true;

                        //Same sorting as UpdateTagsExtension
                        acco.TagIds = acco.TagIds!.Distinct().OrderBy(x => x).ToList();
                    }

                    //Remove the no longer valid idm Tags, the other ones are not touched
                    var tags = acco.Tags != null
                        ? acco.Tags.Where(x => !removedtagids.Contains(x.Id)).ToList()
                        : new List<Tags>();
                    bool tagschanged = acco.Tags != null && tags.Count != acco.Tags.Count;

                    //Add every idm Tag that is in TagIds but missing in Tags (not only the newly assigned ones,
                    //records imported before AccommodationTypesToTags was run have the TagIds but not the Tags)
                    foreach (var tagid in tagidsafter)
                    {
                        if (!idmtags.TryGetValue(tagid, out var tag) || tags.Any(x => x.Id == tagid))
                            continue;

                        tags.Add(
                            new Tags()
                            {
                                Id = tagid,
                                Source = tag.Source,
                                Type = FillTagsObject.GetTypeFromTagTypes(tag.Types),
                                Name = FillTagsObject.GetTagName(tag.TagName),
                            }
                        );
                        tagschanged = true;
                    }

                    if (tagschanged)
                    {
                        changed = true;
                        //Same sorting as UpdateTagsExtension
                        acco.Tags = tags.OrderBy(x => x.Id).ToList();
                    }

                    if (!changed)
                        continue;

                    //Save directly to the DB (no push, LastChange/_Meta not changed)
                    var updatecount = await QueryFactory
                        .Query("accommodations")
                        .Where("id", rowid)
                        .UpdateAsync(new JsonBData() { id = rowid, data = new JsonRaw(acco) });

                    if (updatecount > 0)
                        updated++;
                }

                if (!String.IsNullOrEmpty(id))
                    break;
            }

            return (updated, total, missingtags);
        }

        public async Task<int> TranslatedODHTagsFix()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("smgtags")
                  .ODHTagSourcesFilter_GeneratedColumn(new List<string>() { "odhcategory", "ltscategory", "LTSCategory", "ODHCategory" }); //Using custom source filter

            var data = await query.GetObjectListAsync<ODHTagLinked>();
            int i = 0;

            List<string> notfoundtags = new List<string>();

            foreach (var odhtag in data)
            {

                var tagquery = QueryFactory
                    .Query("tags")
                    .Select("data")
                    .WhereInJsonb(new List<string>() { odhtag.Id }, tag => new { ODHTagIds = new[] { tag.ToLower() } });

                var taglist = await tagquery.GetObjectListAsync<TagLinked>();

                var tag = taglist.FirstOrDefault();

                if (tag != null)
                {
                    bool save = false;
                    if (odhtag.TagName.ContainsKey("cs") || odhtag.TagName.ContainsKey("fr") || odhtag.TagName.ContainsKey("nl") || odhtag.TagName.ContainsKey("pl"))
                        save = true;

                    //Update Translations in FR/CS/PL/NL                                            
                    if (odhtag.TagName.ContainsKey("cs"))
                        tag.TagName.TryAddOrUpdate("cs", odhtag.TagName["cs"]);

                    if (odhtag.TagName.ContainsKey("fr"))
                        tag.TagName.TryAddOrUpdate("fr", odhtag.TagName["fr"]);

                    if (odhtag.TagName.ContainsKey("nl"))
                        tag.TagName.TryAddOrUpdate("nl", odhtag.TagName["nl"]);

                    if (odhtag.TagName.ContainsKey("pl"))
                        tag.TagName.TryAddOrUpdate("pl", odhtag.TagName["pl"]);


                    if (save)
                    {
                        var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                           tag,
                           new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                           new EditInfo("tag.modify", "importer"),
                           new CRUDConstraints(),
                           new CompareConfig(false, false)
                       );

                        if (pgcrudresult.updated != null && pgcrudresult.updated > 0)
                            i++;
                    }


                }
                else
                {
                    //cannot find tag
                    notfoundtags.Add(odhtag.Id);
                }
            }

            return i;
        }

        public async Task<int> TagsValidForEntityFix()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("tags")
                  .SourceFilter_GeneratedColumn(new List<string>() { "idm" });

            var data = await query.GetObjectListAsync<TagLinked>();
            int i = 0;

            List<string> updatedid = new List<string>();

            foreach (var tag in data)
            {
                if (tag.ValidForEntity != null && tag.ValidForEntity.Contains("smgpoi") && !tag.ValidForEntity.Contains("odhactivitypoi"))
                {
                    tag.ValidForEntity.Add("odhactivitypoi");
                    updatedid.Add(tag.Id);

                    var pgcrudresult = await QueryFactory.UpsertData<TagLinked>(
                                     tag,
                                     new DataInfo("tags", CRUDOperation.Update) { ErrorWhendataIsNew = false },
                                     new EditInfo("tag.modify", "importer"),
                                     new CRUDConstraints(),
                                     new CompareConfig(false, false)
                                 );

                    if (pgcrudresult.updated != null && pgcrudresult.updated > 0)
                        i++;
                }
            }

            return i;
        }


        #endregion

        #region GeoShape

        public async Task<int> UpdateGeoshapeMetaInfo()
        {
            //Load all data from PG and resave
            var query = QueryFactory
                .Query()
                .SelectRaw("id,name,country,type,licenseinfo,meta,mapping,source,srid")
                .From("geoshapes");

            //ST_AsText(geometry) as geometry,
            var shapes = await query.GetAsync<GeoShapeDB>();

            int i = 0;

            foreach (var shape in shapes)
            {
                var metainfo = MetadataHelper.GetMetadataobject<GeoShapeJson>(new GeoShapeJson()
                {
                    Source = shape.source,
                    Id = shape.id
                });

                shape.meta = new JsonRaw(metainfo);

                //Save tp DB
                var queryresult = await QueryFactory.Query("geoshapes").Where("id", shape.id)
                     .UpdateAsync(shape);

                i++;
            }

            return i;
        }


        #endregion

        #region ReducedIdCleanup

        public async Task<int> UpdateAllReducedIdsonData(string table)
        {
            try
            {
                //Load all data from PG and resave
                var query = QueryFactory.Query().SelectRaw("data").From(table)
                    .WhereRaw("gen_id ILIKE $$", "%_REDUCED");

                var datalist = await query.GetObjectListAsync(Helper.ODHTypeHelper.TranslateTable2Type(table));
                int i = 0;

                foreach (var data in datalist)
                {
                    string originalid = data.Id;

                    if (Helper.IdGenerator.GetIDStyle(data) == IDStyle.lowercase)
                        data.Id = data.Id.Replace("_reduced", "");
                    else
                        data.Id = data.Id.Replace("_REDUCED", "");


                    //Save tp DB
                    //TODO CHECK IF THIS WORKS
                    var queryresult = await QueryFactory
                        .Query(table)
                        .Where("id", originalid)
                        .UpdateAsync(
                            new JsonBData()
                            {
                                id = originalid,
                                data = new JsonRaw(data),
                            }
                        );

                    i++;
                }

                return i;
            }
            catch (Exception ex)
            {
                return 0;
            }
        }


        #endregion

        #region WineAward

        public async Task<int> UpdateAllWineAwardIds()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query()
                .SelectRaw("data")
                .From("wines");

            var data = await query.GetObjectListAsync<WineLinked>();
            int i = 0;

            foreach (var wine in data)
            {
                var oldwineid = wine.Id.ToUpper();
                wine.Id = wine.Id.ToLower();
                wine._Meta.Id = wine.Id.ToLower();
                //Save to DB
                var queryresult = await QueryFactory
                    .Query("wines")
                    .Where("id", wine.Id)
                    .InsertAsync(
                        new JsonBData() { id = wine.Id, data = new JsonRaw(wine) }
                    );
                i++;

                //Delete the uppercase id if present

                var querydeleteresult = await QueryFactory
                    .Query("wines")
                    .Where("id", oldwineid)
                    .DeleteAsync();
            }

            return i;
        }




        #endregion

        #region Venue

        public async Task<Tuple<int, string>> VenueToVenueV2()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("venues_v2");

            var data = await query.GetObjectListAsync<VenueLinked>();
            int i = 0;

            List<Tuple<int, string>> results = new List<Tuple<int, string>>();

            foreach (var venue in data)
            {
                results.Add(await UpdateVenueToNewDataModel(venue));
            }

            var failed = results.Where(x => x.Item1 == 0).Select(x => x.Item2);
            var updatedcount = results.Where(x => x.Item1 > 0).Sum(x => x.Item1);

            return Tuple.Create(updatedcount, String.Join(",", failed));
        }

        public async Task<Tuple<int, string>> UpdateVenueToNewDataModel(VenueLinked venue)
        {
            try
            {
                string reduced = "";
                //If it is a reduced object
                if (venue._Meta.Reduced)
                    reduced = "_REDUCED";

                //Save tp DB
                //TODO Add all missing values
                var venue2 = new VenueV2();
                venue2.Id = venue.Id;
                venue2.Active = venue.Active;
                //venue2.AdditionalProperties 
                //venue2.Beds = venue.Beds;
                venue2.ContactInfos = venue.ContactInfos;
                venue2.Detail = venue.Detail;
                venue2.DistanceInfo = venue.DistanceInfo;
                venue2.FirstImport = venue.FirstImport;
                venue2.GpsInfo = venue.GpsInfo;
                venue2.HasLanguage = venue.HasLanguage;
                venue2.ImageGallery = venue.ImageGallery;
                venue2.LastChange = venue.LastChange;
                venue2.LicenseInfo = venue.LicenseInfo;
                venue2.LocationInfo = venue.LocationInfo;
                venue2.Mapping = venue.Mapping;
                venue2.OperationSchedule = venue.OperationSchedule;
                venue2.PublishedOn = venue.PublishedOn;
                venue2.Shortname = venue.Shortname;
                venue2.Source = venue.Source;
                venue2._Meta = venue._Meta;

                if (venue.RoomDetails != null)
                {
                    venue2.RoomDetails = new List<VenueRoomDetailsV2>();

                    foreach (var roomdetail in venue.RoomDetails)
                    {
                        VenueRoomDetailsV2 roomdetailv2 = new VenueRoomDetailsV2();
                        roomdetailv2.ImageGallery = roomdetail.ImageGallery;
                        if (roomdetail.Detail != null)
                            roomdetailv2.Detail = roomdetail.Detail.ToDictionary(
                                kvp => kvp.Key,
                                kvp => new DetailGeneric() { Title = kvp.Value.Title, BaseText = kvp.Value.BaseText, Language = kvp.Value.Language }
                            );
                        roomdetailv2.Id = roomdetail.Id;

                        roomdetailv2.VenueRoomProperties = new VenueRoomProperties();
                        roomdetailv2.VenueRoomProperties.SquareMeters = roomdetail.SquareMeters;
                        roomdetailv2.Placement = roomdetail.Indoor != null && roomdetail.Indoor.Value ? "indoor" : null;

                        //Roomdeatil VenueFeature
                        if (roomdetail.VenueFeatures != null)
                        {
                            if (roomdetailv2.TagIds == null)
                                roomdetailv2.TagIds = new List<string>();

                            foreach (var venuefeat in roomdetail.VenueFeatures)
                            {
                                roomdetailv2.TagIds.Add(venuefeat.Id);
                            }
                        }
                        if (roomdetail.VenueSetup != null)
                        {
                            if (roomdetailv2.TagIds == null)
                            {
                                roomdetailv2.TagIds = new List<string>();
                                roomdetailv2.Tags = new List<Tags>();
                            }

                            foreach (var venuesetup in roomdetail.VenueSetup)
                            {
                                roomdetailv2.TagIds.Add(venuesetup.Id);
                                roomdetailv2.Tags.Add(new Tags() { Id = venuesetup.Id, TagEntry = new Dictionary<string, string>() { { "maxCapacity", venuesetup.Capacity.ToString() } } });
                            }
                        }

                        //Create Tags
                        await roomdetailv2.UpdateTagsExtension(QueryFactory, await FillTagsObject.GetTagEntrysToPreserve(roomdetailv2));

                        venue2.RoomDetails.Add(roomdetailv2);
                    }
                }


                //venue.VenueCategory
                if (venue.VenueCategory != null)
                {
                    venue2.TagIds = new List<string>();
                    foreach (var venuecat in venue.VenueCategory)
                    {
                        venue2.TagIds.Add(venuecat.Id);
                    }
                }

                //Create Tags
                await venue2.UpdateTagsExtension(QueryFactory);

                //not needed anymore
                //venue.RoomCount
                //venue.SyncSourceInterface
                //venue.SmgTags
                //venue.SmgActive
                //venue.ODHTags
                //venue.OdhActive




                //If Reduced use the ID without reduced
                if (venue._Meta.Reduced)
                {
                    venue2.Id = venue2.Id.Replace("_REDUCED", "");
                    venue2._Meta.Id = venue2.Id.Replace("_REDUCED", "");
                }


                var idtoupdate = venue2.Id;
                if (!venue2.Id.Contains("_REDUCED"))
                    idtoupdate = venue2.Id + reduced;

                //Clear the table and insert
                var queryresult = await QueryFactory
                    .Query("venues")
                    .Where("id", idtoupdate)
                    .InsertAsync(
                        new JsonBData()
                        {
                            id = idtoupdate,
                            data = new JsonRaw(venue2),
                        }
                    );

                return Tuple.Create<int, string>(queryresult, venue2.Id);
            }
            catch (Exception ex)
            {
                return Tuple.Create<int, string>(0, venue.Id);
            }
        }


        #endregion

        #region Municipality

        public async Task<Tuple<int, string>> UpdateMunicipalityMapping()
        {
            //Load all data from PG and resave
            var query = QueryFactory.Query().SelectRaw("data").From("municipalities");

            var data = await query.GetObjectListAsync<MunicipalityLinked>();
            int i = 0;

            List<Tuple<int, string>> results = new List<Tuple<int, string>>();

            foreach (var municipality in data)
            {
                //Add Mapping
                if (municipality.SiagId != null)
                    municipality.Mapping.TryAddOrUpdate("siag", new Dictionary<string, string>() { { "id", municipality.SiagId } });

                //CustomId ??
                if (municipality.CustomId != null)
                    municipality.Mapping.TryAddOrUpdate("idm", new Dictionary<string, string>() { { "id", municipality.CustomId } });


                if (municipality.IstatNumber != null)
                    municipality.Mapping.TryAddOrUpdate("istat", new Dictionary<string, string>() { { "istatnumber", municipality.IstatNumber }, { "inhabitants", municipality.Inhabitants.ToString() } });

                var queryresult = await QueryFactory
                   .Query("municipalities")
                   .Where("id", municipality.Id)
                   .UpdateAsync(
                       new JsonBData()
                       {
                           id = municipality.Id,
                           data = new JsonRaw(municipality),
                       }
                   );

                results.Add(Tuple.Create<int, string>(queryresult, municipality.Id));
            }

            var failed = results.Where(x => x.Item1 == 0).Select(x => x.Item2);
            var updatedcount = results.Where(x => x.Item1 > 0).Sum(x => x.Item1);

            return Tuple.Create(updatedcount, String.Join(",", failed));
        }


        #endregion

        #region Geo

        /// <summary>
        /// Backfills the PostGIS "geo" column from the existing GpsInfo array: takes the GpsInfo entry
        /// with Gpstype "position" (building its WKT Point from Latitude/Longitude if not already set),
        /// marks it Default and stores it under the "position" key in Geo, then upserts the entity so the
        /// "geo" (and any derived generated column, e.g. gen_center_position) gets populated.
        /// Generic over T so it can be reused for any type once it implements IGeoAware/IGPSInfoAware
        /// (e.g. odhactivitypoi, accommodation) - just pass the matching table name.
        /// The stored GpsInfo is read from the raw json, because on the area types GpsInfo is generated from Geo.
        /// Entities that already have Geo are skipped, so other Geo entries (e.g. tracks) are never overwritten.
        /// </summary>
        public async Task<int> MigrateGpsInfoPositionToGeo<T>(string table)
            where T : IIdentifiable, IGeoAware, IImportDateassigneable, IMetaData, ILicenseInfo, new()
        {
            var query = QueryFactory.Query().SelectRaw("data").From(table);

            var list = await query.GetObjectListAsync<Newtonsoft.Json.Linq.JObject>();
            int i = 0;

            foreach (var rawentity in list)
            {
                var entity = rawentity.ToObject<T>();

                //Already migrated, do not overwrite Geo (would remove other entries like tracks)
                if (entity == null || (entity.Geo != null && entity.Geo.Count > 0))
                    continue;

                //Read the stored GpsInfo from the raw json
                var storedpositiongpsinfo = rawentity["GpsInfo"]?
                    .ToObject<List<GpsInfo>>()?
                    .FirstOrDefault(x => x.Gpstype == "position");

                if (storedpositiongpsinfo == null)
                    continue;

                var positiongpsinfo = new GpsInfo()
                {
                    Gpstype = "position",
                    Latitude = storedpositiongpsinfo.Latitude,
                    Longitude = storedpositiongpsinfo.Longitude,
                    Altitude = storedpositiongpsinfo.Altitude,
                    AltitudeUnitofMeasure = storedpositiongpsinfo.AltitudeUnitofMeasure,
                    Geometry = storedpositiongpsinfo.Geometry,
                };

                //Build the WKT Point from Lat/Long if the GpsInfo entry doesn't already carry a Geometry
                if (
                    String.IsNullOrEmpty(positiongpsinfo.Geometry)
                    && positiongpsinfo.Latitude != null
                    && positiongpsinfo.Longitude != null
                )
                {
                    positiongpsinfo.Geometry =
                        $"POINT ({positiongpsinfo.Longitude.Value.ToString(CultureInfo.InvariantCulture)} {positiongpsinfo.Latitude.Value.ToString(CultureInfo.InvariantCulture)})";
                }

                if (!positiongpsinfo.IsValidGeometry)
                    continue;

                positiongpsinfo.Default = true;

                entity.Geo = new Dictionary<string, GpsInfo> { { "position", positiongpsinfo } };

                var upsertable = new QueryFactoryExtension.Upsertable<T>(
                    entity,
                    new Dictionary<string, object>
                    {
                        {
                            "geo",
                            new SqlKata.UnsafeLiteral(
                                $"ST_SetSRID(ST_GeomFromText('{positiongpsinfo.Geometry}'), 4326)",
                                false
                            )
                        }
                    }
                );

                var pgcrudresult = await QueryFactory.UpsertData<T>(
                    upsertable,
                    new DataInfo(table, CRUDOperation.Update) { ErrorWhendataIsNew = false },
                    new EditInfo("geo.migration.gpsinfo", "importer"),
                    new CRUDConstraints(),
                    new CompareConfig(false, false)
                );

                if (pgcrudresult.error == 0)
                    i++;
            }

            return i;
        }

        #endregion

        #region Images

        private static readonly string[] ImageResizerPrefixes = new[]
        {
            "http://service.suedtirol.info/imageresizer/",
            "https://service.suedtirol.info/imageresizer/",
        };

        /// <summary>
        /// Loads all data of the given type/table and rewrites any ImageGallery.ImageUrl or
        /// ContactInfos.[lang].LogoUrl still pointing at the old suedtirol.info imageresizer
        /// (http(s)://service.suedtirol.info/imageresizer/ImageHandler.ashx?src=...) to the new
        /// cdn.opendatahub.com Image API, dropping only the leading "images/" segment from the old "src"
        /// query parameter and keeping the rest of the path (folders included), e.g.
        /// ".../ImageHandler.ashx?src=images/common/Skiarea/&lt;guid&gt;.jpg" becomes
        /// "https://cdn.opendatahub.com/api/Image/GetImage?imageurl=common/Skiarea/&lt;guid&gt;.jpg". Only entities that
        /// actually implement IImageGalleryAware/IContactInfosAware are touched for those fields; for
        /// SkiArea entities, SkiAreaMapURL is checked/rewritten the same way. Entries with no matching url
        /// are left untouched and not saved.
        /// </summary>
        public async Task<int> FixImageResizerUrls<T>(string table)
            where T : IIdentifiable
        {
            var query = QueryFactory.Query().SelectRaw("data").From(table);
            var list = await query.GetObjectListAsync<T>();

            int i = 0;

            foreach (var entity in list)
            {
                bool changed = false;

                if (entity is IImageGalleryAware imageGalleryAware && imageGalleryAware.ImageGallery != null)
                {
                    foreach (var image in imageGalleryAware.ImageGallery)
                    {
                        var fixedurl = FixImageResizerUrl(image.ImageUrl);
                        if (fixedurl == null)
                            continue;

                        image.ImageUrl = fixedurl;
                        changed = true;
                    }
                }

                if (entity is IContactInfosAware contactInfosAware && contactInfosAware.ContactInfos != null)
                {
                    foreach (var contactinfo in contactInfosAware.ContactInfos.Values)
                    {
                        var fixedurl = FixImageResizerUrl(contactinfo.LogoUrl);
                        if (fixedurl == null)
                            continue;

                        contactinfo.LogoUrl = fixedurl;
                        changed = true;
                    }
                }

                //SkiArea.SkiAreaMapURL has no common interface, check the concrete type directly
                if (entity is SkiArea skiArea)
                {
                    var fixedurl = FixImageResizerUrl(skiArea.SkiAreaMapURL);
                    if (fixedurl != null)
                    {
                        skiArea.SkiAreaMapURL = fixedurl;
                        changed = true;
                    }
                }

                if (!changed)
                    continue;

                var queryresult = await QueryFactory
                    .Query(table)
                    .Where("id", entity.Id)
                    .UpdateAsync(new JsonBData() { id = entity.Id, data = new JsonRaw(entity) });

                if (queryresult > 0)
                    i++;
            }

            return i;
        }

        private static string? FixImageResizerUrl(string? url)
        {
            if (String.IsNullOrEmpty(url))
                return null;

            if (!ImageResizerPrefixes.Any(p => url.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                return null;

            //Extract the "src" query parameter's value (path to the source image on the old imageresizer)
            var srcindex = url.IndexOf("src=", StringComparison.OrdinalIgnoreCase);
            if (srcindex < 0)
                return null;

            var srcvalue = url.Substring(srcindex + "src=".Length);

            //Strip any further query parameters that might follow "src"
            var ampindex = srcvalue.IndexOf('&');
            if (ampindex >= 0)
                srcvalue = srcvalue.Substring(0, ampindex);

            //Drop only the leading "images/" segment, keep the rest of the path intact,
            //e.g. "images/common/Skiarea/<guid>.jpg" -> "common/Skiarea/<guid>.jpg"
            if (srcvalue.StartsWith("images/", StringComparison.OrdinalIgnoreCase))
                srcvalue = srcvalue.Substring("images/".Length);

            if (String.IsNullOrEmpty(srcvalue))
                return null;

            return "https://cdn.opendatahub.com/api/Image/GetImage?imageurl=" + srcvalue;
        }

        #endregion

        #region SpatialData

        //Removes the "cycling" TagId from all mountain bike SpatialData
        public async Task<int> RemoveCyclingTagFromMountainBikeSpatialData()
        {
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("spatialdatas")
                .WhereRaw("data->'TagIds' @> '\\[\"mountain bike\"\\]'::jsonb");

            var data = await query.GetObjectListAsync<SpatialData>();
            int i = 0;

            foreach (var spatialdata in data)
            {
                if (spatialdata.TagIds == null || !spatialdata.TagIds.Contains("cycling"))
                    continue;

                while (spatialdata.TagIds.Remove("cycling")) { }

                //Save to DB
                await QueryFactory
                    .Query("spatialdatas")
                    .Where("id", spatialdata.Id)
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = spatialdata.Id,
                            data = new JsonRaw(spatialdata),
                        }
                    );

                i++;
            }

            return i;
        }

        //Corrects the TagIds of the Tyrol cycling routes by their route type stored in Mapping
        //civis.geoserver: tag cyclewaystyrol, Mapping key ROUTE_TYPE
        //dservices3.arcgis.com: tag radrouten_tirol, Mapping key RouteType
        public async Task<int> UpdateCyclingRouteTypeTagsOnSpatialData(
            string source,
            string tag,
            string routetypekey
        )
        {
            var query = QueryFactory
                .Query()
                .SelectRaw("data")
                .From("spatialdatas")
                .WhereRaw("data->>'Source' = $$", source)
                .WhereRaw("data->'TagIds' @> jsonb_build_array($$::text)", tag);

            var data = await query.GetObjectListAsync<SpatialData>();
            int i = 0;

            foreach (var spatialdata in data)
            {
                if (spatialdata.TagIds == null)
                    continue;

                string? routetype = null;
                if (
                    spatialdata.Mapping != null
                    && spatialdata.Mapping.TryGetValue(source, out var mapping)
                    && mapping != null
                )
                {
                    mapping.TryGetValue(routetypekey, out routetype);
                }

                //Skip if nothing changed
                if (!global::DIGIWAY.DigiWayCyclingRouteTypeTagger.AssignRouteTypeTags(spatialdata.TagIds, routetype))
                    continue;

                //Save to DB
                await QueryFactory
                    .Query("spatialdatas")
                    .Where("id", spatialdata.Id)
                    .UpdateAsync(
                        new JsonBData()
                        {
                            id = spatialdata.Id,
                            data = new JsonRaw(spatialdata),
                        }
                    );

                i++;
            }

            return i;
        }

        #endregion
    }
}
