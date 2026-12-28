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

The upload flow must preview all rows, including Notes and rows with errors, before saving. Previewing does not write score records.

The following mapping rules apply per score:

* **Date:** imported as a date-only value in `dd/MM/yyyy` format using the GMT calendar date; no date-entry range is enforced
* **Member:** Resolve the Member uniquely through OSM and store the Member ID, Patrol ID, and Patrol name. Do not persist the Member name. The Member ID must not be included in public responses. A named Member not found in OSM is marked as skipped; a blank or ambiguous Member remains a row error that must be corrected before commit.
* **Reason:** Match against the fixed reason catalogue. Users must map unmatched or ambiguous reasons manually in the preview. A reason name paired with a score sign identifies the catalogue entry; identical names with different scores require manual mapping.
* **Notes:** imported
* **Displayed:** defaults to true

Rows with Members not found in OSM are skipped and reported. The remaining rows are committed together or not at all. The user cannot commit if no rows remain or any remaining row has an error. On successful commit, the Management screen confirms how many scores were added and rows skipped.

Every valid CSV row creates a separate score entry. Repeated rows are not deduplicated.