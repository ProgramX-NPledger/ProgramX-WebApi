# Angular Client

The Angular client provides the public Patrol score dashboard and the role-restricted score-management interface. It uses the [.NET API](../dotnet-api/README.md); only the API communicates with OSM.

The dashboard supports OSM term selection, chart and Patrol-card views. Users with the `scouting` role can view the management ledger, add individual scores, preview and import CSV files, and soft-delete scores. Member names are shown only transiently in the authorized score-entry selector and are not persisted or exposed by public responses.

See the [dashboard design](ui-designs/dashboard.md) and the [score API design](../dotnet-api/api-design.md#scout-scores-api).