// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DataModel;
using SqlKata.Execution;

namespace Helper.Location
{
    public static class LocationInfoHelper
    {
        /// <summary>
        /// Recreate LocationInfo by passing a complete list of Regions/TVs/Municipalities/Districts
        /// </summary>
        /// <param name="oldlocationinfo"></param>
        /// <param name="locationlist"></param>
        /// <returns></returns>
        public static LocationInfoLinked UpdateLocationInfo(
            LocationInfoLinked oldlocationinfo,
            IEnumerable<LocHelperclassDynamic> locationlist
        )
        {
            LocationInfoLinked locationInfoLinked = new LocationInfoLinked();

            //Updating Region
            if (
                oldlocationinfo.RegionInfo != null
                && !String.IsNullOrEmpty(oldlocationinfo.RegionInfo.Id)
            )
            {
                locationInfoLinked.RegionInfo = oldlocationinfo.RegionInfo;
                var regioninfoname = locationlist
                    .Where(x => x.id == oldlocationinfo.RegionInfo.Id)
                    .FirstOrDefault();
                if (regioninfoname != null)
                    locationInfoLinked.RegionInfo.Name = regioninfoname.name;
            }

            //Updating TV
            if (oldlocationinfo.TvInfo != null && !String.IsNullOrEmpty(oldlocationinfo.TvInfo.Id))
            {
                locationInfoLinked.TvInfo = oldlocationinfo.TvInfo;
                var tvinfoname = locationlist
                    .Where(x => x.id == oldlocationinfo.TvInfo.Id)
                    .FirstOrDefault();
                if (tvinfoname != null)
                    locationInfoLinked.TvInfo.Name = tvinfoname.name;
            }

            //Updating Municipality
            if (
                oldlocationinfo.MunicipalityInfo != null
                && !String.IsNullOrEmpty(oldlocationinfo.MunicipalityInfo.Id)
            )
            {
                locationInfoLinked.MunicipalityInfo = oldlocationinfo.MunicipalityInfo;
                var municipalityinfoname = locationlist
                    .Where(x => x.id == oldlocationinfo.MunicipalityInfo.Id)
                    .FirstOrDefault();
                if (municipalityinfoname != null)
                    locationInfoLinked.MunicipalityInfo.Name = municipalityinfoname.name;
            }

            //Updating District
            if (
                oldlocationinfo.DistrictInfo != null
                && !String.IsNullOrEmpty(oldlocationinfo.DistrictInfo.Id)
            )
            {
                locationInfoLinked.DistrictInfo = oldlocationinfo.DistrictInfo;
                var districtinfoname = locationlist
                    .Where(x => x.id == oldlocationinfo.DistrictInfo.Id)
                    .FirstOrDefault();
                if (districtinfoname != null)
                    locationInfoLinked.DistrictInfo.Name = districtinfoname.name;
            }

            //Updating Area
            if (
                oldlocationinfo.AreaInfo != null
                && !String.IsNullOrEmpty(oldlocationinfo.AreaInfo.Id)
            )
            {
                locationInfoLinked.AreaInfo = oldlocationinfo.AreaInfo;
                var areainfoname = locationlist
                    .Where(x => x.id == oldlocationinfo.AreaInfo.Id)
                    .FirstOrDefault();
                if (areainfoname != null)
                    locationInfoLinked.AreaInfo.Name = areainfoname.name;
            }

            return locationInfoLinked;
        }

