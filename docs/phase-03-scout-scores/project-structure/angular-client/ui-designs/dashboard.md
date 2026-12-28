# Dashboard

The Dashboard is the public main display for scores.

There is a selection drop-down box for terms retrieved from OSM. The current term is selected by default when available. The drop-down includes the term name and its dates.

The chart plots cumulative displayed scores by date for each Patrol in the selected term. It retains the full term date range even when no displayed score exists on a date. Hidden and soft-deleted scores are excluded from every public view. See [FR-03.001: Display](../../../functional/fr-03-001-display.md).

Patrol cards show a colour marker matching the Patrol's chart line, the cumulative displayed score through today, the difference between displayed scores in each Patrol's latest scoring week and its preceding Monday–Sunday using GMT calendar dates, and the displayed scores dated in that latest week. See [FR-03.002: Dashboard](../../../functional/fr-03-002-dashboard.md).

A single activity card beneath the Patrol cards lists the selected term's displayed scores from the week before each Patrol's latest scoring week in a Date, Patrol, Reason and Score table. Patrol cards show their respective week ranges; the activity card shows an empty state when no scores match.

If the user has the `scouting` role, a button within an explanatory panel opens Score Management. All score-management operations require that role. Public dashboard responses do not expose Member IDs, member names, or score-entry identities. See [FR-03.003](../../../functional/fr-03-003-button-visible.md).

The dashboard displays explicit loading, empty, and actionable error states for score and term requests. Requests should have independent accessible loading states and respect reduced-motion preferences.
