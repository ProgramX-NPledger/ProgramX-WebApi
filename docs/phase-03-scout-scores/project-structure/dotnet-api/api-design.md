# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.

## Scout Scores API

The public dashboard provides a chart and weekly score summaries by Patrol for an OSM term selected by the user. It uses only displayed, non-deleted scores, and separately reports the aggregate number of weeks containing non-deleted, undisplayed scores.

All users may read public dashboard data. Users with current `scouting` role membership may manage scores. The API checks this membership against Identity on each management request instead of relying only on the role claims captured when the JWT was issued, so role changes apply without requiring a new sign-in.

Member details and Patrol membership are obtained from OSM using the `section:member:read` scope. Existing OSM tokens do not gain that permission automatically; an administrator must reconnect OSM after enabling the scope. The score ledger stores the Member ID, Patrol ID, and Patrol name snapshot. Member names may be used transiently in the authorized score-entry UI but are never persisted. Public responses must not include Member IDs, Member names, or the identity of the person who entered a score. The protected management view may include the `Entered by` value.

Users with the scouting role can preview a dated OSM attendance register and confirm its scores. Present Members receive +1; Members without a mark receive −1; Members marked No or Absent receive no score. Existing attendance scores for that date are skipped. The preview must still match the register and existing scores when confirmed. The application requests `section:attendance:read` for the register; existing tokens require reauthorization after adding it. The register endpoint and its required permissions should be verified against the configured OSM account; a missing meeting or invalid response fails without saving.

Member lookup requests the current OSM term's Member list, falling back to the term with the latest start date when no term is current, as on the dashboard. It fails explicitly if OSM supplies no terms.

Trailing `APL` and `PL` suffixes are removed from OSM Patrol names before new score snapshots are saved. Existing snapshots are normalized when displayed; stored records and Patrol IDs are not changed.

OSM terms define the available term list and date ranges. A score is associated with the term containing its score date; dates will not overlap between terms. Scores without a matching term remain unassigned. Term selection defaults to the current term when available.

Scores are stored in a SQL ledger. Each entry retains its score date, Member ID, Patrol ID and name, reason and signed score, optional details, displayed flag, and term association. Score date is separate from the term's date range; there is no entry-date restriction.

The reason catalogue is fixed. Deletion is soft and retained for audit; deleted records are excluded from dashboard and management lists. CSV imports include a validation preview, skip Members not found in OSM, and commit all remaining valid rows or none.

```mermaid
flowchart LR
    Angular["Angular client"] --> ProgramX["ProgramX API"]
    ProgramX --> OSM["OSM API"]
```

### OSM integration boundary (prior-phase activities)

These provider-specific rules concern the earlier Scouts activity integration, not the score ledger.

