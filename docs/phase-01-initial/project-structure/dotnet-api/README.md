# .NET API

The .NET API will provide the functionality for the [../angular-client](../angular-client/README.md).

## Technologies used

| Technology | Purpose |
|---|---|
| .NET | Core technology to provide web-based API using Controllers. |
| Docker | Package and run the API in an Alpine-based .NET container suitable for development and hosting. |

The latest stable versions of each technology will be used.

The container image will use an Alpine-based .NET build that supports the SDK needed for development and the ASP.NET runtime needed to host the API.

## Architecture

```mermaid
flowchart LR
    subgraph Docker["Docker Container<br/>Alpine-based .NET"]
        subgraph API[".NET Web API"]
            Controllers["Controllers<br/>HTTP endpoints and model binding"]
            App["Application Layer<br/>Use cases, orchestration, validation"]
            Domain["Domain Layer<br/>Entities and business rules"]
            RepoPort["Repository Interfaces"]

            Controllers --> App
            App --> Domain
            App --> RepoPort
        end

        subgraph Infrastructure["Infrastructure"]
            Repo["Repository Implementations"]
            EF["Entity Framework Core<br/>DbContext and mappings"]
            Repo --> EF
        end
    end

    RepoPort -. "implemented by" .-> Repo
    EF -->|"SQL / provider"| Database[("Database")]
```

Controllers provide the HTTP API surface, while application use cases coordinate domain behavior and persistence. Domain business rules stay independent of the database; infrastructure implements persistence with Entity Framework Core through the repository abstraction.

# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.
- Follow approved architecture decisions.
- Keep implementation aligned with architecture diagrams.
- Record and justify any implementation deviation.

All requests will be recorded, including (where available):
* Referrer. The referrer must be recorded, particularly where the user has been sent a link. 
* IP Address
* Request URL
* Request verb
* User ID
* Query string. Some query strings will be used to indicate origin (eg. `rs` being "wsp" meaning WhatsApp Scout Parents)

## Services

The API will provide services over and above the core services required. These services are details in the table. Core services do not require a separate API area endpoint.

| Service | Is core | Purpose | Authorisation requirements | API area endpoint | In this phase? |
|---|---|---|---|---|---|
| Authentication | Yes | Provides authentication and authorisation functions suitable for use with services to validate access. | Always authorised | | Yes |
| Home | Yes | Provides an overview of all authenticated services | If authorised for a service, fuller report; otherwise summary | | Yes |
| Scouts | No | Interacts with Online Scout Manager to provide an unauthenticated link to the authenticated Parent Portal | Always authorised | `scouts` | No |

This is not an exhaustive list.
