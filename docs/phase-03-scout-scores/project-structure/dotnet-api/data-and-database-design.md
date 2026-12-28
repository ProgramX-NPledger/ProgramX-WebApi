# Data and Database Design

## Security

Do not commit database connection strings, passwords, JWT signing keys, or other credentials in `appsettings.json` or source control. Use .NET user secrets for local development and secure runtime configuration for deployed environments. In production, the API authenticates to Azure SQL using SQL username/password credentials; grant the database account only the permissions the API requires. GitHub Actions uses SQL username/password credentials stored as repository or environment secrets for migration operations, with only the permissions those operations require.

## Database technology

Use the existing SQL Server configuration.

## Integration

When creating tests, prefer the In-Memory DB Context to prove functionality.

## Scout score ledger

Persist one ledger entry per score with the score date, OSM Member ID, Patrol ID, Patrol name snapshot, reason, signed score value, optional details, displayed flag, and term association when exactly one OSM term contains the score date. Member names are transient input data and must not be stored. The Member ID is internal-only and must not appear in public dashboard responses.

Store the date entered and the entering user's identity for the protected management view. Store soft-deletion metadata for audit purposes. Soft-deleted entries remain in the database but are excluded from dashboard and management queries. Hidden entries remain available in the protected management view but are excluded from every public score response.

Use a transaction for each CSV commit so the import is all-or-nothing. CSV preview and validation must not create ledger entries.

