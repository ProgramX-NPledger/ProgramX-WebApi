# User Stories

**ID:** `US-02.001` 
**Category:** Security

## As an unauthenticated API Consumer I must be able to access services

```gherkin
Given I am an API consumer
And I have not authenticated
Then I should be able to access services which do not require authentication
And I must not be able to see or access services which I do not have authorisation for
```