- An infrastructure adapter implements an application-layer interface for reading meetings, events and attachments. It uses a configured section and authorised OSM account; callers cannot supply an OSM section, URL, token or upstream request.
- Obtain OSM's permission, developer credentials, applicable terms and least-privilege section access before accessing content. The [community-maintained OSM API reference](https://github.com/newcastlescouts/osm-api-docs) is unofficial and subject to change. Confirm client authentication method, field meanings, publication flags and download permissions directly with OSM before relying on them.
- Use a managed server-side OAuth credential lifecycle, secure secret storage, TLS, bounded timeouts and concurrency. Required request failures propagate to the caller; optional badge and at-home detail lookup failures are handled as described below. Do not retry an OSM `429` internally. Treat upstream authentication failures as an operational error, not as evidence that the ProgramX user lacks access.
- Cache only processed public Scouts programme responses and file lists in SQL until administrator invalidation or OSM reconnection; reload missing entries on demand. Changes made directly in OSM are not detected automatically. File bytes and raw OSM responses are not cached, and downloads recheck current activity and file access. Browser responses retain `Cache-Control: no-store`. If the cache fails, try live OSM and log the failure; a complete SQL outage may also prevent access to SQL-backed OSM credentials.
- Log every OSM request attempt and its response or failure using the privacy-safe metadata defined in [Logging and Observability](logging-and-observability.md#osm-requests-and-responses). Do not store PII or raw OSM request or response content.

### Endpoints

These are ProgramX routes, not OSM routes. The existing API uses unversioned `/api` routes; any breaking change requires an explicit versioning decision.

| Method and route | Purpose | Success |
|---|---|---|
| `GET /api/scouts/scores/terms` | List OSM terms available for dashboard selection. Public; select the current term by default when available. | `200` |
| `GET /api/scouts/scores/reasons` | List the fixed reason and signed-score catalogue. | `200` |
| `GET /api/scouts/scores?termId={id}` | Return public chart and Patrol-card data for the selected term. If `termId` is omitted, use the current term when available. Exclude deleted entries, and exclude hidden entries unless the caller has the `scouting` role (`includesUndisplayed` reports which); omit Member IDs, names, and entered-by identity. | `200` |
| `GET /api/scouts/scores/manage` | Return a paged, sortable, filterable score ledger including hidden but not deleted entries. Requires `scouting`; page size is at most 15. | `200` |
| `GET /api/scouts/scores/manage/{scoreId}` | Return one active score for the protected `scouting`-role management view. | `200` |
| `GET /api/scouts/scores/members` | Find OSM Members and Patrols for the score-entry selector. Requires `scouting`; do not persist member names or expose them through public score responses. | `200` |
| `POST /api/scouts/scores` | Add one score. Resolve Patrol and term from OSM Member ID and score date. Requires `scouting`. | `201` |
| `POST /api/scouts/scores/import/preview` | Validate and preview a CSV, including row-level errors and reason mapping. Does not persist scores. Requires `scouting`. | `200` |
| `POST /api/scouts/scores/import` | Commit a resolved import of up to 1,000 rows atomically. Skip Members not found in OSM; reject the whole request if any other row is invalid. Requires `scouting`. | `201` |
| `DELETE /api/scouts/scores/{scoreId}` | Soft-delete one score. Requires `scouting`. | `204` |
| `POST /api/scouts/scores/bulk-delete` | Soft-delete the selected scores. Requires `scouting`. | `204` |
| `POST /api/scouts/scores/toggle-displayed` | Invert each selected score's displayed value atomically. Requires `scouting`; rejects the selection if any score is missing or deleted. | `204` |

The management endpoint supports sorting by every displayed column; filters for term, score, reason, and entered-by; and pagination of up to 15 records per page. Public score data is grouped by Patrol. The chart retains the selected term's date axis and identifies observed displayed-score points so clients can break lines across missing scoring weeks; cards compare each Patrol's latest scoring Monday–Sunday with the preceding Monday–Sunday.

### Score API request and response behavior

`GET /api/scouts/scores/manage` accepts page, page size (maximum 15), sort column/direction, and the required term, score, reason, and entered-by filters. The public dashboard response contains term dates, chart points, Patrol-card totals, displayed weekly activity, and the aggregate count of weeks with undisplayed scores. It retains legacy daily chart points and weekly fields for existing clients. It must not include individual undisplayed scores or their dates (except for callers with the `scouting` role), score details, Member IDs, Member names, or entered-by identity.

`POST /api/scouts/scores` accepts an OSM Member ID, date-only score date, fixed-catalogue reason ID, optional details, and optional displayed flag (default `true`). The server resolves and stores the Patrol and term; there is no date-entry range limit.

The CSV preview returns every parsed row, including notes, validation errors and a flag for named Members not found in OSM. Those rows are skipped; blank or ambiguous Members require correction. The user resolves unmatched or ambiguous reasons for remaining rows using the fixed catalogue. The commit revalidates submitted rows, skips Members no longer found in OSM and reports the skipped count, and persists all remaining rows in one transaction only if they are valid. At least one row must be importable. Every imported row creates a separate score, including repeated rows. Bulk deletion accepts the selected score IDs and soft-deletes them.

For score endpoints, use the existing `{ "error": { "code": "...", "message": "...", "details": ... } }` envelope with a correlation ID in `details`, without secrets, Member IDs in public responses, or stack traces. Return `400` for invalid score or CSV input, `401` for unauthenticated management requests, `403` when the authenticated user lacks the `scouting` role, and `404` for an unknown or already soft-deleted score. CSV preview returns `200` with row errors; commit rejects invalid rows without persisting any score.

Use synthetic test data. Verify public and `scouting`-role access, hidden/deleted filtering, date and term selection, chart/card aggregation, CSV preview and atomic commit, soft deletion, and that public responses never expose Member IDs, names, details, or entered-by identity.

### Prior-phase OSM activity integration

The following OSM activity API guidance belongs to the earlier Scouts activity phase; it does not define Scout score endpoints or score behavior.

Use the existing `{ "error": { "code": "...", "message": "...", "details": ... } }` envelope with a correlation ID in `details`, without upstream payloads, secrets or stack traces. Required activity requests return `400` for malformed input, `404` for inaccessible or unknown activities and attachments, `429` for local rate limiting or an OSM `429`, `502` for invalid upstream responses, `503` for unavailable OSM, and `504` for upstream timeouts. When a required OSM request returns `429`, relay `Retry-After` when supplied; do not invent a retry time.

Optional lookups are exceptions: an event badge lookup failure, including `429`, is logged and leaves badges unavailable; a failed at-home activity lookup, including `429`, is logged and sets `atHomeUnavailable` while the detail response remains successful. Those optional failures do not relay `Retry-After` to the client. A failed dashboard file-availability or at-home availability request is returned as an error and shown independently from the activity list. The client does not yet enforce `Retry-After` on every retry control; see the [dashboard design](../angular-client/ui-designs/dashboard.md).

Validate OSM permissions and field mappings with the provider and privacy owner. Test access by guests and signed-in users, section isolation, publication filtering, absence of personal data, date sorting/pagination, unknown fields, attachment ownership and download limits, upstream errors and rate limiting. Without an eligible cached entry, required OSM `429` responses reach the client with `Retry-After` when supplied, without an internal retry; verify optional failures remain distinguishable from empty content. Verify cache hits, expiry, stale fallback, flush concurrency and live download validation. Test that every OSM request attempt and outcome is logged without PII, content or credentials, including failures and retries. Use synthetic fixtures; do not record live personal data in tests.

## Prior-phase OSM activity API consumption

The Angular client calls the ProgramX API, which retrieves the requested Scouts content from OSM. Only the ProgramX API uses the OSM access token; the client never receives the token. The diagram illustrates the intended loading-state flow; current exceptions are noted in the [dashboard design](../angular-client/ui-designs/dashboard.md).

```mermaid
sequenceDiagram
    participant Angular as Angular client
    participant API as ProgramX API
    participant OSM as OSM API

    Angular->>API: Request Scouts data
    Note over Angular: Show loading spinner
    API->>OSM: Request data with OSM access token
    alt Request succeeds
        OSM-->>API: Authorised response
        API-->>Angular: Approved Scouts data
        Note over Angular: Hide spinner and display result or empty state
    else A required OSM request is rate-limited
        OSM-->>API: 429 and optional Retry-After
        API-->>Angular: 429 and optional Retry-After
        Note over Angular: Hide spinner and show rate-limit message
    else An optional badge or at-home detail lookup fails
        API-->>Angular: Activity with unavailable optional content
        Note over Angular: Keep the activity visible
    else OSM returns another error
        OSM-->>API: Error response
        API-->>Angular: Error response
        Note over Angular: Hide spinner and show error with retry
    else OSM request times out
        Note over API: Upstream request timed out
        API-->>Angular: Error response
        Note over Angular: Hide spinner and show error with retry
    end
```
