# User Stories

**ID:** `US-03.001`
**Category:** Security

## As an unauthenticated user I can view public Patrol score data

```gherkin
Given I have not authenticated
When I open the Scout scores dashboard
Then I can select an OSM term and view public score data aggregated by Patrol
And hidden or soft-deleted scores are not included
And no Member ID, Member name, or score-entry identity is exposed
```

