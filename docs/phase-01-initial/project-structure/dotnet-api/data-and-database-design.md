# Data and Database Design

## Security

Do not commit database connection strings, passwords, JWT signing keys, or other credentials in `appsettings.json` or source control. Use .NET user secrets for local development and secure runtime configuration for deployed environments. Prefer managed identity for Azure SQL when configured; otherwise inject credentials through the hosting platform's secret mechanism.

## Database technology

Use Microsoft SQL Server as the database provider:

* LocalDB for development, outside the API container.
* Azure SQL for production, outside the API container.

LocalDB is a Windows-only development option and is used when running the API natively on Windows. The API remains cross-platform and uses an Alpine-based Linux container for containerized development and hosting; when running in that container, configure a network-reachable SQL database outside the container.

## Integration

Entity Framework Core will be used, according to the version of .NET employed.

Migrations must be kept to a minimum.

When creating tests, prefer the In-Memory DB Context to prove functionality.

