# Data and Database Design

## Security

Do not commit database connection strings, passwords, JWT signing keys, or other credentials in `appsettings.json` or source control. Use .NET user secrets for local development and secure runtime configuration for deployed environments. In production, the API authenticates to Azure SQL using SQL username/password credentials; grant the database account only the permissions the API requires. GitHub Actions uses SQL username/password credentials stored as repository or environment secrets for migration operations, with only the permissions those operations require.

## Database technology

Use the existing SQL Server configuration.

## Integration

When creating tests, prefer the In-Memory DB Context to prove functionality.

