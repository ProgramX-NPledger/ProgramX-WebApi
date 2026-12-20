# User Stories

**ID:** `US-02.002` 
**Category:** Security

## As an authenticated API Consumer I must be able to access services

```gherkin
Given I am an API consumer
And I have authenticated with my administrator-provisioned username and password
And I present the JWT bearer token issued by the API
Then I should be able to access services which do not require authentication
And I should be able to access services allowed by my assigned roles and the API's authorization policies
And Home should show a welcome, my username, email address, assigned role, and the services I am authorized to use
```

