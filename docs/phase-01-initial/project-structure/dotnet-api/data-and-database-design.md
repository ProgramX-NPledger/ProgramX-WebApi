# Data and Database Design

## Security

Do not commit database connection strings, passwords, JWT signing keys, or other credentials in `appsettings.json` or source control. Use .NET user secrets for local development and secure runtime configuration for deployed environments. In production, the API authenticates to Azure SQL using SQL username/password credentials; grant the database account only the permissions the API requires. GitHub Actions uses SQL username/password credentials stored as repository or environment secrets for migration operations, with only the permissions those operations require.

## Database technology

Use Microsoft SQL Server as the database provider:

* LocalDB for development, outside the API container.
* Azure SQL for production, outside the API container.

LocalDB is a Windows-only development option and is used when running the API natively on Windows. The API remains cross-platform and uses an Alpine-based Linux container for containerized development and hosting; when running in that container, configure a network-reachable SQL database outside the container.

Persist service catalog metadata (service name, friendly name, icon URL, primary theme colour, and display order) in the database. Admin-protected API endpoints manage these records under the `admin` authorization policy, and the Administration page uses them.

## Integration

Entity Framework Core will be used, according to the version of .NET employed.

Migrations must be kept to a minimum.

Run required Entity Framework Core migrations as a controlled GitHub Actions deployment step before deploying the new API image. Do not apply production migrations automatically when the API starts.

When creating tests, prefer the In-Memory DB Context to prove functionality.

