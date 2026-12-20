# Functional Requirements

**ID:** `FR-001` 
**Category:** Security

## Consumers can be unauthenticated

It is possible for a consumer to not be authenticated.

Unauthenticated users will not be provided access to services or data requiring authentication.

An unauthenticated consumer may have a session-scoped application context as described in [FR-003](fr-003-available-services.md). This context does not authenticate the consumer or grant access to protected services.


