# Testing

## Responsibilities

All score functionality must be testable. Add focused unit and API tests for the requirements below; exercise integration with OSM and SQL where a safe test environment is available.

Test public versus `scouting`-role access, hidden/deleted score exclusion, selected-term calculations, Patrol aggregation, and the prohibition on exposing Member IDs, member names, or entered-by identity in public responses. Verify score-date attribution to one OSM term, the fixed reason/score mapping, and soft deletion.

Test CSV preview errors, skipping Members not found in OSM, blank/ambiguous Member rejection, ambiguous-reason mapping, repeated-row preservation, atomic persistence of remaining rows, and a failed commit that leaves no partial scores. Include date parsing, the 15-row management page limit, sorting, and filters.

Tests must be reliable, isolated, fast, and use synthetic Member and score data. No numeric coverage target is defined; test the requirements where practical.
