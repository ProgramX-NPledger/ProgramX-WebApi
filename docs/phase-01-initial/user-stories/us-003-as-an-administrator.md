# User Stories

**ID:** `US-003`
**Category:** Security

## As an administrator I must be able to manage user accounts and roles

```gherkin
Given I am authenticated with a valid JWT containing the admin role
When I use the administration UI to provision a user or assign the admin or normal role
Then the API allows the requested operation
And the assigned role determines the services the user may access
And a user without the admin role cannot access the administration UI or API
```

Password recovery is out of scope for Phase 1.
