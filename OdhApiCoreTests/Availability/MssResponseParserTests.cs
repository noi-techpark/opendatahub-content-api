// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using DataModel;
using MSS;
using Xunit;

namespace OdhApiCoreTests.Availability
{
    public class MssResponseParserTests
    {
        private const string HotelRid = "BD669B07C541E55D31721CCB6C837AC9";
        private const string AllServices = "price_ws,price_bb,price_hb,price_fb,price_ai";
        private static readonly DateTime Arrival = new DateTime(2026, 11, 19);

        #region IsFreeCancellation

        public static IEnumerable<object?[]> FreeCancellationCases =>
            new List<object?[]>
            {
                // refundable, refundable until arrival, no penalties
                new object?[] { Policy(1, "2026-11-19T23:59:59"), true },
                // refundable until after arrival
                new object?[] { Policy(1, "2026-11-25T00:00:00"), true },
                // refundable until before arrival, no penalties -> unclear what happens afterwards
                new object?[] { Policy(1, "2026-11-18T23:59:59"), false },
                // refundable until arrival but with penalties
                new object?[] { Policy(1, "2026-11-19T23:59:59", (40, 30)), false },
                // not refundable
                new object?[] { Policy(0, null, (100, 999)), false },
                // refundable without date
                new object?[] { Policy(1, null), false },
                // no cancel policy
                new object?[] { null, false },
            };

        [Theory]
        [MemberData(nameof(FreeCancellationCases))]
        public void IsFreeCancellation(CancelPolicy? policy, bool expected)
        {
            Assert.Equal(expected, ParseMssResponse.IsFreeCancellation(policy, Arrival));
        }

        #endregion

        #region Parser

