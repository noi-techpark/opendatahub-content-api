<!--
SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>

SPDX-License-Identifier: CC0-1.0
-->

# AccommodationAvailable: Free Cancellation fields

Working notes for branch `feat/availabilityextensions` (status 2026-12-01). Resume from **Next steps**.

## 1. Request

The requester (suedtirol.info) asked whether `POST /v1/AccommodationAvailable` could return two more values for bookable accommodations (MSS / HGV):

1. the lowest price with free cancellation for each board
2. whether every requested room can be booked with free cancellation

Our first answer: feasible, 4–16 h. We proposed `CheapestOfferFreeCancellation_ws/_bb/_hb/_fb/_ai`, `AllRoomsFreeCancellation` and `CheapestOfferFreeCancellationDetail`, and asked what "free cancellation" means.

### Requester answer

> The conditions to show "Free cancellation" on suedtirol.info are:
> - any room has a `CancelPolicy` with `Refundable` = 1 and `RefundableUntil` not null
> - AND for each room, `PaymentTerm.Methods` (bitmask) includes payment method `2` or `32`
>
> → then the acco has free cancellation for us.
>
> - Add `CheapestOfferFreeCancellation_XY` with these rules, and also `CheapestOfferFreeCancellation` (without board).
> - `AllRoomsFreeCancellation` = true if there is AT LEAST one offer for each room with free cancellation.
> - Unclear to them: what `CheapestRoomCombination` / `CheapestOfferFreeCancellationDetail` are for. They only see `CheapestRoomCombinationDetail` and don't use it.

## 2. Current state of the branch

Commit `66086554` ("adding new fields and logic"). Main was merged in afterwards (`5abfdfd1`). The branch builds on .NET 10, and unit tests pass (61, of which 14 are new in `OdhApiCoreTests/Availability/MssResponseParserTests.cs`).

- `DataModel/hgv/MssResponse.cs`: `CheapestOfferFreeCancellation`, `CheapestOfferFreeCancellation_ws/_bb/_hb/_fb/_ai`, `CheapestOffer.OfferId` (`AllRoomsFreeCancellation` and `CheapestOfferFreeCancellationDetail` were removed again, see update below)
- `MSS/Parser/ParseMssResponse.cs`:
  - `IsFreeCancellation`, `AddFreeCancellationOffers`, `SetCheapestFreeCancellationOffers`
  - also a bug fix: `Penalty.Datefrom` was parsed but never assigned
- `MSS/GetMssData.cs`: passes `arrival` to the parser
- Only evaluated with MSS v2 + `detail=1`. Only then does MSS deliver cancel policies and payment terms (offer_details bitmask `1343801`, see `OdhApiCore/Controllers/helper/MssHelper.cs`). Otherwise the new fields are `null`.

**Update 2026-12-01 (after second requester feedback):**
- `IsFreeCancellation(RoomDetails room)`, per room offer: `Refundable == 1 && RefundableUntil != null && (PaymentTerm.Methods & (2|32)) != 0`
- `arrival` parameter removed again from `GetMssData`/`ParseMssResponse`
- `CheapestOfferFreeCancellation_XY`: cheapest complete combination per board, using only free-cancellation offers (`0` = none)
- `CheapestOfferFreeCancellation`: cheapest complete combination for all requested rooms, using only free-cancellation offers, **each room may have a different board** (every board price of an offer is a separate candidate). `> 0` means the acco can be booked with free cancellation.
- **Removed** on requester request: `AllRoomsFreeCancellation` (redundant: same as `CheapestOfferFreeCancellation > 0`) and `CheapestOfferFreeCancellationDetail` (not used).
- `RoomFree` is respected (via `RoomCalculationHelper`, counted per `RoomId`), the same as for `CheapestOffer_XY`.
- Room combination fix (`Helper/RoomCalculationHelper.cs`, affects `CheapestOffer`, `CheapestOffer_XY` and the free cancellation values for 2+ rooms): the old calculation was greedy (requested room with fewest offers first, cheapest room type with free units, no backtracking). With scarce room types it returned too high prices, e.g. room1 {X 100, Y 150}, room2 {X 100, Z 300}, X free once → 400 instead of 250, or no combination at all (hotel dropped from the result) if a room type has several rates. Now exact branch and bound, bounded in CPU/memory: per requested room only the cheapest offer per room type and only the cheapest `rooms` room types are candidates, greedy result as starting upper bound, pruning with a lower bound, at most 100000 steps. Tests in `OdhApiCoreTests/Availability/RoomCalculationHelperTests.cs` (incl. 2000 random requests compared with brute force and a 10 rooms / 40 room types timing test, about 2 ms).
- Tests: 27 availability tests pass, 74 unit tests in total.

