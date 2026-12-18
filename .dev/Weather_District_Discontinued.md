<!--
SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>

SPDX-License-Identifier: CC0-1.0
-->

# Weather/District: SIAG service is discontinued

Status: SIAG confirmed on 2026-12-18 that the district weather is no longer updated. **SIAG shuts the service down on 2027-01-20.**

## Situation

- `v1/Weather/District` requests `https://api-weather.services.siag.it/api/v2/district/{1-7}/bulletin` live.
- SIAG has not updated this bulletin since **2026-12-11 09:00** (all 7 districts). The last forecast day is 2026-12-16.
- SIAG marks the dataset as deprecated and replaces it with the municipality weather ("Gemeindewetter"): https://data.civis.bz.it/de/dataset/southtyrolean-weatherservice-weatherdistricts
- The replacement is available as `v1/Weather/Municipality` (one ISTAT code per municipality).

## Solution

`Weather/District` is marked deprecated (`[Obsolete]`) and is filled from the municipality weather of the main municipality of each district
(`WeatherMunicipalityIstatCode` in `OdhApiCore/xml/BezirkWeather.xml`):

| District | Municipality |
|---|---|
| 1 Bozen, Überetsch und Unterland | Bozen 021008 |
| 2 Burggrafenamt | Meran 021051 |
| 3 Vinschgau | Schlanders 021093 |
| 4 Eisacktal und Sarntal | Klausen 021022 |
| 5 Wipptal | Sterzing 021115 |
| 6 Pustertal | Bruneck 021013 |
| 7 Ladinien | Abtei/Badia 021006 |

- The municipalities were chosen by comparing one year of district and municipality forecasts from `WeatherHistory`
  (2025-12 to 2026-12): the chosen municipality differs on average 1-2 °C from the old district value.
  For 4 and 7 the municipality fitting best was chosen (St. Ulrich was 2.7 °C too warm on the minimum temperature).
  The old district values were typical values, not the extremes of the district.
- Like before, the forecast starts today and contains up to 6 days (today + 5). The old district bulletin (09:00) did the same;
  the municipality weather delivers 5-6 days from today, depending on the model run.
- `RainFrom` and `RainTo` both contain the 24h precipitation sum. `SymbolId` is derived from the weather code (a = 30, b = 31, ...).
- No data for `Freeze`, `Thunderstorm` and `Part1`-`Part4`: they are set to 0.

## WeatherHistory (importer)

`OdhApiImporter/Helpers/SIAG/SiagWeatherImportHelper.cs` no longer requests the district weather. Instead it saves the
municipality weather of all municipalities with ISTAT code in the new field `WeatherMunicipality` (same format as
`WeatherForecast`, language `de`, `Id` = ISTAT code). `WeatherDistrict` stays empty for new entries; older entries keep it.
If SIAG cannot be reached, the entry is saved without `WeatherMunicipality` and the error is logged.

## To do

1. [ ] Deploy importer and API before 2027-01-20 and check the first new `WeatherHistory` entry.
