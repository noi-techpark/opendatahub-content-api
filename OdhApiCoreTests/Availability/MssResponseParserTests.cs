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
        //Payment term methods (bitmask): 1 = deposit credit card, 4 = deposit bank transfer, 2/32 = no prepayment
        private const int Deposit = 1 | 4;
        private const int NoPrepaymentWithCreditCard = 2;
        private const int NoPrepayment = 32;

        #region IsFreeCancellation

        public static IEnumerable<object?[]> FreeCancellationCases =>
            new List<object?[]>
            {
                // refundable, no prepayment (credit card as guarantee)
                new object?[] { Policy(1, "2026-11-19T23:59:59"), NoPrepaymentWithCreditCard, true },
                // refundable, no prepayment (no credit card)
                new object?[] { Policy(1, "2026-11-19T23:59:59"), NoPrepayment, true },
                // refundable until a date with penalties afterwards, no prepayment
                new object?[] { Policy(1, "2026-10-19T23:59:59", (40, 30)), NoPrepayment, true },
                // refundable but deposit has to be paid
                new object?[] { Policy(1, "2026-11-19T23:59:59"), Deposit, false },
                // refundable, deposit or full payment (methods 29 = 1 + 4 + 8 + 16)
                new object?[] { Policy(1, "2026-11-19T23:59:59"), 29, false },
                // not refundable
                new object?[] { Policy(0, null, (100, 999)), NoPrepayment, false },
                // refundable without date
                new object?[] { Policy(1, null), NoPrepayment, false },
                // no payment term
                new object?[] { Policy(1, "2026-11-19T23:59:59"), null, false },
                // no cancel policy
                new object?[] { null, NoPrepayment, false },
            };

        [Theory]
        [MemberData(nameof(FreeCancellationCases))]
        public void IsFreeCancellation(CancelPolicy? policy, int? methods, bool expected)
        {
            var room = new RoomDetails()
            {
                CancelPolicy = policy,
                PaymentTerm = methods != null ? new PaymentTerm() { Methods = methods.Value } : null,
            };

            Assert.Equal(expected, ParseMssResponse.IsFreeCancellation(room));
        }

        #endregion

        #region Parser

        [Fact]
        public void OneRoom_CheapestFreeCancellationIsTheRateWithoutPrepayment()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("71552", "11938077", 1, hb: 1400, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                        Price("71552", "6504030", 1, hb: 1680, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                    },
                    cancelpolicies: new[] { CancelPolicyXml("CP", 1, "2026-10-19T23:59:59", (70, 7), (40, 30)) },
                    paymentterms: new[]
                    {
                        PaymentTermXml("PT_DEPOSIT", Deposit),
                        PaymentTermXml("PT_NOPREPAYMENT", NoPrepayment),
                    },
                    rooms: new[] { Room("71552", roomfree: 1) }
                )
            );

            var result = Parse(response, 1);

            var hotel = Assert.Single(result.MssResponseShort);
            Assert.Equal(1400, hotel.CheapestOffer_hb);
            Assert.Equal(1680, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_bb);
            Assert.Equal(1680, hotel.CheapestOfferFreeCancellation);

            var cheapest = Assert.Single(hotel.CheapestOfferDetail);
            Assert.Equal("11938077", Assert.Single(cheapest.CheapestRoomCombinationDetail).OfferId);
        }

        [Fact]
        public void OneRoom_CheapestOfferFreeCancellationIsTheLowestBoard()
        {
            var response = Response(
                Channel(
                    prices: new[] { Price("1", "A", 1, hb: 1680, bb: 1500, cancelpolicy: "CP", paymentterm: "PT") },
                    cancelpolicies: new[] { CancelPolicyXml("CP", 1, "2026-11-19T23:59:59") },
                    paymentterms: new[] { PaymentTermXml("PT", NoPrepaymentWithCreditCard) },
                    rooms: new[] { Room("1", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 1).MssResponseShort);

            Assert.Equal(1680, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(1500, hotel.CheapestOfferFreeCancellation_bb);
            Assert.Equal(1500, hotel.CheapestOfferFreeCancellation);
        }

        [Fact]
        public void TwoRooms_OneRoomWithoutFreeCancellation_NoFreeCancellationPrice()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "A", 1, hb: 1680, cancelpolicy: "CP_FREE", paymentterm: "PT"),
                        Price("2", "B", 2, hb: 900, cancelpolicy: "CP_NONREFUNDABLE", paymentterm: "PT"),
                    },
                    cancelpolicies: new[]
                    {
                        CancelPolicyXml("CP_FREE", 1, "2026-11-19T23:59:59"),
                        CancelPolicyXml("CP_NONREFUNDABLE", 0, null, (100, 999)),
                    },
                    paymentterms: new[] { PaymentTermXml("PT", NoPrepayment) },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            Assert.Equal(2580, hotel.CheapestOffer_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation);
        }

        [Fact]
        public void TwoRooms_CheaperCombinationNeedsDeposit_FreeCancellationUsesMoreExpensiveCombination()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "DEPOSIT", 1, hb: 1400, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                        Price("1", "FREE", 1, hb: 1680, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                        Price("2", "DEPOSIT", 2, hb: 900, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                        Price("2", "FREE", 2, hb: 950, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                    },
                    cancelpolicies: new[] { CancelPolicyXml("CP", 1, "2026-10-19T23:59:59", (40, 30)) },
                    paymentterms: new[]
                    {
                        PaymentTermXml("PT_DEPOSIT", Deposit),
                        PaymentTermXml("PT_NOPREPAYMENT", NoPrepayment),
                    },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            Assert.Equal(2300, hotel.CheapestOffer_hb);
            Assert.Equal(2630, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(2630, hotel.CheapestOfferFreeCancellation);
        }

        [Fact]
        public void TwoRooms_FreeCancellationInDifferentBoards_TotalMixesBoards()
        {
            //room 1 has free cancellation only with hb, room 2 only with bb -> no board covers both rooms
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "A", 1, hb: 1680, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                        Price("1", "B", 1, bb: 1500, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                        Price("2", "C", 2, hb: 900, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                        Price("2", "D", 2, bb: 800, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                    },
                    cancelpolicies: new[] { CancelPolicyXml("CP", 1, "2026-11-19T23:59:59") },
                    paymentterms: new[]
                    {
                        PaymentTermXml("PT_DEPOSIT", Deposit),
                        PaymentTermXml("PT_NOPREPAYMENT", NoPrepayment),
                    },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_bb);
            //room 1 with hb (1680) + room 2 with bb (800)
            Assert.Equal(2480, hotel.CheapestOfferFreeCancellation);
        }

        [Fact]
        public void TwoRooms_OnlyOneFreeRoomOfTheFreeCancellationRoomType_NoBoardPrice()
        {
            var response = Response(
                Channel(
                    prices: new[]
                    {
                        Price("1", "FREE", 1, hb: 1680, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                        Price("1", "FREE", 2, hb: 1680, cancelpolicy: "CP", paymentterm: "PT_NOPREPAYMENT"),
                        Price("2", "DEPOSIT", 1, hb: 900, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                        Price("2", "DEPOSIT", 2, hb: 900, cancelpolicy: "CP", paymentterm: "PT_DEPOSIT"),
                    },
                    cancelpolicies: new[] { CancelPolicyXml("CP", 1, "2026-11-19T23:59:59") },
                    paymentterms: new[]
                    {
                        PaymentTermXml("PT_DEPOSIT", Deposit),
                        PaymentTermXml("PT_NOPREPAYMENT", NoPrepayment),
                    },
                    rooms: new[] { Room("1", roomfree: 1), Room("2", roomfree: 1) }
                )
            );

            var hotel = Assert.Single(Parse(response, 2).MssResponseShort);

            //room 2 is only free once, so the cheapest combination is room 2 (900) + room 1 (1680)
            Assert.Equal(2580, hotel.CheapestOffer_hb);
            //room type 1 is only free once, so there is no complete free cancellation combination
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_hb);
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation);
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
            Assert.Null(hotel.CheapestOfferFreeCancellation);
        }

        [Fact]
        public void CancelPolicyWithoutPaymentTerm_IsParsedButNotFreeCancellation()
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
            Assert.Equal(0, hotel.CheapestOfferFreeCancellation_hb);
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
                false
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

        private static XElement Channel(
            XElement[] prices,
            XElement[]? cancelpolicies,
            XElement[] rooms,
            XElement[]? paymentterms = null
        )
        {
            return new XElement(
                "channel",
                new XElement("channel_id", "hgv"),
                new XElement("room_price", prices),
                cancelpolicies != null ? new XElement("cancel_policies", cancelpolicies) : null,
                paymentterms != null ? new XElement("payment_terms", paymentterms) : null,
                new XElement("room_description", rooms)
            );
        }

        private static XElement Price(
            string roomid,
            string offerid,
            int roomseq,
            double? hb = null,
            double? bb = null,
            string? cancelpolicy = null,
            string? paymentterm = null
        )
        {
            return new XElement(
                "price",
                new XElement("room_id", roomid),
                new XElement("offer_id", offerid),
                new XElement("room_seq", roomseq),
                new XElement(
                    "price_total",
                    hb != null ? new XElement("price_hb", hb.Value.ToString(CultureInfo.InvariantCulture)) : null,
                    bb != null ? new XElement("price_bb", bb.Value.ToString(CultureInfo.InvariantCulture)) : null
                ),
                cancelpolicy != null ? new XElement("cancel_policy_id", cancelpolicy) : null,
                paymentterm != null ? new XElement("payment_term_id", paymentterm) : null
            );
        }

        private static XElement PaymentTermXml(string id, int methods)
        {
            return new XElement(
                "payment_term",
                new XElement("id", id),
                new XElement("methods", methods),
                new XElement("prepayment", (methods & (2 | 32)) != 0 ? 0 : 30),
                new XElement("description", "test")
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