        /// <summary>
        /// Recreate LocationInfo by passing queryFactory and querying the DB for each
        /// </summary>
        /// <param name="oldlocationinfo"></param>
        /// <param name="queryFactory"></param>
        /// <returns></returns>
        public static async Task<LocationInfoLinked> UpdateLocationInfo(
            LocationInfoLinked? oldlocationinfo,
            QueryFactory queryFactory
        )
        {
            try
            {
                if (oldlocationinfo != null)
                {
                    LocationInfoLinked locationInfoLinked = new LocationInfoLinked();

                    //Updating Region
                    if (
                        oldlocationinfo.RegionInfo != null
                        && !String.IsNullOrEmpty(oldlocationinfo.RegionInfo.Id)
                    )
                    {
                        locationInfoLinked.RegionInfo = oldlocationinfo.RegionInfo;

                        var regioninfo = await LocationListCreator.GetLocationFromDB<Region>(
                            queryFactory,
                            "regions",
                            Tuple.Create("id", oldlocationinfo.RegionInfo.Id)
                        );

                        if (regioninfo != null && regioninfo.Count() > 0)
                        {
                            var regioninfoname = regioninfo
                                .FirstOrDefault()
                                .Detail.ToDictionary(x => x.Key, x => x.Value.Title);
                            if (regioninfoname != null)
                                locationInfoLinked.RegionInfo.Name = regioninfoname;
                        }
                    }

                    //Updating TV
                    if (
                        oldlocationinfo.TvInfo != null
                        && !String.IsNullOrEmpty(oldlocationinfo.TvInfo.Id)
                    )
                    {
                        locationInfoLinked.TvInfo = oldlocationinfo.TvInfo;

                        var tvinfo = await LocationListCreator.GetLocationFromDB<Tourismverein>(
                            queryFactory,
                            "tvs",
                            Tuple.Create("id", oldlocationinfo.TvInfo.Id)
                        );

                        if (tvinfo != null && tvinfo.Count() > 0)
                        {
                            var tvinfoname = tvinfo
                                .FirstOrDefault()
                                .Detail.ToDictionary(x => x.Key, x => x.Value.Title);
                            if (tvinfoname != null)
                                locationInfoLinked.TvInfo.Name = tvinfoname;
                        }
                    }

                    //Updating Municipality
                    if (
                        oldlocationinfo.MunicipalityInfo != null
                        && !String.IsNullOrEmpty(oldlocationinfo.MunicipalityInfo.Id)
                    )
                    {
                        locationInfoLinked.MunicipalityInfo = oldlocationinfo.MunicipalityInfo;

                        var muninfo = await LocationListCreator.GetLocationFromDB<Municipality>(
                            queryFactory,
                            "municipalities",
                            Tuple.Create("id", oldlocationinfo.MunicipalityInfo.Id)
                        );

                        if (muninfo != null && muninfo.Count() > 0)
                        {
                            var municipalityinfoname = muninfo
                                .FirstOrDefault()
                                .Detail.ToDictionary(x => x.Key, x => x.Value.Title);
                            if (municipalityinfoname != null)
                                locationInfoLinked.MunicipalityInfo.Name = municipalityinfoname;
                        }
                    }

                    //Updating District
                    if (
                        oldlocationinfo.DistrictInfo != null
                        && !String.IsNullOrEmpty(oldlocationinfo.DistrictInfo.Id)
                    )
                    {
                        locationInfoLinked.DistrictInfo = oldlocationinfo.DistrictInfo;

                        var distinfo = await LocationListCreator.GetLocationFromDB<Tourismverein>(
                            queryFactory,
                            "districts",
                            Tuple.Create("id", oldlocationinfo.DistrictInfo.Id)
                        );

                        if (distinfo != null && distinfo.Count() > 0)
                        {
                            var districtinfoname = distinfo
                                .FirstOrDefault()
                                .Detail.ToDictionary(x => x.Key, x => x.Value.Title);
                            if (districtinfoname != null)
                                locationInfoLinked.DistrictInfo.Name = districtinfoname;
                        }
                    }

                    //Updating Area
                    if (
                        oldlocationinfo.AreaInfo != null
                        && !String.IsNullOrEmpty(oldlocationinfo.AreaInfo.Id)
                    )
                    {
                        locationInfoLinked.AreaInfo = oldlocationinfo.AreaInfo;

                        var areainfo = await LocationListCreator.GetLocationFromDB<Tourismverein>(
                            queryFactory,
                            "areas",
                            Tuple.Create("id", oldlocationinfo.AreaInfo.Id)
                        );

                        if (areainfo != null && areainfo.Count() > 0)
                        {
                            var areainfoname = areainfo
                                .FirstOrDefault()
                                .Detail.ToDictionary(x => x.Key, x => x.Value.Title);
                            if (areainfoname != null)
                                locationInfoLinked.AreaInfo.Name = areainfoname;
                        }
                    }

                    return locationInfoLinked;
                }
                else
                {
                    return null;
                }
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        /// <summary>
        /// Extension Method to update the locationinfo
        /// </summary>
        /// <param name="oldlocationinfo"></param>
        /// <param name="queryFactory"></param>
        /// <returns></returns>
        public static async Task<LocationInfoLinked> UpdateLocationInfoExtension<T>(
            this T data,
            QueryFactory queryFactory
        )
            where T : IHasLocationInfoLinked
        {
            var result = await ComputeLocationInfo(data, queryFactory);

            PopulateDistrictIds(data, result);

            return result;
        }

        /// <summary>
        /// If a District was resolved AND the entity doesn't already have a DistrictId/DistrictIds set,
        /// mirrors the resolved Id onto it: DistrictId (via the settable IDistrictId interface, if
        /// implemented) and DistrictIds. There is no common interface for DistrictIds across the types that
        /// carry it, so it's checked via reflection instead. If either is already populated, nothing is
        /// touched - this only fills in a missing DistrictId/DistrictIds, it never overwrites one.
        /// </summary>
        private static void PopulateDistrictIds<T>(T data, LocationInfoLinked? locationInfo)
            where T : IHasLocationInfoLinked
        {
            var districtId = locationInfo?.DistrictInfo?.Id;
            if (String.IsNullOrEmpty(districtId))
                return;

            var districtIdAware = data as IDistrictId;
            var districtIdsProperty = data?.GetType().GetProperty("DistrictIds");

            var hasDistrictId = !String.IsNullOrEmpty(districtIdAware?.DistrictId);
            var hasDistrictIds =
                districtIdsProperty != null
                && districtIdsProperty.CanRead
                && districtIdsProperty.GetValue(data) is ICollection<string> existingDistrictIds
                && existingDistrictIds.Count > 0;

            //Only populate if neither DistrictId nor DistrictIds is already set
            if (hasDistrictId || hasDistrictIds)
                return;

            if (districtIdAware != null)
                districtIdAware.DistrictId = districtId;

            if (districtIdsProperty == null || !districtIdsProperty.CanRead || !districtIdsProperty.CanWrite)
                return;

            if (districtIdsProperty.GetValue(data) is not ICollection<string> districtIds)
            {
                districtIds = new List<string>();
                districtIdsProperty.SetValue(data, districtIds);
            }

            if (!districtIds.Contains(districtId))
                districtIds.Add(districtId);
        }

        private static async Task<LocationInfoLinked> ComputeLocationInfo<T>(
            T data,
            QueryFactory queryFactory
        )
            where T : IHasLocationInfoLinked
        {
            LocationInfoLinked? oldlocationinfo = data.LocationInfo;

           
            if (
                //Check if Locationinfo is already there //Test ObjectNullCheck
                (oldlocationinfo == null || ObjectAndStringNullCheck(oldlocationinfo)) || 
                //Check if 
                (oldlocationinfo != null && oldlocationinfo.DistrictInfo != null && oldlocationinfo.RegionInfo == null && oldlocationinfo.MunicipalityInfo == null && oldlocationinfo.TvInfo == null))
            {
                //IF a DistrictId is there use this to fill
                if (data is IDistrictId && !String.IsNullOrEmpty((data as IDistrictId).DistrictId) && (data as IDistrictId).DistrictId != "79CBD63051C911D18F1400A02427D15E")
                    return await GetTheLocationInfoDistrict(
                        queryFactory,
                        (data as IDistrictId).DistrictId as string
                    );
                //Use the DistrictInfo from LocationInfo if only this info is filled
                else if (data.LocationInfo != null &&  data.LocationInfo.DistrictInfo != null && !String.IsNullOrEmpty(data.LocationInfo.DistrictInfo.Id) && data.LocationInfo.DistrictInfo.Id != "79CBD63051C911D18F1400A02427D15E")
                    return await GetTheLocationInfoDistrict(
                        queryFactory,
                        data.LocationInfo.DistrictInfo.Id
                    );
                //Else use the GPS Point
                else if (
                    data is IGPSInfoAware
                    && (data as IGPSInfoAware).GpsInfo != null
                    && (data as IGPSInfoAware).GpsInfo.Count > 0
                )
                {
                    var gps = (data as IGPSInfoAware)
                        .GpsInfo.Where(x => x.Gpstype == "position")
                        .FirstOrDefault();
                    if (gps == null)
                        gps = (data as IGPSInfoAware).GpsInfo.FirstOrDefault();

                    if(gps != null)
                    {
                        //Check if the Gps Point is in South Tyrol
                        CultureInfo culture = CultureInfo.InvariantCulture;

                        bool isinsouthtyrol = false;

                        try
                        {
                            //var isinsouthtyrolcheckexists = await queryFactory
                            //.Query()
                            //.SelectRaw(
                            //    $"ST_Contains((select geometry from shapes where name = 'Bolzano'), st_setsrid(st_makepoint(({gps.Longitude.GetValueOrDefault(0).ToString(culture)})::double precision, ({gps.Latitude.GetValueOrDefault(0).ToString(culture)})::double precision), 4326))"
                            //)
                            //.FirstOrDefaultAsync<int>();

                            // Check if shapes table and Bolzano record exist first
                            var bolzanoExists = await queryFactory
                                .Query()
                                .SelectRaw("COUNT(1)")
                                .FromRaw("geoshapes")
                                .WhereRaw("name = 'Bolzano'")
                                .FirstOrDefaultAsync<int>();

                            if (bolzanoExists > 0)
                            {
                                isinsouthtyrol = await queryFactory
                                    .Query()
                                    .SelectRaw(
                                        $"ST_Contains((select st_transform(geometry, 4326) from geoshapes where name = 'Bolzano' limit 1), st_setsrid(st_makepoint(({gps.Longitude.GetValueOrDefault(0).ToString(culture)})::double precision, ({gps.Latitude.GetValueOrDefault(0).ToString(culture)})::double precision), 4326))"
                                    )
                                    .FirstOrDefaultAsync<bool>();
                            }

                        }
                        catch (Exception ex)
                        {
                            return new LocationInfoLinked();
                        }
                        if (isinsouthtyrol)
                            {
                                //If TourismOrganization is assigned restrict Districts to this TV!
                                string? tvid = null;

                                if (data is IHasTourismorganizationId && !String.IsNullOrEmpty((data as IHasTourismorganizationId).TourismorganizationId))
                                {
                                    tvid = (data as IHasTourismorganizationId).TourismorganizationId;

                                    //CHECK if we have this TourismOrganizationID in the DB otherwise reset null for the tvid
                                    tvid = await GetTourismOrganizationById(queryFactory, tvid);
                                }

                            try
                            {
                                var district = await LocationInfoHelper.GetNearestDistrictbyGPS(
                                    queryFactory,
                                    gps.Latitude.GetValueOrDefault(0),
                                    gps.Longitude.GetValueOrDefault(0),
                                    30000,
                                    tvid
                                );
                                if (district != null)
                                    return await GetTheLocationInfoDistrict(queryFactory, district.Id);
                                else
                                    return new LocationInfoLinked();
                            }
                            catch (Exception ex)
                            {
                                return new LocationInfoLinked();
                            }
                        }
                        else
                            return new LocationInfoLinked();
                        
                    }
                    else
                        return new LocationInfoLinked();
                }
                else
                    return new LocationInfoLinked();

                //TODO Use Area, use TV use SIAG Methods
            }
            else
                return await UpdateLocationInfo(oldlocationinfo, queryFactory);
        }

        public static async Task<IEnumerable<District>> GetNearestDistrict(
            QueryFactory QueryFactory,
            PGGeoSearchResult geosearchresult,
            int limitto
        )
        {
            var districtquery = QueryFactory
                .Query("districts")
                .Select("data")
                .ActiveFilter_GeneratedColumn(true)
                .ApplyOrdering_GeneratedColumns(geosearchresult, null)
                .Limit(limitto);

            var data = await districtquery.GetObjectListAsync<District>();

            return data;
        }

        public static async Task<string?> GetTourismOrganizationById(
            QueryFactory QueryFactory,
            string tvid
        )
        {
            var tvquery = QueryFactory
                .Query("tvs")
                .Select("data")
                .Where("id", tvid);

            var data = await tvquery.GetObjectSingleAsync<TourismvereinLinked>();

            return data?.Id ?? null;
        }

        public static async Task<District?> GetNearestDistrictbyGPS(
            QueryFactory QueryFactory,
            double latitude,
            double longitude,
            int radius = 30000,
            string? tvid = null
        )
        {
            string wheregeo = PostgresSQLHelper.GetGeoWhereSimple_GeneratedColumns(latitude, longitude, radius);
            string orderbygeo = PostgresSQLHelper.GetGeoOrderBySimple_GeneratedColumns(latitude, longitude);

            //Only active districts are assigned (inactive ones are e.g. duplicates or aggregations like "Brixen Umland")
            var query = QueryFactory
                .Query("districts")
                .Select("data")
                .WhereRaw(wheregeo)
                .ActiveFilter_GeneratedColumn(true)
                .When(tvid != null, x => x.WhereRaw("data#>>'\\{TourismvereinId\\}' = $$", tvid))
                .OrderByRaw(orderbygeo);

            var district = await query.GetObjectSingleAsync<District>();

            //if TV is somewhere else redo the calculation without TV
            if (district == null) {
                var query2 = QueryFactory
                .Query("districts")
                .Select("data")
                .WhereRaw(wheregeo)
                .ActiveFilter_GeneratedColumn(true)
                .OrderByRaw(orderbygeo);
                district = await query2.GetObjectSingleAsync<District>();
            }

            return district;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoDistrict(
            QueryFactory QueryFactory,
            string? districtid
        )
        {
            if (districtid == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            //If District is not:
            if (
                districtid != "79CBD63051C911D18F1400A02427D15E"        //undefined
                && districtid != "53DF587C2BF74853B9DF3429089587E3"     //Livinallongo
                && districtid != "43C0E6789C4046718B70DAA56CF4332C"     //Zona Pieve – Digonera
                && districtid != "52B456D784854FB5A77F87C0CF4AFADF"     //Arabba
                && districtid != "C17DC9768C1A4DC5BA1592ED5C1D591B"     //Passo Pordoi
                && districtid != "79CBAAA0513331D18F1400A02427D15E"     //not South Tyrol
            )
            {
                var districtquery = QueryFactory
                    .Query("districts")
                    .Select("data")
                    .Where("id", districtid.ToUpper());
                var district = await districtquery.GetObjectSingleAsync<District>();

                var districtnames = (from x in district?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var munquery = QueryFactory
                    .Query("municipalities")
                    .Select("data")
                    .Where("id", district?.MunicipalityId?.ToUpper());
                var municipality = await munquery.GetObjectSingleAsync<Municipality>();

                var municipalitynames = (from x in municipality?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var tvquery = QueryFactory
                    .Query("tvs")
                    .Select("data")
                    .Where("id", district?.TourismvereinId?.ToUpper());
                var tourismverein = await tvquery.GetObjectSingleAsync<Tourismverein>();

                var tourismvereinnames = (from x in tourismverein?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var regquery = QueryFactory
                    .Query("regions")
                    .Select("data")
                    .Where("id", district?.RegionId?.ToUpper());
                var region = await regquery.GetObjectSingleAsync<Region>();
                var regionnames = new Dictionary<string, string?>();

                if (region != null)
                {
                    regionnames = (from x in region?.Detail select x).ToDictionary(
                        x => x.Key,
                        x => x.Value.Title
                    );
                }

                mylocinfo.DistrictInfo = new DistrictInfoLinked()
                {
                    Id = district?.Id,
                    Name = districtnames,
                };
                mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked()
                {
                    Id = municipality?.Id,
                    Name = municipalitynames,
                };
                mylocinfo.TvInfo = new TvInfoLinked()
                {
                    Id = tourismverein?.Id,
                    Name = tourismvereinnames,
                };
                mylocinfo.RegionInfo = new RegionInfoLinked()
                {
                    Id = region?.Id,
                    Name = regionnames,
                };
            }
            return mylocinfo;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoMunicipality(
            QueryFactory QueryFactory,
            string municipalityid
        )
        {
            if (municipalityid == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            var munquery = QueryFactory
                .Query("municipalities")
                .Select("data")
                .Where("id", municipalityid.ToUpper());
            var municipality = await munquery.GetObjectSingleAsync<Municipality>();

            var municipalitynames = (from x in municipality?.Detail select x).ToDictionary(
                x => x.Key,
                x => x.Value.Title
            );

            var tvquery = QueryFactory
                .Query("tvs")
                .Select("data")
                .Where("id", municipality?.TourismvereinId?.ToUpper());
            var tourismverein = await tvquery.GetObjectSingleAsync<Tourismverein>();

            var tourismvereinnames = (from x in tourismverein?.Detail select x).ToDictionary(
                x => x.Key,
                x => x.Value.Title
            );

            var regquery = QueryFactory
                .Query("regions")
                .Select("data")
                .Where("id", municipality?.RegionId?.ToUpper());
            var region = await regquery.GetObjectSingleAsync<Region>();
            var regionnames = new Dictionary<string, string?>();

            if (region != null)
            {
                regionnames = (from x in region?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );
            }

            mylocinfo.DistrictInfo = new DistrictInfoLinked();
            mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked()
            {
                Id = municipality?.Id,
                Name = municipalitynames,
            };
            mylocinfo.TvInfo = new TvInfoLinked()
            {
                Id = tourismverein?.Id,
                Name = tourismvereinnames,
            };
            mylocinfo.RegionInfo = new RegionInfoLinked() { Id = region?.Id, Name = regionnames };

            return mylocinfo;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoTourismAssociation(
            QueryFactory QueryFactory,
            string tvid
        )
        {
            if (tvid == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            var tvquery = QueryFactory.Query("tvs").Select("data").Where("id", tvid.ToUpper());
            var tourismverein = await tvquery.GetObjectSingleAsync<Tourismverein>();

            var tourismvereinnames = (from x in tourismverein?.Detail select x).ToDictionary(
                x => x.Key,
                x => x.Value.Title
            );

            var regquery = QueryFactory
                .Query("regions")
                .Select("data")
                .Where("id", tourismverein?.RegionId?.ToUpper());
            var region = await regquery.GetObjectSingleAsync<Region>();
            var regionnames = new Dictionary<string, string?>();

            if (region != null)
            {
                regionnames = (from x in region?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );
            }

            mylocinfo.DistrictInfo = new DistrictInfoLinked();
            mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked();
            mylocinfo.TvInfo = new TvInfoLinked()
            {
                Id = tourismverein?.Id,
                Name = tourismvereinnames,
            };
            mylocinfo.RegionInfo = new RegionInfoLinked() { Id = region?.Id, Name = regionnames };

            return mylocinfo;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoRegion(
            QueryFactory QueryFactory,
            string regionid
        )
        {
            if (regionid == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            var regquery = QueryFactory
                .Query("regions")
                .Select("data")
                .Where("id", regionid.ToUpper());
            var region = await regquery.GetObjectSingleAsync<Region>();
            var regionnames = new Dictionary<string, string?>();

            if (region != null)
            {
                regionnames = (from x in region?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );
            }

            mylocinfo.DistrictInfo = new DistrictInfoLinked();
            mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked();
            mylocinfo.TvInfo = new TvInfoLinked();
            mylocinfo.RegionInfo = new RegionInfoLinked() { Id = region?.Id, Name = regionnames };

            return mylocinfo;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoArea(
            QueryFactory QueryFactory,
            string areaid
        )
        {
            if (areaid == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            var areaquery = QueryFactory
                .Query("areas")
                .Select("data")
                .Where("id", areaid.ToUpper());
            var area = await areaquery.GetObjectSingleAsync<Area>();

            var tvquery = QueryFactory
                .Query("tvs")
                .Select("data")
                .Where("id", area?.TourismvereinId.ToUpper());
            var tourismverein = await tvquery.GetObjectSingleAsync<Tourismverein>();

            var tourismvereinnames = (from x in tourismverein?.Detail select x).ToDictionary(
                x => x.Key,
                x => x.Value.Title
            );

            var regquery = QueryFactory
                .Query("regions")
                .Select("data")
                .Where("id", area?.RegionId?.ToUpper());
            var region = await regquery.GetObjectSingleAsync<Region>();
            var regionnames = new Dictionary<string, string?>();

            if (region != null)
            {
                regionnames = (from x in region?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );
            }

            mylocinfo.DistrictInfo = new DistrictInfoLinked();
            mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked();
            mylocinfo.TvInfo = new TvInfoLinked()
            {
                Id = tourismverein?.Id,
                Name = tourismvereinnames,
            };
            mylocinfo.RegionInfo = new RegionInfoLinked() { Id = region?.Id, Name = regionnames };

            return mylocinfo;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoDistrict_Siag(
            QueryFactory QueryFactory,
            string? districtid_siag
        )
        {
            if (districtid_siag == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            var districtquery = QueryFactory
                .Query("districts")
                .Select("data")
                .WhereRaw("data->>'SiagId' = $$", districtid_siag);

            var district = await districtquery.GetObjectSingleAsync<District>();

            if (district != null)
            {
                var districtnames = (from x in district?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var munquery = QueryFactory
                    .Query("municipalities")
                    .Select("data")
                    .Where("id", district?.MunicipalityId?.ToUpper());
                var municipality = await munquery.GetObjectSingleAsync<Municipality>();

                var municipalitynames = (from x in municipality?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var tvquery = QueryFactory
                    .Query("tvs")
                    .Select("data")
                    .Where("id", district?.TourismvereinId?.ToUpper());
                var tourismverein = await tvquery.GetObjectSingleAsync<Tourismverein>();

                var tourismvereinnames = (from x in tourismverein?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var regquery = QueryFactory
                    .Query("regions")
                    .Select("data")
                    .Where("id", district?.RegionId?.ToUpper());
                var region = await regquery.GetObjectSingleAsync<Region>();
                var regionnames = new Dictionary<string, string?>();

                if (region != null)
                {
                    regionnames = (from x in region?.Detail select x).ToDictionary(
                        x => x.Key,
                        x => x.Value.Title
                    );
                }

                mylocinfo.DistrictInfo = new DistrictInfoLinked()
                {
                    Id = district?.Id,
                    Name = districtnames,
                };
                mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked()
                {
                    Id = municipality?.Id,
                    Name = municipalitynames,
                };
                mylocinfo.TvInfo = new TvInfoLinked()
                {
                    Id = tourismverein?.Id,
                    Name = tourismvereinnames,
                };
                mylocinfo.RegionInfo = new RegionInfoLinked()
                {
                    Id = region?.Id,
                    Name = regionnames,
                };
            }

            return mylocinfo;
        }

        public static async Task<LocationInfoLinked> GetTheLocationInfoMunicipality_Siag(
            QueryFactory QueryFactory,
            string? municipalityid_siag
        )
        {
            if (municipalityid_siag == null)
                return new LocationInfoLinked();

            LocationInfoLinked mylocinfo = new LocationInfoLinked();

            var municipalityquery = QueryFactory
                .Query("municipalities")
                .Select("data")
                .WhereRaw("data->>'SiagId' = $$", municipalityid_siag);

            var municipality = await municipalityquery.GetObjectSingleAsync<District>();

            if (municipality != null)
            {
                var municipalitynames = (from x in municipality?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var tvquery = QueryFactory
                    .Query("tvs")
                    .Select("data")
                    .Where("id", municipality?.TourismvereinId?.ToUpper());
                var tourismverein = await tvquery.GetObjectSingleAsync<Tourismverein>();

                var tourismvereinnames = (from x in tourismverein?.Detail select x).ToDictionary(
                    x => x.Key,
                    x => x.Value.Title
                );

                var regquery = QueryFactory
                    .Query("regions")
                    .Select("data")
                    .Where("id", municipality?.RegionId?.ToUpper());
                var region = await regquery.GetObjectSingleAsync<Region>();

                var regionnames = new Dictionary<string, string?>();

                if (region != null)
                {
                    regionnames = (from x in region?.Detail select x).ToDictionary(
                        x => x.Key,
                        x => x.Value.Title
                    );
                }

                //mylocinfo.DistrictInfo = new DistrictInfoLinked() { Id = district?.Id, Name = districtnames };
                mylocinfo.MunicipalityInfo = new MunicipalityInfoLinked()
                {
                    Id = municipality?.Id,
                    Name = municipalitynames,
                };
                mylocinfo.TvInfo = new TvInfoLinked()
                {
                    Id = tourismverein?.Id,
                    Name = tourismvereinnames,
                };
                mylocinfo.RegionInfo = new RegionInfoLinked()
                {
                    Id = region?.Id,
                    Name = regionnames,
                };
            }

            return mylocinfo;
        }

        public static bool ObjectAndStringNullCheck(object myObject)
        {
            bool isnull = true;
            foreach (var myobject in myObject.GetType().GetProperties())
            {
                if (myobject.PropertyType == typeof(string))
                {
                    if (!string.IsNullOrEmpty((string)myobject.GetValue(myObject)))
                        isnull = false;
                }
                else if (myobject.GetValue(myObject) != null)
                    isnull = false;
            }

            return isnull;
        }




        /// <summary>
        /// Recreate LocationInfo by passing queryFactory and querying the DB for each
        /// </summary>
        /// <param name="oldlocationinfo"></param>
        /// <param name="queryFactory"></param>
        /// <returns></returns>
        public static async Task UpdateDistanceCalculation<T>(this T mydata, QueryFactory queryFactory, 
            string? districtid = null, 
            string? municipalityid = null            
        ) where T : IDistanceInfoAware
        {
            try
            {
                if (mydata != null)
                {
                    if(districtid == null && municipalityid == null && mydata is IHasLocationInfoLinked)
                    {
                        if((mydata as IHasLocationInfoLinked).LocationInfo != null && (mydata as IHasLocationInfoLinked).LocationInfo.DistrictInfo != null)
                            districtid = (mydata as IHasLocationInfoLinked).LocationInfo.DistrictInfo.Id;
                        if ((mydata as IHasLocationInfoLinked).LocationInfo != null && (mydata as IHasLocationInfoLinked).LocationInfo.MunicipalityInfo != null)
                            municipalityid = (mydata as IHasLocationInfoLinked).LocationInfo.MunicipalityInfo.Id;
                    }


                    if(!String.IsNullOrEmpty(districtid))
                    {
                        var districtgps = await queryFactory
                        .Query()
                        .Select("gen_latitude", "gen_longitude")
                        .From("districts")
                        .Where("id", districtid)
                        .GetAsync<GenCoordinate>();

                        if(districtgps.FirstOrDefault() != null && districtgps.FirstOrDefault().gen_latitude != null && districtgps.FirstOrDefault().gen_longitude != null)
                        {
                            if(mydata is IGpsInfo)
                                mydata.ExtendGpsInfoToDistanceCalculation("district", districtgps.FirstOrDefault().gen_latitude, districtgps.FirstOrDefault().gen_longitude);
                            if (mydata is IGPSInfoAware)
                                mydata.ExtendGpsInfoToDistanceCalculationList("district", districtgps.FirstOrDefault().gen_latitude, districtgps.FirstOrDefault().gen_longitude);
                        }
                    }
                    if (!String.IsNullOrEmpty(municipalityid))
                    {
                        var mungps = await queryFactory
                        .Query()
                        .Select("gen_latitude","gen_longitude")
                        .From("municipalities")
                        .Where("id", municipalityid)
                        .GetAsync<GenCoordinate>();

                        if (mungps.FirstOrDefault() != null && mungps.FirstOrDefault().gen_latitude != null && mungps.FirstOrDefault().gen_longitude != null)
                        {
                            if (mydata is IGpsInfo)
                                mydata.ExtendGpsInfoToDistanceCalculation("municipality", mungps.FirstOrDefault().gen_latitude, mungps.FirstOrDefault().gen_longitude);
                            if (mydata is IGPSInfoAware)
                                mydata.ExtendGpsInfoToDistanceCalculationList("municipality", mungps.FirstOrDefault().gen_latitude, mungps.FirstOrDefault().gen_longitude);
                        }
                    }
                }                
            }
            catch (Exception ex)
            {
                
            }
        }

        ////Sonderfall mehrere Areas
        //public static LocationInfo GetTheLocationInfoAreas(NpgsqlConnection conn, List<string> areaids, string owner)
        //{
        //    LocationInfo mylocinfo = new LocationInfo();

        //    foreach (string areaid in areaids)
        //    {

        //        //Query auf District mit include auf alle
        //        if (areaid != null)
        //        {

        //            var area = PostgresSQLHelper.SelectFromTableDataAsObject<Area>(conn, "areas", "*", "id LIKE '" + areaid + "'", "", 0, null).FirstOrDefault();

        //            if (area != null)
        //            {
        //                if (area.RegionId == owner || area.TourismvereinId == owner)
        //                {

        //                    Dictionary<string, string> areanames = new Dictionary<string, string>();
        //                    areanames.Add("de", area.Shortname);
        //                    areanames.Add("it", area.Shortname);
        //                    areanames.Add("en", area.Shortname);
        //                    areanames.Add("nl", area.Shortname);
        //                    areanames.Add("cs", area.Shortname);
        //                    areanames.Add("pl", area.Shortname);
        //                    areanames.Add("fr", area.Shortname);
        //                    areanames.Add("ru", area.Shortname);


        //                    mylocinfo.AreaInfo = new AreaInfo() { Id = area.Id, Name = areanames };

        //                    //var municipality = session.Load<Municipality>(area.MunicipalityId);
        //                    //var municipalitynames = (from x in municipality.Detail
        //                    //                         select x).ToDictionary(x => x.Key, x => x.Value.Title);

        //                    if (area.TourismvereinId != null)
        //                    {
        //                        var tourismverein = PostgresSQLHelper.SelectFromTableDataAsObject<Tourismverein>(conn, "tvs", "*", "id LIKE '" + area.TourismvereinId.ToUpper() + "'", "", 0, null).FirstOrDefault();
        //                        var tourismvereinnames = (from x in tourismverein.Detail
        //                                                  select x).ToDictionary(x => x.Key, x => x.Value.Title);

        //                        mylocinfo.TvInfo = new TvInfo() { Id = tourismverein.Id, Name = tourismvereinnames };
        //                    }


        //                    if (area.RegionId != null)
        //                    {
        //                        var region = PostgresSQLHelper.SelectFromTableDataAsObject<Region>(conn, "regions", "*", "id LIKE '" + area.RegionId.ToUpper() + "'", "", 0, null).FirstOrDefault();
        //                        var regionnames = (from x in region.Detail
        //                                           select x).ToDictionary(x => x.Key, x => x.Value.Title);

        //                        mylocinfo.RegionInfo = new RegionInfo() { Id = region.Id, Name = regionnames };
        //                    }

        //                    //mylocinfo.MunicipalityInfo = new MunicipalityInfo() { Id = municipality.Id, Name = municipalitynames };
        //                }
        //            }
        //        }
        //    }
        //    return mylocinfo;
        //}
    }

    public class GenCoordinate
    {
        public double gen_latitude { get; set; }
        public double gen_longitude { get; set; }
    }
}
