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

Open **http://localhost:4200** and select **Sign in** from the profile menu. The sign-in page should show **API status: Connected**; sign in with the administrator account you created. The profile menu shows **Sign out** once authenticated; the rail shows Home and, for administrators, Admin.

### 3. Run automated tests

From another terminal at the repository root:

```powershell
dotnet test .\src-webapi\ProgramX.sln --configuration Release
npm.cmd --prefix .\src-angularclient test -- --watch=false
```

Press `Ctrl+C` in each application terminal to stop it. The SQL container is for local development; recreating it can remove its data.

## OSM authentication

The API can obtain an OSM client-credentials token on demand using the approved event and programme read scopes. It does not persist tokens or return them to the browser. The Scouts content currently still uses fixtures.

For production, add `OSM_CLIENT_ID` and `OSM_CLIENT_SECRET` as GitHub Actions **production environment secrets**, then deploy. The workflow copies them to Azure Web App application settings; restrict access to both GitHub secrets and the Azure settings. If neither secret is supplied, existing Azure settings are left unchanged; remove those settings directly in Azure to disable previously configured credentials. Supplying only one secret fails deployment. Never commit credentials.

OSM's client authentication method has not yet been confirmed. HTTP Basic is the default; if OSM confirms it requires credentials in the form body instead, set the GitHub Actions production environment variable `OSM_CLIENT_AUTHENTICATION` to `form` and redeploy. Set it to `basic` for HTTP Basic.

For local development, set `Osm__ClientId` and `Osm__ClientSecret` in the API process environment or .NET user secrets; optionally set `Osm__ClientAuthentication` to `basic` or `form`. Restart the API after changing settings.

An authenticated ProgramX administrator can send `POST /api/admin/osm/verify` to test the configuration. A `204` confirms token acquisition; failures return a generic error without credentials or tokens. This check calls OSM and may be rate limited. Confirm the client authentication method with OSM and validate against the live service before relying on it.