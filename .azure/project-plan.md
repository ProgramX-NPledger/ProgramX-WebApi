# Project Plan

**Status**: Integrated
**Execution Mode**: auto
**Created**: 2026-12-21
**Mode**: AUGMENT

---

## 1. Project Overview

**Goal**: Add the read-only Phase 2 1st Marown Scouts service to the integrated ProgramX Angular and .NET platform. The service will present approved meetings, events, attachments, and recent RSS posts through the ProgramX API, with the API acting as the only OSM client and preserving guest, signed-in, privacy, loading, timeout, and rate-limit behavior.

**App Type**: SPA + API

**API Login**: Yes

**Mode**: AUGMENT

**Deployment Plan**: Existing AUGMENT repository with no deployment plan found

**Phase 1 Execution Status**: Integrated. The Angular client, .NET API, Azure SQL schema, live REST client, authentication, account/role administration, service catalog, Docker support, tests, and deployment workflow are implemented and verified. Phase 2 begins from this integrated baseline and adds the Scouts feature without replacing or resetting Phase 1.

**Phase 2 Architecture**: Angular requests approved Scouts content only from ProgramX REST routes. ASP.NET Core controllers validate ingress and delegate to application services. The OSM adapter implements an application-facing interface and uses server-side OAuth credentials to read a configured section; it never returns credentials or upstream PII to Angular. EF Core remains the persistence boundary for existing application data and proposed encrypted OSM credentials/tokens. Scouts dashboard content is fetched on demand and is not persisted or cached in ProgramX or the browser.

---

## 2. Backend - ASP.NET Core

| Component | Technology |
|-----------|-----------|
| **Language** | C# |
| **Runtime** | .NET |
| **Framework** | ASP.NET Core |
| **Package Manager** | dotnet (NuGet) |
| **Test Runner** | NUnit |
| **Mocking Library** | NSubstitute |
| **Test Command** | dotnet test |
| **Orchestration** | docker-compose |

Preserve the Phase 1 controller, application, domain, repository, and EF Core layers. Add proposed assemblies in the `ProgramX.Platform.Osm` namespace/assembly prefix, including contract/model, application, infrastructure, and tests. The integration must have a read-only OSM adapter behind an interface, bounded HTTP timeouts, safe-read retry behavior, immediate `429` handling, opaque attachment IDs, publication fail-closed checks, privacy-safe structured logging, and no API caching of OSM dashboard content.

Before implementation, confirm supported OSM OAuth flow, refresh capability, scopes, endpoint contracts, field mappings, publication flags, and download permissions directly with OSM. The OAuth design remains proposed until confirmed. Store the client secret and tokens encrypted in SQL; keep the client ID in API configuration. Managed server-side authorization, section isolation, and TLS are required.

---

## 3. Frontend — Web App

| Component | Technology |
|-----------|-----------|
| **Language** | TypeScript |
| **Framework** | Angular |
| **Styling** | Tailwind CSS |
| **Component Library** | daisyUI |
| **Package Manager** | npm |
| **Test Runner** | Jest |
| **Mocking Library** | jest.mock |
| **Test Command** | npm test |

Extend the existing Angular shell and feature structure. The additional Scouts role or `service=1stmarown-scouts` enables the application tab; query-string activation persists through sign-in changes and removal of the query parameter. The Scouts dashboard is horizontally composed as 75% activities, 20% RSS posts, and 5% files. Each pending API request has an independent labelled, accessible spinner. The UI stops loading on success, failure, timeout, cancellation, or empty response and presents the corresponding result, empty state, retry, or rate-limit message. A `429` without `Retry-After` asks the user to try later; the UI never retries automatically.

---

## 4. Services Required

