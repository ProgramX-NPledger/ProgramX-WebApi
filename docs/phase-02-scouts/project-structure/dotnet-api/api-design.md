# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.

## Scouts API

This is a **proposed design**, not an implemented API. ProgramX is the only client of OSM; the Angular client calls ProgramX, never OSM directly. The integration is read-only and limited to the configured Scout section and content approved for this audience. It does not expose OSM credentials or give the user an OSM or Parent Portal session.

```mermaid
flowchart LR
    Angular["Angular client"] --> ProgramX["ProgramX API"]
    ProgramX --> OSM["OSM API"]
```

### Authentication

The following illustrates a typical OAuth 2.0 authorization-code flow. Confirm the flow and refresh-token support with OSM before implementation.

#### Initial token generation

This proposed flow obtains an authorization code from OSM, exchanges it for tokens, and stores them securely for later use.

```mermaid
sequenceDiagram
    actor Operator as Authorised operator
    participant Config as API configuration
    participant API as ProgramX API (exchange)
    participant DB as SQL database
    participant Auth as OSM authorization server

    Operator->>API: Initiate key exchange
    API->>Config: Read clientId, scopes and callback URI
    API-->>Operator: Return OSM authorization URL
    Operator->>Auth: Open URL, sign in and grant access
    Auth-->>Operator: Redirect to callback with authorization code
    Operator->>API: Call exchange callback with code
    API->>Config: Read clientId and callback URI
    API->>DB: Read client secret
    API->>Auth: Exchange code, clientId, client secret and callback URI
    Auth-->>API: Access token and optional refresh token
    API->>DB: Store access token and any refresh token securely
    API-->>Operator: Report completion without tokens
```

Store `clientId` in API configuration. Store the client secret and tokens encrypted in SQL, with encryption keys managed separately from the database and access restricted to the API's identity. Keep access tokens server-side; never send OSM credentials or tokens to Angular or log them. Restrict initiation to authorised operators, validate OAuth `state` and use PKCE if supported by OSM.

#### Token refresh

```mermaid
sequenceDiagram
    participant Config as API configuration
    participant API as ProgramX API
    participant DB as SQL database
    participant Auth as OSM authorization server

    Note over API: Access token requires refresh
    API->>Config: Read clientId
    API->>DB: Read client secret and refresh token
    API->>Auth: Request refreshed token
    Auth-->>API: New access token and optional refresh token
    API->>DB: Store access token and replace refresh token if rotated
```

Coordinate refresh across API instances, persist the access token and any rotated refresh token atomically, and require operator reauthorisation if no refresh token is issued, or if refresh is revoked or fails permanently.

### OSM integration boundary

