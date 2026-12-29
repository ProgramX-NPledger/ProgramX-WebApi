# .NET API

The .NET API will provide the functionality for the [../angular-client](../angular-client/README.md).

## Technologies used

| Technology | Purpose |
|---|---|
| .NET 10 LTS | Core technology to provide web-based API using Controllers. |
| Docker | Package and run the API in an Alpine-based .NET container suitable for development and hosting. |
| GitHub Container Registry | Store the API container image for Azure Web App for Containers to deploy. |

The API targets .NET 10 LTS, using current supported servicing updates. Use matching Alpine-based .NET 10 SDK images for containerized development and build, and a compatible Alpine ASP.NET 10 runtime image to host the API. The API must remain cross-platform and must not depend on Windows-only hosting.

The Alpine API image includes `tzdata` so upcoming activity dates can be evaluated in `Europe/London`, including daylight saving time. Rebuild and redeploy the image after changing its time-zone data.

The production API container image will be published to GitHub Container Registry and run in Azure Web App for Containers. The API will authenticate to Azure SQL using SQL username/password credentials supplied through secure runtime configuration. Azure SQL is outside the API container. LocalDB is used only for development when the API is run natively on Windows; containerized development uses a network-reachable database outside the container.

## Architecture

```mermaid
flowchart LR
    subgraph ACA["Azure Web App for Containers"]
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
    end

    RepoPort -. "implemented by" .-> Repo
    EF -->|"SQL over TLS<br/>SQL username/password"| Database[("Azure SQL<br/>Production database")]
```

Controllers provide the HTTP API surface, while application use cases coordinate domain behavior and persistence. Domain business rules stay independent of the database; infrastructure implements persistence with Entity Framework Core through the repository abstraction.

For Scout scores, controllers enforce public-read versus `scouting`-role access, application use cases calculate term and Patrol aggregates and validate imports, domain rules own the fixed reason values and score visibility/deletion behavior, and the data layer persists the ledger. OSM Member and term lookups stay behind an infrastructure adapter.

# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.
- Follow approved architecture decisions.
- Keep implementation aligned with architecture diagrams.
- Record and justify any implementation deviation.

Record operational requests using privacy-safe metadata, including a generated correlation ID, route template, request verb, status and duration. Do not put PII, full URLs, query strings, referrers, IP addresses, user identifiers, credentials or tokens in operational logs. Page-visit records are a separate SQL dataset with the collection and retention described in the [user guide](../../../phase-02-scouts/documentation/README.md#page-visits-and-privacy). See [Logging and Observability](logging-and-observability.md) for OSM dependency logging.

