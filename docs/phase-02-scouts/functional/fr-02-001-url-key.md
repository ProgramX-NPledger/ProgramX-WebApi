# Functional Requirements

**ID:** `FR-2.0012` 
**Category:** Security

## Activation of the Scouting applications

Publicly approved Scouts content is available to guests and signed-in users. Show both Scouts and Scout scores (`scout-scores`) in the navigation when the signed-in user has the Scouts or admin role, or when `app=scouting` has appeared in the current browser tab session. Otherwise show neither link. Remember query activation across navigation, reloads and sign-in changes, independently of OSM availability.

The activation parameter is not an authorization credential. Selecting the Scouts dashboard with `service=1stmarown-scouts` does not activate the links. See the [activation examples](../README.md#scouting-application-activation).

