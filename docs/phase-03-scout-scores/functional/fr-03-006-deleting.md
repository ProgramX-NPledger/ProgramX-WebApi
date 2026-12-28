# Functional Requirements

**ID:** `FR-03.006`
**Category:** Data

## Soft deletion of scores

Immediately above the Management table, there should be a button:

* Delete

The first column in the Management table must contain checkboxes indicating selections.

There will be a checkbox in the header row. When selected, it toggles all the checkboxes within the table on or off.

The **Delete** button is only enabled when one or more scores are selected.

Only users with the `scouting` role may delete scores. Deletion is soft: deleted scores are retained for audit, excluded from dashboard and management results, and cannot be restored through the UI in this phase.

