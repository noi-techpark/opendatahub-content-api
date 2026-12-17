<!--
SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>

SPDX-License-Identifier: CC0-1.0
-->

# Weather/District: SIAG service is discontinued

Status: open, checked 2026-12-17. **SIAG shuts the service down on 2027-01-20.**

## Situation

- `v1/Weather/District` requests `https://api-weather.services.siag.it/api/v2/district/{1-7}/bulletin` live.
- SIAG has not updated this bulletin since **2026-12-11 09:00** (all 7 districts). The last forecast day is 2026-12-16.
- SIAG marks the dataset as deprecated and replaces it with the municipality weather ("Gemeindewetter"): https://data.civis.bz.it/de/dataset/southtyrolean-weatherservice-weatherdistricts
- The replacement is available as `v1/Weather/Municipality` (one ISTAT code per municipality).

## To do

1. [ ] Check in the next days if SIAG updates the districts again: `https://tourism.api.opendatahub.com/v1/Weather/District?fields=Id,Date`
2. [ ] If not, decide what happens to `Weather/District`: switch it off (410, pointing to `Weather/Municipality`) or calculate it from the municipalities.
3. [ ] **In any case before 2027-01-20:** remove the districts from the weather import (`OdhApiImporter/Helpers/SIAG/SiagWeatherImportHelper.cs`). It loads them for `WeatherHistory`. When the URL is gone, the whole history import will probably fail, not only the district part.
