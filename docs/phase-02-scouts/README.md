# Phase 2: Scouts

For instructions on using the Scouts dashboard, see the [user guide](documentation/README.md).

This is a Service that has the following attributes:

| Property | Value | Description |
|---|---|---|
| Icon | Scouting logo | The icon for the left-hand navigation rail |
| Theme | #4d2177 | The colour of the application |
| Friendly name | 1st Marown | Name of the service to appear beneath the icon in the left-hand rail |
| ID | 1stmarown-scouts | URL slug that can be used for navigation |

## Requirements summary

### Access and dashboard

- Highlight the active application in the navigation rail and use a pale Scouts theme for the dashboard and activity pages.
- Use a green theme for the Scout scores navigation tab and workspace.
- Display upcoming meeting and event cards in ascending date order, with time, badges and helper status when available. Cards indicate downloadable files and at-home participation. Detail pages show the parent-facing description, activity files, shareable links and QR codes; events also show booking and kit-list information when available.
- When at-home participation is enabled, show its introduction and selected activities on the meeting or event detail page. Activity links open ProgramX pages with their description, resources and instructions, not Parent Portal.
- Display downloadable files and recent posts from the configured feeds. See the [dashboard](project-structure/angular-client/ui-designs/dashboard.md), [meeting and event](project-structure/angular-client/ui-designs/main.md), [files](project-structure/angular-client/ui-designs/files.md) and [syndication](project-structure/angular-client/ui-designs/syndication.md) designs.
- The loading and rate-limit requirements are described in the [dashboard design](project-structure/angular-client/ui-designs/dashboard.md); the current implementation does not yet enforce `Retry-After` for every retry.

### Scouting application activation

The left-hand rail contains two Scouting applications: **Scouts**, selected by `/?service=1stmarown-scouts`, and **Scout scores**, at `/scout-scores` (currently a placeholder).

Both links are enabled together when either condition is met:

1. The signed-in user has the Scouting role (stored as `scouts`) or the `admin` role. Administrators can grant or remove the Scouts role independently of the normal and admin roles.
2. The current URL, or an earlier navigation in the same browser tab session, contains the exact query parameter `app=scouting`. This also works for guests and is remembered through reloads and sign-in or sign-out using browser session storage. The parameter need not remain in later URLs.

If neither condition is met, neither link appears in the rail. OSM availability does not affect their visibility. For example:

| URL | Result |
|---|---|
| `/?app=scouting` | Activates both links for the session and displays Home. |
| `/?app=scouting&service=1stmarown-scouts` | Activates both links and displays the Scouts dashboard. |
| `/scout-scores?app=scouting` | Activates both links and displays Scout scores. |
| `/?service=1stmarown-scouts` | Selects the Scouts dashboard but does not itself activate either link. |

`app=scouting` controls navigation visibility, not API authorization or publication checks. It is not a credential, and hiding a navigation link does not itself protect a route or API.

Activation deliverables:

- [x] Show both links for users with the Scouts or admin role.
- [x] Remember `app=scouting` for the browser tab session, including across sign-in changes.
- [x] Keep dashboard selection separate from activation and OSM availability.

### OSM integration and privacy

- The Angular client calls the ProgramX API, which caches processed public OSM programme data and file lists in SQL for one hour, with a maximum seven-day stale fallback during transient OSM outages. Downloaded files are not cached. Recent posts are cached in memory for two minutes.
- An administrator authorizes OSM through the authorization-code flow. Tokens are encrypted using data-protection keys stored alongside them in SQL and never sent to the client. Secure database access and backups because the keys have no separate encryption.
- Titles, dates, times, helper status, parent-facing descriptions, assigned event kit lists and selected at-home content are public without an automatic restriction filter; the section owner must remove restricted or personal content in OSM before publication. Do not expose member information or precise locations. The OSM event detail response may include member records, which are discarded without logging or returning them. Log request metadata without bodies or credentials.
- Required OSM request failures, including `429` and any `Retry-After`, are relayed to Angular. Optional badge and at-home detail lookup failures leave the main activity available; see [error handling](project-structure/dotnet-api/api-design.md#errors-and-verification).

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


