# User Stories

**ID:** `US-002` 
**Category:** Security

## As an authenticated API Consumer I must be able to access services

```gherkin
Given I am an API consumer
And I have authenticated
Then I should be able to access services which do not require authentication
And I should be able to access services which do require authentication
```