## 3. Findings from real MSS responses

Direct MSS `getHotelList` request, version 2.0, `offer_details` 1343801, `hotel_details` 524800, channel `hgv`, 2 adults, first 300 ids of `AccosBookable.json`:
- 2026-11-27 → 2026-11-30: 52 hotels with an offer, 201 room offers
- 2027-01-10 → 2027-01-17: 96 hotels with an offer, 509 room offers

### 3.1 Linking

Every room offer (`price` element) references `cancel_policy_id` and `payment_term_id` of the channel's `cancel_policies` / `payment_terms`, so both are known **per room offer**. Every offer was linked.

### 3.2 `payment_term.methods` bitmask

The meaning comes from the `description` texts and `prepayment` values, not from MSS documentation:

| Bit | Meaning | prepayment |
|---|---|---|
| 1 | Deposit by credit card | 10–50 % |
| 2 | **No prepayment**, pay at accommodation; credit card required as guarantee (validity check) | 0 |
| 4 | Deposit by bank transfer | 10–50 % |
| 8 | Full amount immediately by credit card | 100 % (or alternative to deposit) |
| 16 | Full amount immediately by bank transfer | 100 % (or alternative to deposit) |
| 32 | **No prepayment**, pay at accommodation; no credit card required | 0 |

Observed values: 4 (41×), 5 (23×), 29 (19×), 20 (18×), 2 (12×), 32 (12×), 1 (10×), 9 (7×), 16 (7×), 8 (2×), 24 (1×). `2` and `32` only ever appeared alone.

So "methods includes 2 or 32" means **nothing has to be paid at booking**. Deposits are mostly "kept entirely by the accommodation in case of cancellation". A few (methods 20) say the deposit is refunded within the free period, but the requester rule excludes those too. That's fine, it's their definition.

Sample payment term (methods 9):

```
<payment_term><id>329</id><owner_id>9658</owner_id><methods>9</methods><prepayment>30</prepayment><priority>50</priority>
<insurance>…</insurance><description>At the moment of reservation, you must pay a deposit of 30% via credit card. In case of
cancellation, the deposit will be kept entirely by the accommodation. … Alternatively, the total amount can be paid immediately by credit card.</description></payment_term>
```

### 3.3 `cancel_policy`

```
<cancel_policy><id>832</id><refundable>1</refundable><refundable_until>2026-12-10 23:59:59</refundable_until>
<penalties><penalty><percent>70</percent><datefrom>2027-01-03</datefrom><daysarrival>7</daysarrival></penalty>
<penalty><percent>60</percent><datefrom>2026-12-27</datefrom><daysarrival>14</daysarrival></penalty>
<penalty><percent>40</percent><datefrom>2026-12-11</datefrom><daysarrival>30</daysarrival></penalty></penalties>…</cancel_policy>
```

- `refundable_until` is the end of the free period, and the penalties start the day after. Almost all refundable policies have penalties, so the current rule ("no penalties") is far too strict.
- Combinations (refundable, has until, has penalties) over both periods:

  | Combination | Count | Meaning |
  |---|---|---|
  | `(1, yes, yes)` | 74 | refundable until a date, then penalties |
  | `(0, no, yes)` | 72 | not refundable |
  | `(1, yes, no)` | 4 | refundable with no penalties |
