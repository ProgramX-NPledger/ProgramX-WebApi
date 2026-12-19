# User Stories

**ID:** `US-004`
**Category:** Security

## As an operator I must be able to securely bootstrap the first administrator

```gherkin
Given no administrator account exists
When I run the one-time CLI/console bootstrap operation
Then the initial administrator account is created without using default credentials
And the bootstrap operation cannot create another administrator once an administrator exists
```
