# Project Structure

The project is split into three parts:

```mermaid
flowchart LR
    Client["Angular Client"]
    API[".NET Web API"]
    Database[("Database<br/>(persistent storage)")]

    Client <-->|"HTTPS API requests / responses"| API
    API <-->|"Data access"| Database
```

| Component | Description | Technology | Reference | Folder name |
|---|---|---|---|---|
| Angular Client | Provides a user-interface for the user. | Angular | [Angular client overview](angular-client/README.md) | `src-angularclient` |
| .NET Web API | API consumed by the **Angular Client**. | .NET | [.NET API architecture](dotnet-api/README.md#architecture) | `src-webapi` |

The database will be managed by the .NET Web API and will not be seperately documented.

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
