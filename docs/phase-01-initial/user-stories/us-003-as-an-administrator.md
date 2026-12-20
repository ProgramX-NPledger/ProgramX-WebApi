# User Stories

**ID:** `US-003`
**Category:** Security

## As an administrator I must be able to manage users, roles, and the service catalog

```gherkin
Given I am authenticated with a valid JWT containing the admin role
When I use a protected administration API endpoint to provision, suspend, or reactivate a user, assign the admin or normal role, or manage service catalog metadata
Then the API allows the requested operation
And the assigned role determines the services the user may access
And the initial password follows BR-003, is communicated out-of-band, and is not included in logs
And a new account receives the normal role by default, with admin access granted only by explicit administrator action
And a suspended user cannot obtain a new JWT, but any existing JWT remains usable until expiry
And an account cannot be permanently deleted in Phase 1
And catalog entries are stored in the database and include service name, friendly name, icon URL, primary theme colour, and display order
And Home and the navigation rail display services in the configured order
And role changes are reflected in newly issued JWTs, while existing JWTs retain their role claims until they expire
And a user without the admin role cannot access administration API endpoints
```

Password recovery is out of scope for Phase 1.
