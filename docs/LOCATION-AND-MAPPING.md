# Location Directory and Mapping

## Administrative directory

The existing district directory remains the display source for Sri Lanka's nine provinces and 25 districts. Province and district names reference the Department of Census and Statistics' 2024 census table 3.2. District boundary identifiers and shapes use the pinned geoBoundaries ADM2 dataset already in the frontend. The application does not invent DS or GN division names, translations, codes, or coordinates.

An Admin can import missing province and district rows from the bundled reference list using **Import missing official provinces and districts** in the directory. The operation is idempotent and inserts only codes not already present; it does not overwrite existing records. Sinhala or Tamil province/district names remain null where an authoritative translation is not recorded.

DS and GN divisions are not seeded because the repository contains no verified national data set for those levels. Admins can add records only with all three supplied-language names, a code, and an HTTPS URL on a `.gov.lk` host. New records remain hidden from non-admin directory searches until an Admin checks the cited source and explicitly verifies the record. Editing a verified record clears its verified state. The domain check validates the URL host; it does not automatically verify the page contents.

The optional COD-AB v03 import is a reviewed 2022 baseline rather than a current national register.
It supplies 339 DS and 13,978 usable GN rows, while the Department of Census and Statistics' 2024
administrative-structure report records 340 DS and 14,008 GN divisions. The application therefore
does not claim complete current coverage. All imported GN Tamil names remain null because the source
contains none, and 530 Sinhala-conflict rows remain unverified for administrator review.

The cascading directory selects province, district, DS division, and GN division from parent IDs. Search covers names and codes at each level. Existing divisions predating the verification fields are treated as unverified until reviewed.

## OpenStreetMap

The map uses OpenStreetMap standard tiles with visible attribution and the existing district polygons. Do not bulk-download, prefetch, or proxy OSM tiles; follow the [OpenStreetMap tile usage policy](https://operations.osmfoundation.org/policies/tiles/).

Active incidents are aggregated by verified GN division's district. The API returns only district code/name, crisis type, highest severity, and incident count; it omits report titles, free-text descriptions, exact addresses, requester identity, GN names, and coordinates. The map places a marker at a representative point derived from the district boundary and explicitly labels it approximate.

Shelter map entries contain only public coordinates, district, suitability text, and remaining capacity; private shelter address fields are not returned by the map API. Inventory coordinates are optional, range-checked for Sri Lanka, and never visible on the public map unless an authorized staff member marks that record as a public collection point. Public collection markers omit stock quantities and inventory names; Admins and Coordinators can see staff-only mapped stock.

Browser location is requested only after the user activates **Use my location**. It remains in page memory, is not submitted to the backend or persisted, and is used only for client-side straight-line distance estimates and an optional OpenStreetMap directions link. Road distance and travel time may differ. The app does not geocode free-text citizen addresses.

## Database and operations

Migration `AddAdvancedLocationAndMapping` makes existing province/district translation columns nullable, adds official-source and verification metadata for DS/GN entries, and adds optional validated coordinates plus a public-location flag to resource inventory. Existing location rows receive the safe unverified/default-private state; no administrative division records are fabricated or backfilled.

The migration `20261124095010_AddAdvancedLocationAndMapping` was applied after the volunteer/donation migration and remains recorded in the preserved `HumanitarianCrisisDB` migration history. For any other environment, review and apply the migration through the approved EF Core deployment process before enabling schema-dependent API routes. EF Core migrations remain authoritative.

See [`backend/LocationManagement.http`](../backend/LocationManagement.http) for API examples.
