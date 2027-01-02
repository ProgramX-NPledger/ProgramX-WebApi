# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.

## Scouts API

The dashboard's upcoming list retrieves titles, dates, times, helper status and parent-facing descriptions from OSM for the configured Scout section. Descriptions provide tags to the dashboard. Upcoming detail pages also retrieve any event kit list. Kit items are restricted to the event's assigned collection; other collections are not returned. The OSM event summary can contain member records, which are processed transiently and never returned or logged. The Files panel reads the section attachment manifest and downloads files on demand. ProgramX is the only API client of OSM. Older activity and attachment routes remain fixture-backed; the detailed design below remains proposed.

Event details include `maximumAttendees` and `attendanceLimitUnavailable`. A zero OSM limit means unlimited; where the limit includes leaders, the API subtracts confirmed adult and Young Leaders from the event summary, with a minimum of zero. Missing limit or necessary leader data is marked unavailable rather than treated as unlimited.

Event details also include `bookingSettings`, derived from the event summary's `confdate` and `allowchanges`. A null deadline with `confirmationDeadlineAvailable` set indicates no deadline; missing fields are explicitly unavailable. Meeting details have no booking settings.

`GET /api/scouts/share/{type}/{id}?origin={frontend-origin}` serves public Open Graph metadata for an upcoming activity and opens its detail page in browsers. The origin must match `Frontend:Origins`; only the title, date and time appear in the preview. Preview links require a publicly reachable API and frontend. WhatsApp may cache previews or decline to display them.

`POST /api/page-visits` accepts browser page-view reports from guests and authenticated users and returns `204` after storing them in SQL. It records the authenticated username from the validated identity, not from the report body, together with the complete query string, the referrer origin only, and a keyed client-IP fingerprint when the proxy is verified. Initial document status and timing are browser-reported and may be absent; in-app navigations have no HTTP status or document request timing. Reports are rate-limited. A daily cleanup, while the API and SQL are available, removes fingerprints and browser details and reduces query strings after three days; usernames remain until records are deleted after 12 months.

