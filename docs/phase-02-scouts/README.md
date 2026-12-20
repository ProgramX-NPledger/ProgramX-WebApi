# Phase 2: Scouts

This is a Service that has the following attributes:

| Property | Value | Description |
|---|---|---|
| Icon | Scouting logo | The icon for the left-hand navigation rail |
| Theme | #4d2177 | The colour of the application |
| Friendly name | 1st Marown | Name of the service to appear beneath the icon in the left-hand rail |
| ID | 1stmarown-scouts | URL slug that can be used for navigation |

## Requirements summary

### Access and dashboard

- Publicly approved Scouts content is available to guests and signed-in users. The `service=1stmarown-scouts` URL parameter enables the application tab for the session, even after the parameter is removed or sign-in status changes.
- Display meetings and events in descending date order, with detail pages, relevant Parent Portal links, approved attachments and shareable links with QR codes. Show whether a location is available without exposing its address.
- Display downloadable files and recent posts from the configured feeds. See the [dashboard](project-structure/angular-client/ui-designs/dashboard.md), [meeting and event](project-structure/angular-client/ui-designs/main.md), [files](project-structure/angular-client/ui-designs/files.md) and [syndication](project-structure/angular-client/ui-designs/syndication.md) designs.
- Show an accessible spinner for each pending ProgramX API request. Stop it on completion, failure, timeout or cancellation and show the appropriate result, empty state or error. For `429`, display a rate-limit message and respect `Retry-After` before allowing a retry; do not retry automatically.

### OSM integration and privacy

- The Angular client calls the ProgramX API, which retrieves approved content from OSM on demand. Do not persist or cache dashboard content; user-initiated downloads are allowed.
- The proposed OAuth design keeps the client ID in configuration and stores the client secret and tokens encrypted in SQL. Only the API uses the OSM access token. OSM must confirm the supported flow and refresh capabilities before implementation.
- Return only content explicitly approved for public access. Do not store PII or expose member information or precise locations. Log every OSM request attempt and outcome using privacy-safe metadata, without request or response bodies or credentials. Stack traces may be stored if they contain no PII or secrets.
- Relay OSM `429` responses to Angular, including `Retry-After` when supplied.

See the [API design](project-structure/dotnet-api/api-design.md) and [logging requirements](project-structure/dotnet-api/logging-and-observability.md) for details.

### Quality and delivery

- Use the existing Angular client, .NET API and SQL infrastructure described in the [project structure](project-structure/README.md).
- The production API has a monthly availability target of at least 95%. The non-functional documents also carry forward Phase 1 response-time and concurrency targets; see [non-functional requirements](non-functional/README.md).
- Validate the requirements with reliable, isolated tests, including access, privacy, loading states, OSM failures and rate limiting. See the [testing guidance](project-structure/testing.md).

The table provides links to requirements in this phase. For architecture and implementation guidance, see the [project structure index](project-structure/README.md).

| Key responsibility/topic | Agent guidance | Expansion reference |
|---|---|---|
| Acceptance criteria | Use the [acceptance criteria](acceptance-criteria/README.md) as the definition of done and cover them with automated tests. | [Acceptance criteria](acceptance-criteria/README.md) |
| Business rules | Implement and validate the [business rules](business-rules/README.md) consistently at the appropriate domain or application layer. Business rules must be proven by validation at the appropriate layer in the architecture. | [Business rules](business-rules/README.md) |
| Functional requirements | Translate the [functional requirements](functional/README.md) into implemented API behavior and background services as applicable. | [Functional requirements](functional/README.md) |
| Non-functional requirements | Design for the [non-functional requirements](non-functional/README.md) covering security, performance, reliability, observability, scalability, and maintainability. Use objective measurements and document where possible. Non-functional requirements must be validated through testing. | [Non-functional requirements](non-functional/README.md) |
| User stories | Trace each [user story](user-stories/README.md) to a controller or endpoint, service behavior, tests, and acceptance criteria. | [User stories](user-stories/README.md) |

## Glossary

The following terms are used in this documentation:

| Term | Definition |
|---|---|
| Member | A member of the Section, typically a young person. |

## Implementation status

Tracked per `docs/AGENTS.md`.

### API

- [x] `GET /api/scouts/activities`, detail, attachment download and `feeds` endpoints (anonymous, rate limited, `Cache-Control: no-store`)
- [x] OSM adapter confined to `ProgramX.Platform.Osm*` (OAuth code + PKCE, refresh, bounded retries, 429 relayed with `Retry-After`, privacy-safe attempt logging)
- [x] Admin endpoints under `api/admin/osm` to store the client secret and authorise
- [x] Correlation id, error envelope and exception handler with stack-trace logging
- [x] OSM credential storage (encrypted with Data Protection) and migration
- [x] Tests for the OSM client pipeline (retry, 429, logging privacy, download limits)
- [x] Tests for the activity service (defaults, validation, ordering, paging)
- [ ] Tests for OSM mapping (publication filter, no PII/location, fail-closed), token service, feed parser/SSRF rules, controller error mapping
- [ ] Verify OSM endpoint shapes against the real service

### Angular client

- [x] `service=1stmarown-scouts` enables the tab for the session; `/scouts` routes guarded
- [x] Dashboard (banner, 75/20/5 layout, per-request spinners, 429 handling, empty/error states)
- [x] Detail page with perma-link and QR code
- [x] Specs for the session, helpers and dashboard
- [ ] Spec for the rail tab (`app.spec.ts` currently fails under Node 26 because `localStorage` is undefined; this failure predates phase 2)

### Deviations and unverified assumptions

- Publication is controlled by `Osm:Publication:ApprovedMeetingIds` / `ApprovedEventIds`; an empty list publishes nothing.
- Event description is read from `extra.at_home.introduction`; background colour from `colour`; the meeting "at home" flag from `config.at_home.enabled`; downloads use `leader_resources/?action=get&path=...`. None of these are verified against OSM.
- `GET /api/scouts/feeds` was added because browsers cannot fetch the RSS sources cross-origin.
- Data Protection keys must persist outside the database (`DataProtection:KeyDirectory`, a volume in `compose.yaml`); losing them requires re-authorising OSM.
- `Osm:ClientId` / `Osm:SectionId` are placeholders.

