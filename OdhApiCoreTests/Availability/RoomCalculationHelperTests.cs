// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DataModel;
using Helper;
using Xunit;

namespace OdhApiCoreTests.Availability
{
    public class RoomCalculationHelperTests
    {
        private static CheapestOffer Offer(int roomseq, string roomid, double price, int roomfree, string? offerid = null) =>
            new CheapestOffer()
            {
                RoomSeq = roomseq,
                RoomId = roomid,
                OfferId = offerid ?? roomid,
                Price = price,
                RoomFree = roomfree,
            };

        private static CheapestRoomCombination Calculate(List<CheapestOffer> offers, int rooms) =>
            RoomCalculationHelper.CalculateCheapestRooms(offers, rooms, "hb");

        [Fact]
        public void ScarceRoomType_UsesItForTheRoomWhereItSavesMost()
        {
            //X is free only once: greedy took X for room 1 and Z for room 2 (400)
            var result = Calculate(
                new()
                {
                    Offer(1, "X", 100, 1), Offer(1, "Y", 150, 5),
                    Offer(2, "X", 100, 1), Offer(2, "Z", 300, 5),
                },
                2
            );

            Assert.Equal(250, result.Price);
            Assert.Equal(new[] { "Y", "X" }, result.CheapestRoomCombinationDetail.Select(x => x.RoomId));
        }

        [Fact]
        public void ScarceRoomTypeWithTwoRates_CombinationIsFound()
        {
            //X is free only once with two rates: greedy found no combination at all (0)
            var result = Calculate(
                new()
                {
                    Offer(1, "X", 100, 1, "x1"), Offer(1, "Y", 150, 5),
                    Offer(2, "X", 100, 1, "x1"), Offer(2, "X", 120, 1, "x2"),
                },
                2
            );

            Assert.Equal(250, result.Price);
            Assert.Equal(new[] { "y", "x1" }, result.CheapestRoomCombinationDetail.Select(x => x.OfferId!.ToLower()));
        }

        [Fact]
        public void RoomTypeWithEnoughUnits_IsUsedForAllRooms()
        {
            var result = Calculate(
                new() { Offer(1, "X", 100, 2), Offer(1, "Y", 150, 5), Offer(2, "X", 100, 2), Offer(2, "Y", 150, 5) },
                2
            );

            Assert.Equal(200, result.Price);
            Assert.All(result.CheapestRoomCombinationDetail, x => Assert.Equal("X", x.RoomId));
        }

        [Fact]
        public void NotEnoughUnits_ReturnsEmptyCombination()
        {
            var result = Calculate(new() { Offer(1, "X", 100, 1), Offer(2, "X", 100, 1) }, 2);

            Assert.Empty(result.CheapestRoomCombinationDetail);
            Assert.Equal(0, result.Price);
        }

        [Fact]
        public void RequestedRoomWithoutOffer_ReturnsEmptyCombination()
        {
            var result = Calculate(new() { Offer(1, "X", 100, 5), Offer(1, "Y", 120, 5) }, 2);

            Assert.Empty(result.CheapestRoomCombinationDetail);
        }

        [Fact]
        public void RoomTypeWithoutFreeUnits_IsNotUsed()
        {
            var result = Calculate(
                new() { Offer(1, "X", 50, 0), Offer(1, "Y", 150, 5), Offer(2, "Y", 150, 5) },
                2
            );

            Assert.Equal(300, result.Price);
        }

        [Fact]
        public void ResultIsOrderedByRoomSeqAndHasService()
        {
            var result = Calculate(
                new()
                {
                    Offer(1, "X", 100, 1), Offer(1, "Y", 150, 5),
                    Offer(2, "X", 100, 1), Offer(2, "Z", 300, 5),
                    Offer(3, "X", 100, 1),
                },
                3
            );

            Assert.Equal("hb", result.Service);
            Assert.Equal(new[] { 1, 2, 3 }, result.CheapestRoomCombinationDetail.Select(x => x.RoomSeq));
            //room 3 has only X, so room 1 takes Y and room 2 takes Z
            Assert.Equal(550, result.Price);
        }

        [Fact]
        public void RandomRequests_SameResultAsBruteForce()
        {
            var random = new Random(4711);

            for (int run = 0; run < 2000; run++)
            {
                int rooms = random.Next(2, 5);
                var roomtypes = Enumerable
                    .Range(0, random.Next(1, 6))
                    .Select(x => (id: "R" + x, free: random.Next(0, 3)))
                    .ToList();

                var offers = new List<CheapestOffer>();
                for (int seq = 1; seq <= rooms; seq++)
                    foreach (var roomtype in roomtypes)
                        for (int rate = 0; rate < random.Next(0, 3); rate++)
                            offers.Add(Offer(seq, roomtype.id, random.Next(10, 60) * 10, roomtype.free, $"{roomtype.id}-{rate}"));

                var result = Calculate(offers, rooms);
                var expected = BruteForce(offers, rooms);

                Assert.Equal(expected, result.Price);
                if (expected > 0)
                {
                    Assert.Equal(Enumerable.Range(1, rooms), result.CheapestRoomCombinationDetail.Select(x => x.RoomSeq));
                    Assert.All(
                        result.CheapestRoomCombinationDetail.GroupBy(x => x.RoomId),
                        x => Assert.True(x.Count() <= x.First().RoomFree)
                    );
                }
            }
        }

        [Fact]
        public void ManyRoomsAndRoomTypes_IsFast()
        {
            //10 requested rooms, 40 room types with 1 unit each and 3 rates: brute force would be 120^10 combinations
            var random = new Random(42);
            var offers = new List<CheapestOffer>();
            for (int seq = 1; seq <= 10; seq++)
                for (int roomtype = 0; roomtype < 40; roomtype++)
                    for (int rate = 0; rate < 3; rate++)
                        offers.Add(Offer(seq, "R" + roomtype, random.Next(100, 120), 1, $"R{roomtype}-{rate}"));

            var stopwatch = Stopwatch.StartNew();
            var result = Calculate(offers, 10);
            stopwatch.Stop();

            Assert.Equal(10, result.CheapestRoomCombinationDetail.Count);
            Assert.True(stopwatch.ElapsedMilliseconds < 500, $"took {stopwatch.ElapsedMilliseconds} ms");
        }

        //Reference: try every combination
        private static double BruteForce(List<CheapestOffer> offers, int rooms)
        {
            double best = double.MaxValue;
            var used = new Dictionary<string, int>();

            void Search(int seq, double price)
            {
                if (seq > rooms)
                {
                    best = Math.Min(best, price);
                    return;
                }

                foreach (var offer in offers.Where(x => x.RoomSeq == seq))
                {
                    used.TryGetValue(offer.RoomId, out int count);
                    if (count >= offer.RoomFree)
                        continue;

                    used[offer.RoomId] = count + 1;
                    Search(seq + 1, price + offer.Price);
                    used[offer.RoomId] = count;
                }
            }

            Search(1, 0);
            return best == double.MaxValue ? 0 : best;
        }
    }
}
