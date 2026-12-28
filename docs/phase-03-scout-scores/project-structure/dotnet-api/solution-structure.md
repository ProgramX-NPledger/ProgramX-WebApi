# Solution Structure

## Responsibilities
- OSM authentication currently resides in the API's `Osm` namespace. A separate `ProgramX.Platform.Osm` assembly may be considered if the integration grows.
- Keep score HTTP endpoints and authorization in the API layer, score calculation and import validation in the application/domain layers, and SQL/OSM implementations in infrastructure. Avoid putting persistence or OSM calls in controllers.