- An infrastructure adapter implements an application-layer interface for reading meetings, events and attachments. It uses a configured section and authorised OSM account; callers cannot supply an OSM section, URL, token or upstream request.
- Obtain OSM's permission, developer credentials, applicable terms and least-privilege section access before implementation. The [community-maintained OSM API reference](https://github.com/newcastlescouts/osm-api-docs) describes OAuth 2.0 and possible programme, event and file operations, but is unofficial and subject to change. Confirm the supported authentication flow, scopes, endpoints, field meanings, publication flags and download permissions directly with OSM before relying on them.
- Candidate operations for investigation, **not verified contracts**, include programme summaries and details (`GET /ext/programme/`), event listings (`GET /ext/events/summary/`), and meeting attachment manifests. See the community [programme](https://opensource.newcastlescouts.org.uk/llms/programme.md), [events](https://opensource.newcastlescouts.org.uk/llms/events.md), and [files](https://opensource.newcastlescouts.org.uk/llms/files.md) references. Do not call member, attendance, payment or rota-member endpoints to obtain individual records. Some upstream event responses include member data even when only event details are wanted; avoid such responses where possible and never forward or log them.
- Use a managed server-side OAuth credential lifecycle, secure secret storage, TLS, bounded timeouts and concurrency. Relay an OSM `429` immediately rather than retrying it internally; for other retryable failures, retry only safe reads with bounded backoff. Treat upstream authentication failures as an operational error, not as evidence that the ProgramX user lacks access.
- Fetch Scouts content from OSM on demand for each request. Do not persist or cache the content in ProgramX or the client; return `Cache-Control: no-store` for content responses. Transient processing in memory and user-initiated file downloads are permitted. OAuth credentials and tokens remain stored securely as described above.
- Log every OSM request attempt and its response or failure using the privacy-safe metadata defined in [Logging and Observability](logging-and-observability.md#osm-requests-and-responses). Do not store PII or raw OSM request or response content.

### Access and session

Scouts data approved for public access is available to guests and signed-in users. The Scouts and Scout scores tabs are visible to users with the Scouts or admin role, or when the `app=scouting` parameter activates them for the session, including when OSM is unavailable. The parameter is a navigation context, not an authorization credential. The existing `service=1stmarown-scouts` parameter selects the Scouts dashboard but does not activate the tabs.

Keep query-activated visibility of both links for the current browser tab session across reloads and ProgramX sign-in changes. Without either an eligible role or session activation, neither link appears. See the [activation examples](../../README.md#scouting-application-activation). Administrators can grant or remove the Scouts role independently of the user's normal or admin role. Apply publication checks to lists, details and downloads; knowing an ID does not make unpublished content accessible. Parent Portal remains separate and requires the user's own OSM authentication. OAuth credentials and tokens must not appear in logs, analytics, error responses or referrer headers.

### Endpoints

These are ProgramX routes, not OSM routes. The existing API uses unversioned `/api` routes; any breaking change requires an explicit versioning decision.

| Method and route | Purpose | Success |
|---|---|---|
| `GET /api/scouts/activities` | List accessible meetings and events, newest start first. | `200` with `{ "items": [...], "offset": 0, "limit": 20, "hasMore": false }` |
| `GET /api/scouts/activities/{type}/{id}` | Get one accessible meeting or event. `type` is `meeting` or `event`. | `200` with one activity |
| `GET /api/scouts/activities/{type}/{id}/attachments/{attachmentId}` | Download an approved attachment belonging to that activity. | `200` file stream |

`GET /activities` accepts optional ISO 8601 `from` and `to` timestamps, inclusive at `from` and exclusive at `to`, plus `offset` (default 0, minimum 0) and `limit` (default 20, range 1–100). Default a missing `from` to 90 days before the request and a missing `to` to 365 days after the request, in the configured section's time zone; reject inverted ranges or ranges longer than two years. Merge all publicly approved meetings and events in the requested interval before sorting and paging. Sort by start time descending, then type and ID ascending for ties. Offset pagination reflects live upstream data, so changes between requests may cause duplicates or omissions. An empty result is a successful `200` with `items: []`, not an upstream-error fallback.

Attachment IDs are opaque to the client and resolved against the publicly approved activity and configured section. Stream only explicitly approved, parent-visible files; verify ownership, content type and size, send `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`, and do not redirect to arbitrary upstream URLs. Reject unknown or unapproved files. Configure a maximum download size and enforce it while streaming.

### Activity representation

The same representation is returned for list items and detail:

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

Only content explicitly approved for public access may be returned. Parent-visible status alone is not proof that free text or attachments contain no personal information: titles, descriptions, filenames and file contents require a documented publication review or equivalent approved control. Never expose names, member identifiers, attendance lists, contact, medical, payment or precise location data. If a safe publication decision cannot be established, withhold that content.

### Errors and verification

Use the existing `{ "error": { "code": "...", "message": "...", "details": ... } }` envelope with a correlation ID in `details`, without upstream payloads, secrets or stack traces. Return `400` for malformed input, `404` for inaccessible or unknown activities and attachments, `429` for local rate limiting or an OSM `429`, `502` for invalid upstream responses, `503` for unavailable OSM, and `504` for upstream timeouts. Relay a valid OSM `Retry-After` header with the `429`, when present; expose it to cross-origin clients when applicable. Do not invent a retry time if it is absent. Log redacted metadata, correlation IDs and stack traces that contain no PII or secrets.

Before implementation, validate OSM permissions and field mappings with the provider and privacy owner. Test access by guests and signed-in users, section isolation, publication filtering, absence of personal data, date sorting/pagination, unknown fields, attachment ownership and download limits, upstream errors and rate limiting. Verify OSM `429` responses reach the client with `Retry-After` when supplied, without an internal retry. Verify each request retrieves current upstream content without persisting or caching it. Test that every OSM request attempt and outcome is logged without PII, content or credentials, including failures and retries. Use synthetic fixtures; do not record live personal data in tests.

## OSM API consumption

The Angular client calls the ProgramX API, which retrieves the requested Scouts content from OSM. Only the ProgramX API uses the OSM access token; the client never receives the token. The client shows a spinner while each request is pending and replaces it with the result, empty state or error when the request finishes.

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
    else OSM rate-limits the request
        OSM-->>API: 429 and optional Retry-After
        API-->>Angular: 429 and optional Retry-After
        Note over Angular: Hide spinner and show rate-limit message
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