        [Fact]
        public void OneRoom_CheapestFreeCancellationIsTheRateWithoutPenalties()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("71552", "11938077", 1, hb: 1400, cancelpolicy: "CP_PENALTY"),
                        Price("71552", "6504030", 1, hb: 1680, cancelpolicy: "CP_FREE"),
                    },
                    cancelpolicies: new[]
                    {
                        CancelPolicyXml("CP_PENALTY", 1, "2026-10-19T23:59:59", (70, 7), (40, 30)),
                        CancelPolicyXml("CP_FREE", 1, "2026-11-19T23:59:59"),
                    },
                    rooms: new[] { Room("71552", roomfree: 1) }
                )
            );

            var result = Parse(response, 1);

            var hotel = Assert.Single(result.MssResponseShort);
            Assert.Equal(1400, hotel.CheapestOffer_hb);
            Assert.Equal(1680, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_bb);
            Assert.True(hotel.AllRoomsFreeCancellation);

            var cheapest = Assert.Single(hotel.CheapestOfferDetail);
            Assert.Equal("11938077", Assert.Single(cheapest.CheapestRoomCombinationDetail).OfferId);

            var freecancellation = Assert.Single(hotel.CheapestOfferFreeCancellationDetail!);
            Assert.Equal("hb", freecancellation.Service);
            Assert.Equal("6504030", Assert.Single(freecancellation.CheapestRoomCombinationDetail).OfferId);
        }

        [Fact]
        public void TwoRooms_OneRoomWithoutFreeCancellation_AllRoomsFreeCancellationIsFalse()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "A", 1, hb: 1680, cancelpolicy: "CP_FREE"),
                        Price("2", "B", 2, hb: 900, cancelpolicy: "CP_NONREFUNDABLE"),
                    },
                    cancelpolicies: new[]
                    {
                        CancelPolicyXml("CP_FREE", 1, "2026-11-19T23:59:59"),
                        CancelPolicyXml("CP_NONREFUNDABLE", 0, null, (100, 999)),
                    },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            Assert.Equal(2580, hotel.CheapestOffer_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_hb);
            Assert.False(hotel.AllRoomsFreeCancellation);
            Assert.Empty(hotel.CheapestOfferFreeCancellationDetail!);
        }

        [Fact]
        public void TwoRooms_CheaperCombinationHasPenalties_FreeCancellationUsesMoreExpensiveCombination()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "PENALTY", 1, hb: 1400, cancelpolicy: "CP_PENALTY"),
                        Price("1", "FREE", 1, hb: 1680, cancelpolicy: "CP_FREE"),
                        Price("2", "PENALTY", 2, hb: 900, cancelpolicy: "CP_PENALTY"),
                        Price("2", "FREE", 2, hb: 950, cancelpolicy: "CP_FREE"),
                    },
                    cancelpolicies: new[]
                    {
                        CancelPolicyXml("CP_PENALTY", 1, "2026-10-19T23:59:59", (40, 30)),
                        CancelPolicyXml("CP_FREE", 1, "2026-11-19T23:59:59"),
                    },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            Assert.Equal(2300, hotel.CheapestOffer_hb);
            Assert.Equal(2630, hotel.CheapestOfferFreeCancellation_hb);
            Assert.True(hotel.AllRoomsFreeCancellation);

            var combination = Assert.Single(hotel.CheapestOfferFreeCancellationDetail!);
            Assert.Equal(new[] { 1, 2 }, combination.CheapestRoomCombinationDetail.Select(x => x.RoomSeq).OrderBy(x => x));
            Assert.All(combination.CheapestRoomCombinationDetail, x => Assert.Equal("FREE", x.OfferId));
        }

        [Fact]
        public void TwoRooms_OnlyOneFreeRoomOfTheFreeCancellationRoomType_AllRoomsFreeCancellationIsFalse()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "FREE", 1, hb: 1680, cancelpolicy: "CP_FREE"),
                        Price("1", "FREE", 2, hb: 1680, cancelpolicy: "CP_FREE"),
                        Price("2", "PENALTY", 1, hb: 900, cancelpolicy: "CP_PENALTY"),
                        Price("2", "PENALTY", 2, hb: 900, cancelpolicy: "CP_PENALTY"),
                    },
                    cancelpolicies: new[]
                    {
                        CancelPolicyXml("CP_PENALTY", 1, "2026-10-19T23:59:59", (40, 30)),
                        CancelPolicyXml("CP_FREE", 1, "2026-11-19T23:59:59"),
                    },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            //room 2 is only free once, so the cheapest combination is room 2 (900) + room 1 (1680)
            Assert.Equal(2580, hotel.CheapestOffer_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_hb);
            Assert.False(hotel.AllRoomsFreeCancellation);
        }

        [Fact]
        public void WithoutCancelPolicies_FreeCancellationFieldsAreNull()
        {
            //detail=0 -> MSS does not deliver cancel policies
            var response = Response(
                Channel(
                    prices: new[] { Price("1", "A", 1, hb: 1400) },
                    cancelpolicies: null,
                    rooms: new[] { Room("1", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 1).MssResponseShort);

            Assert.Equal(1400, hotel.CheapestOffer_hb);
            Assert.Null(hotel.CheapestOfferFreeCancellation_hb);
            Assert.Null(hotel.AllRoomsFreeCancellation);
            Assert.Null(hotel.CheapestOfferFreeCancellationDetail);
        }

        [Fact]
        public void CancelPolicyWithoutPaymentTerm_IsParsed()
        {
            //Regression: cancel_policy_id without payment_term_id / payment_terms made the whole result null
            var response = Response(
                Channel(
                    prices: new[] { Price("1", "A", 1, hb: 1680, cancelpolicy: "CP_FREE") },
                    cancelpolicies: new[] { CancelPolicyXml("CP_FREE", 1, "2026-11-19T23:59:59") },
                    rooms: new[] { Room("1", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 1).MssResponseShort);

            var room = Assert.Single(hotel.RoomDetails);
            Assert.Null(room.PaymentTerm);
            Assert.Equal("CP_FREE", room.CancelPolicy?.Id);
            Assert.Equal(1680, hotel.CheapestOfferFreeCancellation_hb);
        }

        [Fact]
        public void PenaltyDatefrom_IsParsed()
        {
            var response = Response(
                Channel(
                    prices: new[] { Price("1", "A", 1, hb: 1400, cancelpolicy: "CP") },
                    cancelpolicies: new[]
                    {
                        new XElement(
                            "cancel_policy",
                            new XElement("id", "CP"),
                            new XElement("refundable", 0),
                            new XElement(
                                "penalties",
                                new XElement(
                                    "penalty",
                                    new XElement("percent", 50),
                                    new XElement("datefrom", "2026-11-01")
                                )
                            )
                        ),
                    },
                    rooms: new[] { Room("1", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 1).MssResponseShort);

            var penalty = Assert.Single(Assert.Single(hotel.RoomDetails).CancelPolicy!.Penalties);
            Assert.Equal(new DateTime(2026, 11, 1), penalty.Datefrom);
        }

        #endregion

        #region Helpers

        private static MssResult Parse(XElement response, int rooms)
        {
            var roompersons = Enumerable
                .Range(1, rooms)
                .Select(x => new MssRoom()
                {
                    RoomSeq = x.ToString(),
                    RoomType = "0",
                    Person = new List<string>() { "18", "18" },
                })
                .ToList();

            var result = ParseMssResponse.ParsemyMssResponse(
                "de",
                AllServices,
                response,
                new List<string>() { HotelRid },
                roompersons,
                "sinfo",
                "2",
                false,
                Arrival
            );

            Assert.NotNull(result);
            return result;
        }

        private static CancelPolicy Policy(int refundable, string? until, params (int percent, int daysarrival)[] penalties)
        {
            return new CancelPolicy()
            {
                Refundable = refundable,
                RefundableUntil = until != null ? DateTime.Parse(until, CultureInfo.InvariantCulture) : null,
                Penalties = penalties
                    .Select(x => new Penalty() { Percent = x.percent, Daysarrival = x.daysarrival })
                    .ToList(),
            };
        }

        private static XElement Response(XElement channel)
        {
            return new XElement(
                "root",
                new XElement("header", new XElement("result_id", "testresult")),
                new XElement(
                    "result",
                    new XElement(
                        "hotel",
                        new XElement("id", 9025),
                        new XElement("id_lts", HotelRid),
                        new XElement("bookable", 1),
                        channel
                    )
                )
            );
        }

        private static XElement Channel(XElement[] prices, XElement[]? cancelpolicies, XElement[] rooms)
        {
            return new XElement(
                "channel",
                new XElement("channel_id", "hgv"),
                new XElement("room_price", prices),
                cancelpolicies != null ? new XElement("cancel_policies", cancelpolicies) : null,
                new XElement("room_description", rooms)
            );
        }

        private static XElement Price(string roomid, string offerid, int roomseq, double hb, string? cancelpolicy = null)
        {
            return new XElement(
                "price",
                new XElement("room_id", roomid),
                new XElement("offer_id", offerid),
                new XElement("room_seq", roomseq),
                new XElement(
                    "price_total",
                    new XElement("price_hb", hb.ToString(CultureInfo.InvariantCulture))
                ),
                cancelpolicy != null ? new XElement("cancel_policy_id", cancelpolicy) : null
            );
        }

        private static XElement CancelPolicyXml(
            string id,
            int refundable,
            string? until,
            params (int percent, int daysarrival)[] penalties
        )
        {
            return new XElement(
                "cancel_policy",
                new XElement("id", id),
                new XElement("refundable", refundable),
                until != null ? new XElement("refundable_until", until) : null,
                new XElement("description", "test"),
                penalties.Length > 0
                    ? new XElement(
                        "penalties",
                        penalties.Select(x => new XElement(
                            "penalty",
                            new XElement("percent", x.percent),
                            new XElement("daysarrival", x.daysarrival)
                        ))
                    )
                    : null
            );
        }

        private static XElement Room(string roomid, int roomfree)
        {
            return new XElement(
                "room",
                new XElement("room_id", roomid),
                new XElement("title", "Doppelzimmer"),
                new XElement("room_free", roomfree)
            );
        }

        #endregion
    }
}