| Azure Service | Role in App | Environment Variable | Default Value (Local) | Classification |
|---------------|------------|---------------------|----------------------|----------------|
| Azure SQL | Phase 1 application persistence and proposed encrypted OSM credentials/tokens | `ConnectionStrings__DefaultConnection` | `Server=(localdb)\MSSQLLocalDB;Database=ProgramX;Trusted_Connection=True` | Essential |
| Azure Storage | Host Angular static website assets | `STATIC_SITE_STORAGE_ACCOUNT` | Azure Storage emulator/standard storage | Essential |
| Azure Container Apps | Host the Alpine .NET API container | `API_BASE_URL` | `http://localhost:8080` | Essential |
| GitHub Container Registry | Store the Alpine .NET API container image | `REGISTRY_HOST` | `ghcr.io` | Essential |
| GitHub Actions | Build, test, migrate, and deploy all deliverables | `DEPLOYMENT_TARGET` | Local build and test | Essential |
| Azure Application Insights | Structured API, dependency, health, availability, and privacy-safe OSM telemetry | `APPLICATIONINSIGHTS_CONNECTION_STRING` | Local console/Application Insights SDK disabled | Enhancement |
| Online Scout Manager | Approved meetings, events, attachments, and programme data | `OSM_*` server-side configuration/user secrets | Not available in local emulator; use synthetic fixtures | Essential |

No dashboard OSM content is stored or cached in Azure SQL, Blob Storage, or the browser. RSS content is retrieved from configured public feeds according to the syndication design.

---

## 5. Prerequisites

The Phase 2 toolchain is the existing Phase 1 toolchain plus no additional OSM SDK or emulator. Confirm OSM provider credentials, permissions, endpoints, and field mappings outside the repository before implementation.

### Run

| Tool | Service(s) | Installed | Version |
|------|------------|-----------|---------|
| .NET SDK 10 | backend, OSM integration | ✅ | 10.0.101 |
| Node.js | frontend | ✅ | v24.12.0 |
| npm | frontend | ✅ | 11.6.2 |
| Angular CLI 21 | frontend | ✅ | 21.2.0 |
| Git | * | ✅ | 2.52.0.windows.1 |
| dotnet-ef | backend/database migrations | ❓ | Not detected in this planning pass |

### Debug

| Tool | Service(s) | Installed | Version |
|------|------------|-----------|---------|
| Docker | API/container dependencies, SQL container option | ✅ | CLI and Engine 29.10.2; daemon ready |
| Docker Compose | API/container dependencies, SQL container option | ✅ | v5.8.1 |
| Vivaldi (Chromium) | frontend | ✅ | 8.3.4191.59 |
| `ms-dotnettools.csdevkit` | backend, OSM adapter | ✅ | 11.12.10 |
| `ms-dotnettools.csharp` | backend, OSM adapter | ✅ | 11.10.7 |
| `angular.ng-template` | frontend Scouts views | ✅ | 22.3.0 |

Double-check all ❓ tools and VS Code extensions before proceeding.

---

## 6. Design System & UI

**Component Library**: daisyUI with Tailwind CSS
**Icons**: Heroicons
**Style Direction**: Preserve the calm, data-dense Phase 1 operations shell and 70 px theme-colored left rail. Use a purple `#4D2177` Scouts theme, green meeting banners, blue event banners, orange helper banners, restrained card elevation, rounded cards, clear parent-portal links, and accessible loading/error states. Keep the rail's selected tab and the main canvas in the remaining viewport.
**Typography**: Segoe UI Variable, Segoe UI, system-ui

### Color Palette

| Token | Hex | Usage |
|-------|-----|-------|
| `primary` | `#4D2177` | Scouts rail state, parent-portal emphasis, primary actions |
| `accent`  | `#1F9D8A` | Positive status and supporting highlights |
| `surface` | `#F4F7FB` | Dashboard and card backgrounds |
| `text`    | `#172033` | Headings and body text |
| `muted`   | `#667085` | Metadata, file sizes, timestamps, secondary copy |
| `border`  | `#D8DEE9` | Dividers, cards, and input borders |

### Pages

