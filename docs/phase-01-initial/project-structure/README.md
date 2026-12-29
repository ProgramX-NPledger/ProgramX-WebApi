# Project Structure

The project is split into three parts:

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

    StaticSite -->|"Serves application"| Client
    Client <-->|"HTTPS API requests / responses"| ACA
    API <-->|"SQL over TLS<br/>SQL username/password"| Database
```

| Component | Description | Technology | Reference | Folder name |
|---|---|---|---|---|
| Angular Client | Provides a user-interface for the user. | Angular, Azure Static Web Apps | [Angular client overview](angular-client/README.md) | `src-angularclient` |
| .NET Web API | Cross-platform API consumed by the **Angular Client**, containerized for hosting. | .NET, Docker (Alpine), GitHub Container Registry, Azure Web App for Containers | [.NET API architecture](dotnet-api/README.md#architecture) | `src-webapi` |
| Database | Persistent storage accessed by the API; hosted outside the API container. | LocalDB for native Windows development; Azure SQL with SQL username/password authentication in production | [Data and database design](dotnet-api/data-and-database-design.md) | |

The .NET API manages database access and schema through Entity Framework Core. LocalDB is used only when running the API natively on Windows; containerized development uses a network-reachable database outside the container.

## Detailed documentation

### Angular client

- [Angular client overview and architecture](angular-client/README.md)

### .NET Web API

- [API architecture](dotnet-api/README.md#architecture)
- [Solution structure](dotnet-api/solution-structure.md)
- [API design](dotnet-api/api-design.md)
- [Data and database design](dotnet-api/data-and-database-design.md)
- [Dependency injection and configuration](dotnet-api/dependency-injection-and-configuration.md)
- [Logging and observability](dotnet-api/logging-and-observability.md)

### Cross-cutting implementation guidance

- [Authentication and authorization](authentication-and-authorization.md)
- [Validation and error handling](validation-and-error-handling.md)
- [Testing](testing.md)
- [Build and delivery](build-and-delivery.md)
