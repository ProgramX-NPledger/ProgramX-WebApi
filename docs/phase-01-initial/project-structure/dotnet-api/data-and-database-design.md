# Data and Database Design

## Security

The connection string required for connecting to the database will be maintained in the `appsettings.json` file, as per best practice.

## Database technology

The database will use Microsoft SQL as its primary variant, though support must be available for the following products:

* LocalDB
* Azure SQL

## Integration

Entity Framework Core will be used, according to the version of .NET employed.

Migrations must be kept to a minimum.

When creating tests, prefer the In-Memory DB Context to prove functionality.

