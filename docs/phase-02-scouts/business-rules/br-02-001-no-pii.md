# Business Rules

**ID:** `BR-2.002` 
**Category:** Security

## Scouting application activation

The Scouts and Scout scores links are enabled together for a signed-in user with the Scouts or admin role, or after `app=scouting` is encountered in the current browser tab session, including for guests. Without either condition, neither link appears. OSM availability does not affect visibility.

The query parameter controls navigation visibility only; it is not authorization. `service=1stmarown-scouts` selects the Scouts dashboard but does not activate the links. See the [activation examples](../README.md#scouting-application-activation).


