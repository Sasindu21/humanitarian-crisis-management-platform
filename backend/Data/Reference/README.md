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
| GN | 13,978 | 13,978 | 13,978 | 0 |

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
