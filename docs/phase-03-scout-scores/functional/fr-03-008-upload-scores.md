# Functional Requirements

**ID:** `FR-03.008`
**Category:** Data

## Uploading of several scores

Users with the `scouting` role may upload several scores in a CSV file with the following columns:

|Column name in source CSV|Type|Target|
|---|---|---|
|Date|Date (`dd/MM/yyyy`)|Score date|
|Member|String|OSM Member ID, resolved to Patrol ID and Patrol name|
|Reason|String|Fixed catalogue reason and signed score|
|Notes|String|Score details|

The upload flow must preview all rows, including rows with errors, before saving. Previewing does not write score records.

The following mapping rules apply per score:

* **Date:** imported as a date-only value in `dd/MM/yyyy` format using the GMT calendar date; no date-entry range is enforced
* **Member:** Resolve the Member uniquely through OSM and store the Member ID, Patrol ID, and Patrol name. Do not persist the Member name. The Member ID must not be included in public responses. A missing or ambiguous match is a row error that must be corrected before commit.
* **Reason:** Match against the fixed reason catalogue. Users must map unmatched or ambiguous reasons manually in the preview. A reason name paired with a score sign identifies the catalogue entry; identical names with different scores require manual mapping.
* **Notes:** imported
* **Displayed:** defaults to true

The import is all-or-nothing. The user cannot commit while any row has an error; no scores are written unless every row is valid. On successful commit, the user is sent back to the Management screen with a toast confirming the addition.

Every valid CSV row creates a separate score entry. Repeated rows are not deduplicated.