# Functional Requirements

**ID:** `FR-03.004`
**Category:** Data

## Management of Scores

When accessed via the Management button, the `scouting`-role user sees a table of active scores with the following headings:
* Date entered
* Date of score
* Score (eg. +1, -1) in colour (green for +, red for -)
* Reason in colour (green for +, red for -)
* Displayed
* Entered by
* Term score falls within

Table must be sortable by every column.

Table must be filterable by the following columns:
* Term
* Score
* Reason
* Entered by

Up to 15 rows are displayed per page. There is a paginator at the bottom of the table.

The table may include hidden scores so they can be managed. Soft-deleted scores are excluded.

There will be a link back to the Dashboard. Existing scores cannot be edited in this phase.

The `Entered by` value is available only in this authenticated management view and must not be included in public responses.