# User Stories

**ID:** `US-03.004`
**Category:** Data

## As an authenticated API Consumer I must be able to delete Scores

```gherkin
Given I am an API consumer
And I have authenticated
And I have the `scouting` role
And I have selected at least one Score in the Management grid
When I activate Delete
Then the selected Scores are soft-deleted
And they no longer appear in dashboard or management results
And they remain retained for audit
```