`GET /api/scouts/requests/summary?termId={id}` returns daily visit and Parent Portal counts and visit counts by source (`src`) and type (`typ`). `GET /api/scouts/requests` returns a sortable, filterable page of 20 requests for the term, including any authenticated username. Both require `scouting`, cover only Scouts and Scout scores pages, return `404` for an unknown term, and never return IP fingerprints or full query strings. See [page visits and privacy](../../documentation/README.md#page-visits-and-privacy).

The section owner has approved publishing all files returned by the configured section's root manifest, including any not visible to a parent. OSM does not provide a visibility flag in the observed response: the section owner must keep this file area suitable for public access. Folder traversal is not supported; an unrecognized manifest entry is reported as unavailable rather than silently omitted. OAuth access to this endpoint and its required scopes have not yet been verified; authorization failures are reported as unavailable, not as an empty list. Downloads recheck the current manifest, are limited to 25 MiB, and are served as attachments with `nosniff`. ProgramX does not persist the files.

```mermaid
flowchart LR
    Angular["Angular client"] --> ProgramX["ProgramX API"]
    ProgramX --> OSM["OSM API"]
```

### Authentication

An administrator initiates OAuth authorization-code flow with configurable `Osm:Scopes`, defaulting to `section:event:read section:programme:read section:member:read section:badge:read section:attendance:read`. Member scope permits access to personal details and must be requested only as needed; the applicability of member and badge scopes to section files is unverified. Scope changes require reauthorization. The callback checks browser-bound, single-use state, exchanges the code and stores access and refresh tokens encrypted in SQL. Data-protection keys are stored in the same SQL database without separate key encryption, so database access and backups must be protected. Refresh is serialized across API instances; a failed refresh requires reauthorization. The admin-only verification endpoint never returns tokens. See the [setup instructions](../../../../README.md#osm-authentication).

### OSM integration boundary

- An infrastructure adapter implements an application-layer interface for reading meetings, events and attachments. It uses a configured section and authorised OSM account; callers cannot supply an OSM section, URL, token or upstream request.
- Obtain OSM's permission, developer credentials, applicable terms and least-privilege section access before accessing content. The [community-maintained OSM API reference](https://github.com/newcastlescouts/osm-api-docs) is unofficial and subject to change. Confirm client authentication method, field meanings, publication flags and download permissions directly with OSM before relying on them.
- Candidate operations for investigation, **not verified contracts**, include programme summaries and details (`GET /ext/programme/`), event listings (`GET /ext/events/summary/`), and meeting attachment manifests. See the community [programme](https://opensource.newcastlescouts.org.uk/llms/programme.md), [events](https://opensource.newcastlescouts.org.uk/llms/events.md), and [files](https://opensource.newcastlescouts.org.uk/llms/files.md) references. Public programme endpoints do not call member, attendance, payment or rota-member endpoints to obtain individual records. Some upstream event responses include member data even when only event details are wanted; avoid such responses where possible and never forward or log them.
- Use a managed server-side OAuth credential lifecycle, secure secret storage, TLS, bounded timeouts and concurrency. Required request failures propagate to the caller; optional badge and at-home detail lookup failures are handled as described below. Do not retry an OSM `429` internally. Treat upstream authentication failures as an operational error, not as evidence that the ProgramX user lacks access.
- Cache only processed public Scouts programme responses and file lists in SQL until administrator invalidation or OSM reconnection; reload missing entries on demand. Changes made directly in OSM are not detected automatically. File bytes and raw OSM responses are not cached, and downloads recheck current activity and file access. Browser responses retain `Cache-Control: no-store`. If the cache fails, try live OSM and log the failure; a complete SQL outage may also prevent access to SQL-backed OSM credentials.
- Log every OSM request attempt and its response or failure using the privacy-safe metadata defined in [Logging and Observability](logging-and-observability.md#osm-requests-and-responses). Do not store PII or raw OSM request or response content.

### Cache deliverable

- [x] Use SQL-cached OSM data until invalidation, with on-demand reloads and live download checks.

### Access and session

Upcoming titles, dates, times, helper status, parent-facing descriptions, assigned event kit lists and selected at-home content are public to guests and signed-in users without an automatic restriction filter. The section owner must remove restricted and personal information before publication. The Scouts and Scout scores tabs are visible to users with the Scouts or admin role, or when the `app=scouting` parameter activates them for the session, including when OSM is unavailable. The parameter is a navigation context, not an authorization credential. The existing `service=1stmarown-scouts` parameter selects the Scouts dashboard but does not activate the tabs.

Keep query-activated visibility of both links for the current browser tab session across reloads and ProgramX sign-in changes. Without either an eligible role or session activation, neither link appears. See the [activation examples](../../README.md#scouting-application-activation). Administrators can grant or remove the Scouts role independently of the user's normal or admin role. Parent Portal remains separate and requires the user's own OSM authentication. OAuth credentials and tokens must not appear in logs, analytics, error responses or referrer headers.

### Endpoints

These are ProgramX routes, not OSM routes. The existing API uses unversioned `/api` routes; any breaking change requires an explicit versioning decision.

| Method and route | Purpose | Success |
|---|---|---|
| `GET /api/scouts/messages` | Public, non-deleted messages whose optional expiration is strictly after the current time, newest first. | `200` array |
| `GET /api/scouts/messages/manage` | Scouting-role paginated management list, including expired and excluding deleted messages; maximum 15 per page. | `200` page |
| `GET /api/scouts/messages/manage/{id}` | Scouting-role access to a non-deleted message. | `200` or `404` |
| `POST /api/scouts/messages` | Scouting-role message creation with an optional Isle of Man local expiration. | `201` |
| `POST /api/scouts/messages/bulk-delete` | Scouting-role atomic soft deletion of up to 15 selected messages. | `204` |
| `GET /api/scouts/upcoming` | Public meetings and events across available current and future terms, ascending by local date, subject to the SQL cache policy. | `200` with activity details including `description` and `descriptionUnavailable`; descriptions that could not be retrieved are reported as unavailable and incomplete lists are not cached |
| `GET /api/scouts/upcoming/at-home` | At-home availability for upcoming meetings and events. | `200` array of `{ "type", "id", "enabled" }`; enabled is null if unknown |
| `GET /api/scouts/upcoming/files` | Identify upcoming meetings and events with at least one file. | `200` array of `{ "type", "id" }`; failed checks return an error rather than a partial list |
| `GET /api/scouts/upcoming/{type}/{id}` | Public detail for an activity in the current upcoming list. | `200` with `activity`, `description`, `kitList`, attendance and booking settings, `atHome` and `atHomeUnavailable`; `404` if not upcoming |
| `GET /api/scouts/upcoming/{type}/{id}/files` | Public file metadata from the upcoming activity's attachment manifest. | `200` array of `{ "id", "name", "sizeBytes" }`; `404` if not upcoming |
| `GET /api/scouts/upcoming/{type}/{id}/files/{fileId}` | Download a file currently in that upcoming activity's manifest. | `200` attachment; `404` if not found |
| `GET /api/scouts/rss` | Recent posts, newest date first, limited to 10. | `200` with `{ "items": [...], "unavailableSources": [...] }`; `503` if all sources fail |
| `GET /api/scouts/activities` | List accessible meetings and events, newest start first. | `200` with `{ "items": [...], "offset": 0, "limit": 20, "hasMore": false }` |
| `GET /api/scouts/activities/{type}/{id}` | Get one accessible meeting or event. `type` is `meeting` or `event`. | `200` with one activity |
| `GET /api/scouts/activities/{type}/{id}/attachments/{attachmentId}` | Download an approved attachment belonging to that activity. | `200` file stream |
| `GET /api/scouts/files` | List configured section files. | `200` array of file metadata |
| `GET /api/scouts/files/{id}` | Download a file currently present in the configured section manifest. | `200` attachment |

Recent post items contain `source`, `title`, `published`, `url` and `dateKind`. The current RSS and YouTube sources produce `published` items; there is no Manx events source in the current API. Results are cached in memory for two minutes; source errors are logged and included in `unavailableSources`.

Message creation accepts an optional `expirationLocal` in `yyyy-MM-ddTHH:mm` Isle of Man local time, rejects skipped or repeated daylight-saving times, and stores the resulting UTC instant. A server timestamp sets the posting date. Message text and author are public; soft deletion retains the actor and deletion time.

The following is a proposed design for the fixture-backed `GET /activities`, not the live upcoming endpoint. It accepts optional ISO 8601 `from` and `to` timestamps, inclusive at `from` and exclusive at `to`, plus `offset` (default 0, minimum 0) and `limit` (default 20, range 1–100). Default a missing `from` to 90 days before the request and a missing `to` to 365 days after the request, in the configured section's time zone; reject inverted ranges or ranges longer than two years. Merge all publicly approved meetings and events in the requested interval before sorting and paging. Sort by start time descending, then type and ID ascending for ties. Offset pagination reflects live upstream data, so changes between requests may cause duplicates or omissions. An empty result is a successful `200` with `items: []`, not an upstream-error fallback.

The live upcoming file routes use OSM's programme attachment manifest for meetings and its `public` attachment manifest for events. The section owner approved making all files returned by these sources public, without a parent-visibility check, and is responsible for ensuring they contain no restricted or personal information. Other event attachment modes may exist; their coverage is unverified. Live OSM permissions and downloads have not yet been verified.

The dashboard's file-availability endpoint checks each upcoming activity's manifest sequentially. This avoids concurrent use of the scoped token store's database connection. A failed manifest lookup fails the availability request; it is not treated as an empty manifest. The dashboard keeps the activity list visible and offers a retry.

Each request checks that the activity is currently upcoming, and each download re-reads its manifest to establish file ownership. The API returns only file ID, name and size, and serves downloads as `application/octet-stream` attachments with `no-store` and `nosniff`. OSM hosts and actions are fixed, redirects are disabled, manifests are limited to 2 MiB, and downloads to 25 MiB with a verified length. An empty manifest is distinct from an unavailable or invalid manifest.

The following remains proposed for the separate fixture-backed `/activities` routes: resolve approved attachment IDs against the activity and configured section, publish only explicitly approved parent-visible files, and verify type and size before download.

### Proposed fixture-backed activity representation

The following representation is proposed for list items and detail on the fixture-backed routes; it is not the live upcoming response:

| Field | Type | Meaning |
|---|---|---|
| `id`, `type` | string | Stable activity ID within its type; `type` is `meeting` or `event`. IDs are identifiers, not credentials. |
| `title`, `description` | string, string or null | Approved title and Parent Portal description; description is plain text, not untrusted HTML. |
| `startsAt`, `endsAt` | ISO 8601 timestamp, timestamp or null | Start and end with offsets, using the configured section time zone. Do not invent a missing time or offset. |
| `backgroundColor` | string or null | Validated OSM card colour as `#RRGGBB`, when available. |
| `locationAvailable` | boolean or null | Whether a location is available in Parent Portal; never return the address. |
| `kitListName` | string or null | Approved kit-list name, if available. |
| `confirmationDeadline` | ISO 8601 date or null | Event confirmation deadline, if available. |
| `needsHelpers` | boolean or null | Derived only from reliable required and signed-up helper counts; never return helper identities. |
| `atHomeEnabled` | boolean or null | Whether the applicable programme or event at-home feature is enabled. |
| `attachments` | array | Approved attachment metadata: `{ "id": string, "name": string, "contentType": string, "sizeBytes": number }`; content types and sizes must be verified before download. |
| `parentPortalUrl` | string | Fixed, configured HTTPS Parent Portal URL, not an upstream-supplied arbitrary URL. |

Null means unavailable or not applicable; do not infer `false` or an empty attachment list when the upstream state is unknown. If mandatory fields or publication/access status cannot be established, fail closed instead of returning unverified content. Date-only or missing-time upstream records require an agreed representation before publication. Client-side truncation and deadline highlighting are presentation concerns.

The live upcoming endpoint returns titles, dates, times and helper status without an automated publication flag. It retrieves meeting details when the summary has no start time, and returns helper status only when required and accepted counts are both available. The section owner is responsible for ensuring published content contains no restricted or personal information. The detailed fixture-backed representation and proposed attachment publication checks above are not implemented.

Meeting badges are read from the programme summary. Event badges are fetched from `v3/events/event/{id}/badges`, with only validated badge names and OSM CDN image URLs published. Badge lookup failures are logged and leave the activity visible with unavailable badges; they are not represented as a confirmed empty badge list. Lookups run in batches of at most three and stop after an OSM rate limit. Activity membership checks for downloads and share previews do not request event badges. Live OAuth access to this endpoint is unverified.

At-home availability is checked independently of the activity list. Meeting settings come from `getProgramme`'s `config.programmes_at_home.enabled`; event settings come from `basic_details`'s `data.extra.at_home.enabled`. The detail endpoint reads the event status from its summary's `data.at_home.enabled`. Missing or invalid settings remain unknown rather than being treated as disabled. These extra requests may increase upstream traffic and are subject to OSM rate limits.

For an upcoming meeting or event with at-home participation enabled, the detail endpoint returns `atHome`, containing `introduction` and an `activities` array. Each selected activity contains `id`, `title`, `description`, `resources` and `instructions`. Meeting selections use each activity's `programmes_at_home` flag; event selections are matched by unique ID against the event's activity list. The API retrieves each selected activity sequentially using `getActivity` with `version=0`, validates both returned IDs, and publishes only these parent-facing fields. It does not expose member data, leader notes or other activity metadata. Invalid selections or failed lookups leave the main detail available with `atHome: null` and `atHomeUnavailable: true`. Disabled or unknown status does not expose at-home content. The `version=0` behavior beyond the supplied examples and live OAuth access still need verification.

`GET /api/scouts/upcoming/meeting/{id}/schedule` requires the `scouting` role and returns the upcoming meeting's `planning_notes`, `prenotes`, `games`, `activity_notes` and `postnotes`, mapped to preparation, start of meeting, games, activity and end of meeting. It also retrieves all programme activities, including those not selected for at-home participation, with the same validated activity fields described above. An empty `activities` array means no activities; null means that retrieval failed, while the schedule notes remain available. Missing or invalid note fields are reported as unavailable; empty notes are returned as null. The response is `no-store` and neither leader notes nor the full activity list are added to the public detail response or the application cache.

The same protected meeting response includes staffing: the leader name resolved from `primary_leader_id`, `leaders` notes, `parentsrequired` and `notesforhelpingparents`. Name resolution matches `primary_leader_id` to `scoutid` in the configured section's meeting-term Members list and returns only the matching name. An unassigned leader differs from an unavailable lookup; staffing failures do not remove schedule notes. Leader-lookup failures log a fixed reason code without names, IDs or response content. The `help` list and other member identities are not returned. Live verification of leader matching remains outstanding. Events do not expose this card.

### Errors and verification

Use the existing `{ "error": { "code": "...", "message": "...", "details": ... } }` envelope with a correlation ID in `details`, without upstream payloads, secrets or stack traces. Required requests return `400` for malformed input, `404` for inaccessible or unknown activities and attachments, `429` for local rate limiting or an OSM `429`, `502` for invalid upstream responses, `503` for unavailable OSM, and `504` for upstream timeouts. When a required OSM request returns `429`, relay `Retry-After` when supplied; do not invent a retry time.

Optional lookups are exceptions: an event badge lookup failure, including `429`, is logged and leaves badges unavailable; a failed at-home activity lookup, including `429`, is logged and sets `atHomeUnavailable` while the detail response remains successful. Those optional failures do not relay `Retry-After` to the client. A failed dashboard file-availability or at-home availability request is returned as an error and shown independently from the activity list. The client does not yet enforce `Retry-After` on every retry control; see the [dashboard design](../angular-client/ui-designs/dashboard.md).

Validate OSM permissions and field mappings with the provider and privacy owner. Test access by guests and signed-in users, section isolation, publication filtering, absence of personal data, date sorting/pagination, unknown fields, attachment ownership and download limits, upstream errors and rate limiting. Without an eligible cached entry, required OSM `429` responses reach the client with `Retry-After` when supplied, without an internal retry; verify optional failures remain distinguishable from empty content. Verify cache hits, expiry, stale fallback, flush concurrency and live download validation. Test that every OSM request attempt and outcome is logged without PII, content or credentials, including failures and retries. Use synthetic fixtures; do not record live personal data in tests.

## OSM API consumption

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
