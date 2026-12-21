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

- The Scouts tab is visible to users with the additional Scouts role or when `service=1stmarown-scouts` activates it for the session, including for guests. OSM availability does not affect tab visibility. Administrators can grant or remove the Scouts role independently of the normal and admin roles.
- Highlight the active application in the navigation rail and use a pale Scouts theme for the dashboard and activity pages.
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


