# User Stories

**ID:** `US-03.003`
**Category:** Data

## As an authenticated API Consumer I must be able to add Scores

```gherkin
Given I am an API consumer
And I have authenticated
And I have the `scouting` role
Then I should be able to add new Scores individually
And the score is associated with the Patrol and OSM term for its date
And the Member name is not persisted
```

```gherkin
Given I am an API consumer
And I have authenticated
And I have the `scouting` role
When I submit a CSV file for preview
Then I can see every row and its validation errors
And I can resolve unmatched or ambiguous reasons using the fixed catalogue
And I commit the import after every row is valid
Then all rows are saved together or none are saved
```