| Page | Route | Purpose | Layout |
|------|-------|---------|--------|
| Application Shell | `/` | Persistent rail and profile context | `header, sidebar, main` |
| Home | `/` | Existing identity and authorized service catalog | `header, nav, sidebar, main, card-list, actions` |
| Sign In | `/signin` | Existing username/password authentication | `header, main, form, actions` |
| Protected Administration | `/administration` | Existing account, role, and service administration | `header, sidebar, main, tabs, table, action-bar, modal` |
| Scouts Dashboard | `/` plus `?service=1stmarown-scouts` | Approved meetings, events, RSS posts, and downloadable files | `header, nav, sidebar, main, banner, grid, card-list, table, actions` |
| Scouts Activity Detail | `/scouts/activities/{type}/{id}?service=1stmarown-scouts` | One approved meeting or event with QR/shareable permalink | `header, sidebar, main, split(main|meta), action-bar, modal` |

### Sample Content

```
Scouts Dashboard — activities:
| Type | Title | Start | Status |
| Meeting | Cubs First Aid | 2026-12-22 18:30 | Meeting |
| Event | District Winter Camp | 2027-01-09 09:00 | Event |

Scouts Dashboard — RSS posts:
| Source | Title | Published |
| 1st Marown Scouts | Winter badges workshop | 2026-12-20 14:10 |
| Manx Scouts Events | Island parade information | 2026-12-18 09:30 |
| Scouts UK | First aid resources for groups | 2026-12-17 11:00 |

Scouts Dashboard — files:
| File | Type | Size |
| Winter Camp Kit List | PDF | 248 KB |
| Consent Reminder | PDF | 96 KB |

Scouts Activity Detail — field: title · realistic default: Cubs First Aid
Scouts Activity Detail — field: date · realistic default: 22 December 2026
Scouts Activity Detail — field: location · realistic default: Location is available; details remain in Parent Portal
Scouts Activity Detail — field: permalink · realistic default: /scouts/activities/meeting/demo-first-aid?service=1stmarown-scouts
```

---

## 7. Project Structure

```
ProgramX-WebApi/
├── .azure/
│   ├── project-plan.md
│   └── integration-plan.md
├── .github/
│   └── workflows/
│       └── deploy-to-azure.yml
├── docs/
│   └── phase-02-scouts/
├── src-angularclient/
│   └── src/
│       └── app/
│           ├── core/
│           ├── features/
│           │   ├── scouts/
│           │   │   ├── scouts-dashboard.component.ts
│           │   │   ├── activity-detail.component.ts
│           │   │   ├── activity-list.component.ts
│           │   │   └── scouts-api.service.ts
│           │   └── services/
│           └── shared/
├── src-webapi/
│   ├── ProgramX.sln
│   ├── src/
│   │   ├── ProgramX.Contract/
│   │   ├── ProgramX.Model/
│   │   ├── ProgramX.Domain/
│   │   ├── ProgramX.Data/
│   │   ├── ProgramX.Api/
│   │   │   └── Controllers/
│   │   │       └── ScoutsController.cs
│   │   └── ProgramX.Platform.Osm/
│   │       ├── ProgramX.Platform.Osm.Contract/
│   │       ├── ProgramX.Platform.Osm.Model/
│   │       ├── ProgramX.Platform.Osm.Tests/
│   │       ├── ProgramX.Platform.Osm.Application/
│   │       └── ProgramX.Platform.Osm.Infrastructure/
│   └── tests/
├── Dockerfile
└── compose.yaml
```

This is the proposed Phase 2 layout; the scaffold implementation may adapt names to the verified repository structure but must preserve assembly and feature boundaries.

---

## 8. Route Definitions

