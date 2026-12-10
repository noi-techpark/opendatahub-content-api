<!--
SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>

SPDX-License-Identifier: CC0-1.0
-->

# Tag Optimizations

Status: analysis, nothing fixed yet. Based on the code in this repository and on the production API (`https://tourism.api.opendatahub.com/v1`), checked 2026-12-09.

Open points:

1. [`Active` is not set on many Tags](#1-active-is-not-set-on-many-tags)
2. [Lift Tags: duplicate gondola Tag](#2-lift-tags-duplicate-gondola-tag)
3. [Lift Tags: unmapped `liftCapacityType`](#3-lift-tags-unmapped-liftcapacitytype)
4. [Lift Tags: lifts not updated since the mapping was extended](#4-lift-tags-lifts-not-updated-since-the-mapping-was-extended)
5. [Committed `GenericTags.json` is outdated](#5-committed-generictagsjson-is-outdated)

---

## 1. `Active` is not set on many Tags

**Problem:** 631 of 2,084 Tags are `Active = false`. Most of them were never deactivated: `Active` is a non-nullable `bool` (`TagLinked` implements `IActivateable`), so it defaults to `false` whenever a Tag is created without setting it.

Check:

- `https://tourism.api.opendatahub.com/v1/Tag?rawfilter=eq(Active,false)&fields=Id,Source,Active&pagesize=-1` → 631
- `https://tourism.api.opendatahub.com/v1/Tag?rawfilter=eq(Active,true)&fields=Id,Source,Active&pagesize=-1` → 1,453

### Impact

No functional impact today. Nothing in the code filters Tags by `Active`:

- the Tag endpoint has no `active` parameter (only `rawfilter`);
- `JsonGeneratorHelper.GenerateJSONTaglist` builds `GenericTags.json` without an `Active` filter, so inactive Tags are still assigned on import (e.g. all lift Tags);
- `GenericTaggingHelper` and `FillTagsObject` ignore it.

But it is misleading: a client using `rawfilter=eq(Active,true)` misses almost all idm Tags, e.g. all lift Tags (`Mapping.idm.parent_id = 'lifts'`).

### Inactive Tags by source

| Source | Inactive | Active | Created/updated by | Cause | Action |
|---|---|---|---|---|---|
| `idm` | 459 | 1 | old ODHTag → Tag migrations (256 without update info), API client `a2415f28…` (97), `tag.modify` importer migrations (79), Databrowser (25) | **Never set.** Types: `ltscategory` (254), `odhcategory` (163), `facilitycodes_*` (41), `feature` (19), `idmredactionalcategory` (12), `category` (10). Only `guestcard` is active (set by hand). | set `Active = true` |
| `lts` – `seattype` | 9 | | `tag.modify` importer (`VenueSeatTypesToTags`) | **Never set** by the migration | set `Active = true` |
| `lts` – `cardtype` | 74 | | `LTSApiGuestCardImportHelper` | **Intentional:** copied from LTS `isActive` | none |
| `lts` – `eventtag` | 1 | | `LTSApiEventTagsImportHelper` | **Intentional:** copied from LTS `isActive` | none |
| `urbangreen` | 50 | 0 | API client `cfbe2774…` | **Never set:** created via API without `Active` | set `Active = true`, tell the client |
| `announcement` (`traffic-event:*`) | 20 | 0 | API clients `cfbe2774…`, `de796c6c…` | **Never set:** created via API without `Active` | set `Active = true`, tell the client |
| `trip` (`trip:flight`) | 1 | 0 | API client `f2943f0f…` | **Never set** | set `Active = true` |
| `siag` (`siag:museum:*`) | 12 | 62 | SIAG museum importer v2 (not in this repo) | Probably intentional, to be confirmed with the importer owner | check |
| `noi` (`noicommunitycategory`) | 5 | 46 | Databrowser (`localhost:3000`, rthoeni) | Unclear: saved without the flag or deactivated by hand | check |

Summary: about 75 are really inactive (LTS, probably SIAG); about 556 were never set.

### Where `Active` is forgotten in code

- `OdhApiImporter/Helpers/CUSTOM/CustomDataOperation.cs`: `EventTopicsToTags`, `EventShortTypesToTags`, `GastronomyTypesToTags`, `VenueTypesToTags`, `VenueSeatTypesToTags`, `ArticleTypesToTags` create `TagLinked` without setting `Active`.
- Tag create via API (`TagController` POST/PUT): `Active` is taken from the body. If a client omits it, the Tag is inactive.
- The original ODHTag → Tag migration that created most idm Tags is no longer in the repo.

The LTS importers set it correctly: `LTSApiTagImportHelper` and `LTSApiEventTagsImportHelper` (`data.isActive`), `LTSApiTinImportHelper` (`true`), `LTSApiGuestCardImportHelper` (`data.isActive`).

### Fix

1. **One-off data fix:** a custom data operation (like `TagSourceFix` / `TagTypesFix`) that sets `Active = true` for:
   - all `Source = idm` Tags;
   - `Source = lts` with type `seattype`;
   - `Source` in `urbangreen`, `announcement`, `trip`.

   Do **not** touch LTS `cardtype` / `eventtag` (they come from LTS). Check `siag` and `noi` with their owners first.
2. **Migrations:** set `tag.Active = true` in the `*TypesToTags` methods in `CustomDataOperation.cs`.
3. **API:** decide whether a new Tag created via POST without `Active` should default to `true` (e.g. make the property nullable on input or set it in the controller). Otherwise API clients keep creating inactive Tags.
4. **Optional:** filter inactive Tags out of `GenericTags.json`, but only after step 1. Otherwise all idm Tags would stop being assigned.

---

## 2. Lift Tags: duplicate gondola Tag

Two idm Tags have `ODHTagIds = ["kabinenbahn"]`:

| Tag Id | TagName.en |
|---|---|
| `gondola lift` | Gondola lift |
| `cabinet train` | Gondola lift |

`GenericTaggingHelper.GenerateNewTagIds` adds **every** idm Tag whose `ODHTagIds` contains the SmgTag, so every gondola gets both TagIds. Production: all 92 LTS lifts with `liftType = gondolaRopeway` and all 96 DSS gondolas have both. 7 older LTS lifts without `liftType` (last changed 2024 – Jan 2026) only have `cabinet train`.

A list built from `Tag?rawfilter=eq(Mapping.idm.parent_id,'lifts')` shows "Gondola lift" twice.

**Fix:** decide which Id to keep (probably `gondola lift`), remove `kabinenbahn` from the other Tag's `ODHTagIds` (or delete it), then remove the old TagId from the lifts (re-import or a custom data operation).

## 3. Lift Tags: unmapped `liftCapacityType`

`AddActivitySpecialCases` in `OdhApiImporter/Helpers/LTSAPI/activity/LTSApiActivityImportHelper.cs` has no `case` for `chairliftWithCanopyForEightPersons` (8-seat chairlift with weather canopy / bubble). On production it occurs once: "Dolomiti" in Olang (`smgpoi44204128e0f7e3d1ad2898b8533a5da2`). It only gets `chairlift` from `liftType`, no capacity Tag.

**Fix:** add a case mapping it to `8er sessellift kuppelbar` (→ `chairlift 8 persons`), or create a separate Tag if the canopy matters.

Also note: the slope difficulty SmgTags `blau` / `rot` / `schwarz` added in the same method have no idm Tag, so no TagIds result from them.

## 4. Lift Tags: lifts not updated since the mapping was extended

9 of 22 LTS lifts with `liftCapacityType = lowProfileSkiLift` don't have `small ski lift`. All of them were last changed between Jan and Aug 2026; all 13 that have it changed in Nov/Dec 2026. The mapping was probably added later and these lifts were not saved again.

**Fix:** re-import the LTS lifts (or all LTS activities) once.

## 5. Committed `GenericTags.json` is outdated

`OdhApiImporter/json/GenericTags.json` in the repo is from Sep 2025 and doesn't contain e.g. `gondola lift`. At runtime the importer regenerates it from the database (`JsonGeneratorStartupService`), so this only affects local runs and tests. Either update it from time to time or stop committing it.

---

## Reference: LTS lift mapping → TagIds

From `AddActivitySpecialCases` (only for activities with LTS tag `E23AA37B2AE3477F96D1C0782195AFDF`), confirmed against production data.

| `Mapping.lts.liftType` | TagIds |
|---|---|
| `gondolaRopeway` | `gondola lift`, `cabinet train` |
| `chairlift` | `chairlift` |
| `skiLift` | `ski lift` |
| `cableCar` | `ropeway` |
| `detachableGondolaRopeway` | `orbit` |
| `skibus` | `skibus` |
| `inclinedLift` | `inclined elevator` |
| `conveyorBelt` | `moving carpet` |
| `undergroundRopeway` | `underground train` |
| `telemixLift` | `telemix` |
| `cableRailway` | `funicular railwaycog railway` |
| `train` | `train` |

| `Mapping.lts.liftCapacityType` | TagIds |
|---|---|
| `chairliftForOnePerson` | `chairlift 1 person` |
| `chairliftForTwoPersons` | `chairlift 2 persons` |
| `chairliftForThreePersons` | `chairlift 3 persons` |
| `chairliftForFourPersons` | `chairlift 4 persons` |
| `chairliftForSixPersons` | `chairlift 6 persons` |
| `chairliftForEightPersons` | `chairlift 8 persons` |
| `lowProfileSkiLift` | `small ski lift` |
| `chairliftWithCanopyForEightPersons` | none (see 3.) |

The lifts Tag list (`Tag?rawfilter=eq(Mapping.idm.parent_id,'lifts')`) also contains `not defined` (`nicht definiert`), which this mapping never assigns.
