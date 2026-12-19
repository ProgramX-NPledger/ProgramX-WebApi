# User Stories

**ID:** `US-003`
**Category:** Security

## As an administrator I must be able to manage users, roles, and the service catalog

```gherkin
Given I am authenticated with a valid JWT containing the admin role
When I use the administration UI to provision a user, assign the admin or normal role, or manage service catalog metadata
Then the API allows the requested operation
And the assigned role determines the services the user may access
And catalog entries are stored in the database and include service name, friendly name, icon URL, and primary theme colour
And a user without the admin role cannot access the administration UI or API
```

Password recovery is out of scope for Phase 1.
