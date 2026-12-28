# Functional Requirements

**ID:** `FR-03.003`
**Category:** Security

## Dashboard data is public and score management is role-restricted

All users, including unauthenticated users, may view the dashboard's public score data.

If the user has the `scouting` role, a button allows management of scores. This appears immediately beneath the chart, within an explanatory panel. All score-management operations require authentication and the `scouting` role.