- Close to arrival, many policies are `refundable=0` because the free period has already passed.

### 3.4 How often the requester rule applies

Room offers by (refundable + until, methods 2/32):

| Period | (true, true) | (true, false) | (false, true) | (false, false) | Hotels with ≥1 free-cancellation offer | of which with no penalties |
|---|---|---|---|---|---|---|
| Nov 27–30 | 4 | 1 | 20 | 176 | 3 of 52 | 1 |
| Jan 10–17 | 133 | 269 | 0 | 107 | 16 of 96 | 2 |

## 4. Implementation plan (requester rule)

A room offer counts as free cancellation if:

```
CancelPolicy.Refundable == 1 && CancelPolicy.RefundableUntil != null
&& PaymentTerm != null && ((PaymentTerm.Methods & 2) != 0 || (PaymentTerm.Methods & 32) != 0)
```

1. Change `IsFreeCancellation(RoomDetails room)` to the rule above. `arrival` is no longer needed, so remove the parameter from `GetMssData`/`ParseMssResponse` again.
2. `CheapestOfferFreeCancellation_XY`: unchanged logic. Cheapest combination per board from free-cancellation offers only, valid only if it covers all requested rooms, else `0`.
3. New `CheapestOfferFreeCancellation`: the lowest `_XY` value > 0 (analogous to `CheapestOffer`), else `0`.
4. `AllRoomsFreeCancellation`: true if **for every requested `RoomSeq` at least one** free-cancellation offer exists, in any board. Open: should it also respect `RoomFree`, e.g. 2 rooms requested but only 1 free room of that type?
5. `CheapestOfferFreeCancellationDetail`: keep it optional, or drop it (see 5.).
6. Adapt the tests in `MssResponseParserTests.cs`: the payment-method cases (2, 32, 2+other, deposit-only), the new total field and the new `AllRoomsFreeCancellation` semantics.
7. Swagger / field docs: the fields are only filled with `detail=1`. `null` means not evaluated, `0` means no free-cancellation offer.
8. `DataModel` is a NuGet package (`opendatahub-datamodel-tourism` 3.0.0). The importer doesn't use these fields, so a new package version is only needed if other consumers want them.

Effort: about 2–4 h including tests, plus a test deploy and a real request with `detail=1`.

## 5. Open points / answer to requester

- Confirm the rule is evaluated **per room offer** (cancel policy and payment term of the same offer), not "any room refundable" plus "all rooms methods 2/32" checked separately.
- With their rule, an offer is "free cancellation" even if the free period ends long before arrival (e.g. free until 10 Dec for a 10 Jan arrival). This is what suedtirol.info shows ("free cancellation until …"), so OK.
- Explain `CheapestOfferDetail`: in JSON it's a list with one entry per board (`Service`, `Price`), each with `CheapestRoomCombinationDetail` listing the rooms (`RoomId`, `RoomSeq`, `Price`, now also `OfferId`) that make up that cheapest price. "CheapestRoomCombination" is only the C# class name. `CheapestOfferFreeCancellationDetail` would be the same for the free-cancellation prices, because that combination can consist of different rooms/offers than the overall cheapest. Optional: they can ignore it, or we drop it.
- Bits 2/32 were interpreted from the descriptions (see 3.2). Ideally confirm with the MSS documentation or HGV.

## Next steps

1. Answer the requester: change done, two fields removed, `RoomFree` is considered, room combination calculation fixed (see above).
2. Deploy to test and verify with `POST /v1/AccommodationAvailable?arrival=…&departure=…&roominfo=1-18,18&detail=1` (needs a token with `DataReader` or `AccoReader`).
3. Merge main again before the PR (the branch is behind main).