| # | Method | Path | Description | Request Body | Response Body | Status Codes |
|---|--------|------|-------------|-------------|--------------|-------------|
| 1 | GET | `/api/health` | Existing Phase 1 health check | — | `{ status, services }` | 200, 503 |
| 2 | POST | `/api/auth/sign-in` | Existing sign-in | `{ username, password }` | `{ accessToken, username, email, role }` | 200, 422 |
| 3 | POST | `/api/auth/sign-out` | Existing sign-out | — | — | 204 |
| 4 | GET | `/api/home` | Existing identity and authorized service catalog | — | `{ username, email, role, services }` | 200, 401 |
| 5 | GET | `/api/admin/accounts` | Existing account list | — | `{ accounts }` | 200, 401, 403 |
| 6 | POST | `/api/admin/accounts` | Existing account provision | `{ username, email, password }` | `{ account }` | 201, 422, 409, 401, 403 |
| 7 | PATCH | `/api/admin/accounts/{id}/status` | Existing status change | `{ status }` | `{ account }` | 200, 404, 422, 401, 403 |
| 8 | PATCH | `/api/admin/accounts/{id}/role` | Existing role change | `{ role }` | `{ account }` | 200, 404, 422, 401, 403 |
| 9 | GET | `/api/admin/services` | Existing service catalog list | — | `{ services }` | 200, 401, 403 |
| 10 | PUT | `/api/admin/services/{id}` | Existing service catalog update | `{ name, displayOrder, audience }` | `{ service }` | 200, 404, 422, 401, 403 |
| 11 | GET | `/api/scouts/activities` | List approved meetings and events from OSM on demand; optional ISO 8601 `from`, `to`, `offset`, `limit` | — | `{ items, offset, limit, hasMore }` | 200, 400, 429, 502, 503, 504 |
| 12 | GET | `/api/scouts/activities/{type}/{id}` | Get one approved meeting or event (`type` is `meeting` or `event`) | — | Approved activity representation | 200, 400, 404, 429, 502, 503, 504 |
| 13 | GET | `/api/scouts/activities/{type}/{id}/attachments/{attachmentId}` | Stream an approved attachment for its activity and configured section | — | File stream | 200, 400, 404, 429, 502, 503, 504 |

All Scouts routes are public; they do not expose OSM credentials or require a bearer token. Responses use `Cache-Control: no-store`, the existing error envelope, and a correlation ID in `details`. Relay a valid upstream `Retry-After` with `429`; do not invent or retry it automatically. Invalid ranges use `400`; unknown/unapproved content uses `404`; invalid upstream responses use `502`; unavailable OSM uses `503`; upstream timeout uses `504`.

---

## 9. Next Steps

### Phase 2 Next Steps

1. Obtain OSM developer approval and confirm OAuth, refresh, scopes, endpoints, field meanings, publication flags, section isolation, and attachment permissions.
2. Add `ProgramX.Platform.Osm` application, contract/model, infrastructure, and test assemblies behind interfaces; do not add direct OSM calls to Angular or controllers.
3. Implement encrypted server-side credential/token storage and refresh coordination, with SQL configuration and keys kept outside source control.
4. Implement the three Scouts API routes, validation, pagination, publication filtering, attachment ownership checks, size limits, privacy-safe DTOs, correlation IDs, `429`/`Retry-After`, and bounded OSM retries only for safe reads.
5. Add the Angular Scouts tab, dashboard, activity detail, attachment downloads, RSS feeds, QR/permalink behavior, independent accessible loading states, empty/error/rate-limit states, and session retention for the `service` parameter.
6. Generate isolated NUnit and Jest coverage for guest/signed-in access, publication filtering, PII absence, sorting/pagination, unknown content, downloads, upstream failures, timeout, cancellation, `429`, and logging redaction.
7. Run release builds, unit tests, Angular build/tests, Docker Compose smoke checks, and a two-concurrent-user performance check. Preserve existing Phase 1 verification and migration behavior.
8. When implementation is complete and reviewed, run the existing Azure deployment workflow and verify HTTPS, health, availability telemetry, privacy-safe Application Insights telemetry, and the production Scouts routes.

Do not begin scaffolding or production-code modification in this planning step. Scaffold only after this revised plan is approved.
