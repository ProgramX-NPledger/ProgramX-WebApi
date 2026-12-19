# Angular Client

The Angular Client will use the [../dotnet-api](../dotnet-api) to provide functionality for the user.

## Technologies used

| Technology | Purpose |
|---|---|
| Angular | Rich UI production. |
| Tailwind CSS | Use of CSS to achieve standardised formatting across device types. |
| DaisyUI | Availability of rich controls to support the user in mavigation, data-entry, etc. |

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

    HttpClient <-->|"HTTPS / JSON"| API["Server-based API<br/>(.NET Web API)"]
    API --> Data[("Database")]
```

The "Angular Client" deliverable is the contents of the "Browser" container.

The [UI Designs](ui-designs/) folder has descriptions for each screen.

