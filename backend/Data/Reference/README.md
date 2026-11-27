# Administrative reference data

`lka-ds-gn-cod-ab-v03.csv` lists Sri Lanka's Divisional Secretariat (DS, admin level 3) and
Grama Niladhari (GN, admin level 4) divisions. It was derived without manual edits from:

- **Dataset:** Sri Lanka – Subnational Administrative Boundaries (COD-AB), version v03
- **Source:** Survey Department of Sri Lanka, published by OCHA Field Information Services on HDX
- **URL:** https://data.humdata.org/dataset/cod-ab-lka
- **Licence:** Creative Commons Attribution for Intergovernmental Organisations (CC BY-IGO)
- **Valid from:** 16 August 2022 (reviewed by OCHA on 30 October 2025)
- **Downloaded file:** `lka_admin_boundaries.xlsx`, SHA-256
  `b47d718c6d6e8d67b93a9769a2dc9f0bd73afcfa250c379110aacc3e4b52c95f`, downloaded 25 November 2026

## Contents and known limitations

| Level | Rows | English | Sinhala | Tamil |
|---|---|---|---|---|
| DS | 339 | 339 | 339 | 339 |
| GN | 13,978 | 13,978 | 13,978 | 0 (11,917 added from MOHA, see below) |

- The source has **no Tamil GN names**. `NameTamil` is left empty; no translation was generated.
- 65 GN features in the source have **no English name**. They are excluded because the application
  requires an English name and names are never invented.
- 530 GN rows are marked `SinhalaNameConflict`. These belong to sets of identical English names with
  more than one Sinhala spelling, the condition the publisher's caveat describes ("it is presumed that
  at least one of the variants is wrong"). They are imported **unverified** so an administrator must
  review them before non-admin users can see them.
- Districts are matched by **English name**, not code: the application's `LK-4x` district codes for the
  Northern Province follow a different order from the dataset's P-codes.

`PCode` values are the dataset's P-codes and are stored as the division `Code`.

## Currency review

This file is a reproducible 2022 COD-AB baseline, not a claim that the hierarchy is current in 2026.
The Department of Census and Statistics' 2024 administrative-structure report records **340 DS
divisions and 14,008 GN divisions**, whereas this reviewed file contains 339 DS rows and 14,043 GN
source features (13,978 imported after excluding 65 features without an English name). The official
Survey Department GIS page also describes GN boundary mapping for 339 DS divisions, consistent with
the older source vintage.

- DCS 2024 report: https://www.statistics.gov.lk/Resource/en/Population/CPH_2024/CPH2024_Final_Eng.pdf
- DCS GN statistics portal: https://www.statistics.gov.lk/Population/StaticalInformation/GNDReports
- Survey Department geographical names service: https://app.survey.gov.lk/geoname/

Do not mark the missing or conflicting records verified, invent names, or generate Tamil translations.
An update requires a newly reviewed official dataset, a versioned import and an administrator review.

## Province and district names

`lka-province-district-names-dcs-2023.json` holds the official English, Sinhala and Tamil names of the 9 provinces and 25 districts. Source: Department of Census and Statistics, Statistical Abstract 2023, Table 1.2 (https://www.statistics.gov.lk/abstract2023/CHAP1/1.2.pdf). The file includes the transcription method and the notes on Mannar, Kurunegala and Kegalle. See `docs/LOCATION-AND-MAPPING.md`.

## GN Tamil names (Ministry of Home Affairs)

- `lka-gn-tamil-names-moha-lifecode.csv` holds 11,917 matched official Tamil GN names from the MOHA LIFe code register (http://moha.gov.lk:8090/lifecode), retrieved on 27 November 2026. Its columns are Code, NameEnglish (as stored here), NameTamil, LifeCode and MatchTier (A = English agrees, B = Sinhala identical). The file is embedded in the API assembly.
- `lka-gn-tamil-names-excluded.csv` lists the official rows that were not imported, with the reason for each.
- `lka-gn-tamil-names-no-official-record.csv` lists GN codes that have no official row.

See `docs/LOCATION-AND-MAPPING.md` for the matching rules.

**Terms:** neither MOHA nor DCS publishes a reuse licence; the DCS website states only "@ All Rights Reserved". The names are factual identifiers of public administrative units and are redistributed here as reference data with source attribution. Obtain formal clearance from the publishers if it is required before public hosting.
