# Project Structure

Phase 3 adds a public Patrol score dashboard and role-restricted score management to the existing Angular client and .NET API. The API is the only component that communicates with Online Scout Manager (OSM); member and term data used by score features comes from OSM.

```mermaid
flowchart LR
    StaticSite["Azure Static Web Apps<br/>Angular assets"]
    Client["Browser<br/>Angular Client"]
    subgraph ACA["Azure Web App for Containers"]
        subgraph Docker["Alpine-based .NET API container"]
            API[".NET Web API"]
        end
    end
    Database[("Azure SQL<br/>(production database)")]
    OSM["Online Scout Manager API"]

    StaticSite -->|"Serves application"| Client
    Client <-->|"HTTPS API requests / responses"| API
    API <-->|"SQL over TLS<br/>SQL username/password"| Database
    API <-->|"HTTPS"| OSM
```

| Component | Description | Technology | Reference | Folder name |
|---|---|---|---|---|
| Angular client | Provides the dashboard, navigation and loading states; calls the ProgramX API. | Angular, Azure Static Web Apps | [Angular client overview](angular-client/README.md) | [`src-angularclient`](../../../src-angularclient) |
| .NET Web API | Serves the client and coordinates the OSM integration. | .NET, Docker (Alpine), GitHub Container Registry, Azure Web App for Containers | [.NET API architecture](dotnet-api/README.md#architecture) | [`src-webapi`](../../../src-webapi) |
| Database | Stores the score ledger, application data, OSM tokens, and data-protection keys. Hosted outside the API container. | SQL Server; Azure SQL in production | [Data and database design](dotnet-api/data-and-database-design.md) | |
| OSM API | External source of approved Scouts content, accessed by the ProgramX API. | Online Scout Manager | [Scouts API design](../../phase-02-scouts/project-structure/dotnet-api/api-design.md#scouts-api) | |

Score entries are stored in a SQL ledger, with Member ID, Patrol ID, and Patrol name retained for attribution. Member names are not persisted. The .NET API manages its database through Entity Framework Core. LocalDB is a native Windows development option; containerized development uses a network-reachable SQL Server.

## Repository layout

- [`src-angularclient/src/app`](../../../src-angularclient/src/app) contains the Angular shell, core API client and feature pages.
- [`src-webapi/src/ProgramX.Api`](../../../src-webapi/src/ProgramX.Api) hosts the HTTP API and application configuration.
- [`src-webapi/src/ProgramX.Contract`](../../../src-webapi/src/ProgramX.Contract) defines API contracts.
- [`src-webapi/src/ProgramX.Model`](../../../src-webapi/src/ProgramX.Model) contains application models.
- [`src-webapi/src/ProgramX.Domain`](../../../src-webapi/src/ProgramX.Domain) contains domain rules and repository interfaces.
- [`src-webapi/src/ProgramX.Data`](../../../src-webapi/src/ProgramX.Data) implements persistence and contains EF Core migrations.
- [`src-webapi/tests`](../../../src-webapi/tests) contains API tests.

## Detailed documentation

### Angular client

- [Angular client overview and architecture](angular-client/README.md)
- [Dashboard](angular-client/ui-designs/dashboard.md)

### .NET Web API

- [API architecture](dotnet-api/README.md#architecture)
- [Solution structure](dotnet-api/solution-structure.md)
- [API design](dotnet-api/api-design.md)
- [Data and database design](dotnet-api/data-and-database-design.md)
- [Logging and observability](dotnet-api/logging-and-observability.md)

### Cross-cutting implementation guidance

- [Score API design](dotnet-api/api-design.md#scout-scores-api)
- [Validation and error handling](validation-and-error-handling.md)
- [Testing](testing.md)
