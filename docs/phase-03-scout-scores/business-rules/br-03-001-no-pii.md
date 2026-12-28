# Business Rules

**ID:** `BR-03.001`
**Category:** Security

## Member names are not persisted; identity fields stay private

Member names may be retrieved from OSM for score-entry selection, but must never be persisted or returned by public score endpoints.

The Member ID may be stored internally to identify the selected Member and support score attribution. It must not be included in public responses. Store the associated Patrol ID and Patrol name with each score so scores can be aggregated by Patrol. Do not expose the identity of the person who entered a score in public responses.

Public score data is available to all users and must be aggregated by Patrol where individual score records are displayed. Hidden and soft-deleted scores are excluded from all public score data.


