[![Deploy to Azure](https://github.com/ProgramX-NPledger/ProgramX-WebApi/actions/workflows/deploy-to-azure.yml/badge.svg)](https://github.com/ProgramX-NPledger/ProgramX-WebApi/actions/workflows/deploy-to-azure.yml)

# ProgramX-WebApi
A web API designed to service a client such as ProgramX-AngularClient

See the [Project Structure](docs/phase-01-initial/project-structure/README.md) for the application architecture and component documentation.

## Starting

From the repository root, use **two PowerShell terminals**. This starts the app with local SQL Server so sign-in works.

### 1. Start SQL and the API

Start Docker Desktop, then run:

```powershell
docker compose up -d sql
docker compose ps
```

Wait until SQL reports **healthy**. Then, in the same terminal:

```powershell
$sqlPassword = (docker compose config --format json | ConvertFrom-Json).services.sql.environment.MSSQL_SA_PASSWORD
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=ProgramX;User Id=sa;Password=$sqlPassword;TrustServerCertificate=True"
$env:Database__Provider = "SqlServer"

$key = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key)
$env:Jwt__SigningKey = [Convert]::ToBase64String($key)

dotnet ef database update --project .\src-webapi\src\ProgramX.Data --startup-project .\src-webapi\src\ProgramX.Api
```

**First time only**, create an administrator using this command or the HTTP alternative below. The password must have at least 12 characters, including uppercase, lowercase, a digit, and a symbol:

```powershell
$adminPassword = [System.Net.NetworkCredential]::new('', (Read-Host "Administrator password" -AsSecureString)).Password
dotnet run --project .\src-webapi\src\ProgramX.Api --launch-profile http -- bootstrap-admin --username admin --email admin@example.test --password $adminPassword
Remove-Variable adminPassword
```

The bootstrap command only works when no account exists. Its password argument may be visible to other local processes.

Start the API:

```powershell
dotnet run --project .\src-webapi\src\ProgramX.Api --launch-profile http
```

#### Alternative: bootstrap through the API

The endpoint creates the `admin` account only when no account exists. It requires the SQL database above and a separately configured bootstrap secret.

- **Local:** Before starting the API, set `$env:Bootstrap__Secret` in the API terminal to a long, randomly generated secret. Restart the API if it is already running:

  ```powershell
  $env:Bootstrap__Secret = [System.Net.NetworkCredential]::new('', (Read-Host "Bootstrap secret" -AsSecureString)).Password
  ```

- **Azure:** Add a long, randomly generated `BOOTSTRAP_SECRET` to the GitHub Actions `production` environment and deploy the API. Use the Azure **API** URL, not the Static Web App URL, and use HTTPS.

In another PowerShell terminal, call the endpoint, entering the configured secret and the new account credentials when prompted:

```powershell
$apiBaseUrl = "http://localhost:5202" # For Azure, replace with the HTTPS API URL.
$bootstrapSecret = [System.Net.NetworkCredential]::new('', (Read-Host "Bootstrap secret" -AsSecureString)).Password
$adminEmail = Read-Host "Administrator email"
$adminPassword = [System.Net.NetworkCredential]::new('', (Read-Host "Administrator password" -AsSecureString)).Password

try {
    $body = @{ email = $adminEmail; password = $adminPassword } | ConvertTo-Json
    Invoke-RestMethod -Method Post -Uri "$apiBaseUrl/api/admin/bootstrap" `
        -Headers @{ "X-Bootstrap-Secret" = $bootstrapSecret } `
        -ContentType "application/json" -Body $body
}
finally {
    Remove-Variable bootstrapSecret, adminPassword, body -ErrorAction SilentlyContinue
}
```

The endpoint logs attempt metadata and outcomes, not passwords or the secret. An incorrect secret returns `401`; an existing account returns `409`; invalid account details return `422`; and a missing secret or unsupported database returns `503`. After bootstrapping, remove the GitHub secret and redeploy to disable the Azure endpoint, or remove `Bootstrap__Secret` and restart the local API.

### 2. Start Angular

In a second terminal at the repository root:

```powershell
npm.cmd --prefix .\src-angularclient ci
npm.cmd --prefix .\src-angularclient start
```

Open **http://localhost:4200** and select **Sign in** from the profile menu. The sign-in page should show **API status: Connected**; sign in with the administrator account you created. The profile menu shows **Sign out** once authenticated; the rail shows Home, Scout scores and, depending on your [roles](docs/phase-01-initial/documentation/README.md#roles), Scouts, Scout requests and Admin.

### 3. Run automated tests

From another terminal at the repository root:

```powershell
dotnet test .\src-webapi\ProgramX.sln --configuration Release
npm.cmd --prefix .\src-angularclient test -- --watch=false
```

Press `Ctrl+C` in each application terminal to stop it. The SQL container is for local development; recreating it can remove its data.

## OSM authentication

The Scouts dashboard requests upcoming meetings and events across available current and future terms from OSM for section `54338`, earliest date first. Titles, dates, times, helper status, parent-facing descriptions and assigned event kit lists are **public**, including for guests; there is no automatic restriction or review filter. The section owner must remove restricted or personal content from OSM before it appears. Today's activities are included; unavailable times are marked as such. Meeting details are requested when the programme summary omits a start time. Text in square brackets in a description becomes a tag; detail pages show the rest of the parent-facing description with Markdown formatting. Event detail responses from OSM may contain member information, which is not returned or logged. OSM's unofficial API and its future-term coverage require live verification.

Processed public OSM data and file lists are cached in SQL until invalidated; they do not expire based on age. Changes made directly in OSM, including new activities or terms, are not detected automatically. Administrators can use **Flush OSM cache** to invalidate the cache; each item is reloaded on its next request. OSM reauthorization also invalidates the cache. File downloads and their authorization checks remain live. A complete SQL outage can also prevent live OSM access because OSM credentials are stored in SQL.

The API container includes Alpine's `tzdata` package so the dashboard can determine today's date in `Europe/London`, including daylight saving time. Rebuild and redeploy the API image after changing its time-zone data.

Activity cards show a paperclip when files are available. File availability is checked separately from the activity list; if the check fails, the dashboard offers a retry.

Cards also show “Participate at home” when OSM reports that feature enabled. The dashboard checks this separately and reports unknown or unavailable statuses; meeting and event settings are read from their respective OSM detail endpoints.

Event details show a maximum attendee count when OSM sets a limit. If the limit includes leaders, confirmed adult and Young Leaders are deducted; this count can change as their attendance changes. When the limit or required leader counts are unavailable, the page directs users to Parent Portal instead of guessing.

Event detail pages also show OSM's booking confirmation deadline and whether parents may change their response before that deadline. Missing settings are shown as unavailable.

The detail page's WhatsApp button shares a public API preview link in a friendly message with the activity title, date and time. The preview and destination URLs include `service=1stmarown-scouts&src=whatsapp&typ=vanilla`. The API serves Open Graph metadata and the Scouts logo, then opens the detail page for visitors. The frontend origin must be listed in `Frontend:Origins`, and both the API and frontend must be publicly reachable. WhatsApp controls preview display and caching; the separately copyable direct link and QR code, which include `src=share&typ=link`, do not provide activity-specific previews.

Recent posts combine up to 10 items from the 1st Marown, BBC News Scouts, British Scouting Overseas and Scouts UK YouTube feeds. Source failures are logged and shown on the dashboard.

To configure authorization:

1. Register `https://programx-f0e5gdf5cqd4hkbe.westus2-01.azurewebsites.net/api/admin/osm/callback` as the OSM application's redirect URI. For another deployment use its API origin and the same path.
2. Add GitHub Actions repository or production environment secrets `OSM_CLIENT_ID` and `OSM_CLIENT_SECRET`. Restrict access to GitHub secrets and Azure Web App settings. Never commit them.
3. Deploy. The workflow applies the SQL migration and configures the API redirect URI from `API_BASE_URL`. Supply both client secrets; if neither is supplied the workflow leaves existing OSM settings unchanged.
4. Sign in to ProgramX as an administrator, open **Administration → Connect OSM**, then sign in and grant access at OSM. The callback confirms completion. `POST /api/admin/osm/verify` returns `204` when a token is available; it requires a ProgramX administrator bearer token.

Access and refresh tokens are encrypted using ASP.NET Core Data Protection keys stored in the same SQL database without separate key encryption. Anyone with sufficient database access can obtain both keys and tokens; protect database access and backups accordingly. Refresh is serialized across API instances. If refresh fails or no refresh token is returned, authorize again. OAuth credentials and tokens never go to Angular. Request logs contain metadata only, not OSM bodies or credentials.

Existing certificate-protected data-protection keys cannot be read without their certificate. If a deployment previously used one, migrate its key ring before removing access to the certificate; do not delete the shared keys. Reauthorization alone may not recover other protected application data.

For local development configure `Osm__ClientId`, `Osm__ClientSecret`, and `Osm__RedirectUri` through secure process environment variables or .NET user secrets. GitHub secrets are not automatically available locally. The local redirect must also be registered with OSM and end in `/api/admin/osm/callback`. SQL Server is required. Restart the API after changing settings. The public upcoming endpoint permits six requests per minute per API instance and relays OSM rate limits.

The default requested OSM scopes are `section:event:read section:programme:read section:member:read section:badge:read section:attendance:read`. Score entry and CSV imports require `section:member:read` to load Members and Patrols; attendance updates request `section:attendance:read`. Override the complete, space-separated list with `Osm__Scopes` (for example, in the local environment or Azure App Service settings), and include both scopes when using these features. Use single spaces between valid OAuth scope tokens; an empty or invalid setting prevents authorization. Adding member access requests permission to read personal details, so grant only scopes needed by the integration. After changing scopes, restart the API and use **Administration → Connect OSM** again; existing tokens do not gain new permissions automatically. If Member lookup is denied, an administrator must reconnect OSM and grant `section:member:read` for the configured section. Member and badge read access have not been confirmed to authorize section files.

The administration card distinguishes scopes currently configured for the next connection from scopes reported as granted by OSM. Granted scopes are unavailable for older authorizations, or when OSM does not return a `scope` value; reconnecting may not resolve this if OSM omits it.

Meeting badges come from the programme summary; event badges are fetched separately from OSM's event badge endpoint. If event badges are unavailable, the activity remains visible without them and the failure is logged. Live OAuth access to the event badge endpoint has not yet been verified.

Upcoming meeting and event detail pages publish files from the meeting programme attachment manifest and the event `public` attachment manifest. The section owner has approved public access to all files returned by these sources, including files not marked parent-visible, and must ensure they contain no restricted or personal information. The API does not check individual file visibility. Whether other event attachment modes contain additional files is not yet verified. Live OSM permissions and activity-file downloads also remain unverified.

Only files belonging to a currently upcoming activity can be listed or downloaded. Each download rechecks that activity's manifest; files are served as attachments with no-store and nosniff headers, with a 25 MiB limit. An unavailable manifest is reported separately from an empty one.