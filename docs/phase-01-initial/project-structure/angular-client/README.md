# Angular Client

The Angular Client will use the [../dotnet-api](../dotnet-api) to provide functionality for the user.

## Technologies used

| Technology | Purpose |
|---|---|
| Angular | Rich UI production. |
| Tailwind CSS | Use of CSS to achieve standardised formatting across device types. |
| DaisyUI | Availability of rich controls to support the user in mavigation, data-entry, etc. |
| Azure Storage static website | Hosts the built Angular application in production. |

The latest stable versions of each technology will be used.

## Architecture

```mermaid
flowchart LR
    User([User]) --> Browser

    subgraph Browser["Browser"]
        Router["Angular Router"]
        Components["Pages and Components"]
        Services["Application Services"]
        HttpClient["Angular HttpClient"]

        Router --> Components
        Components --> Services
        Services --> HttpClient
    end

    StaticSite["Azure Storage Static Website<br/>Angular assets"]
    Browser["Browser<br/>Angular Client"]
    subgraph ACA["Azure Container Apps"]
        subgraph Docker["Alpine-based .NET API container"]
            API[".NET Web API"]
        end
    end
    Data[("Azure SQL<br/>(production)")]

    StaticSite -->|"Serves application"| Browser
    HttpClient <-->|"HTTPS / JSON<br/>Bearer JWT for protected requests"| ACA
    API -->|"SQL over TLS<br/>SQL username/password"| Data
```

The "Angular Client" deliverable is the contents of the "Browser" container.

In development, LocalDB is used only when the API runs natively on Windows. The containerized API connects to a network-reachable database outside the container.

The [UI Designs](ui-designs/) folder has descriptions for each screen.

