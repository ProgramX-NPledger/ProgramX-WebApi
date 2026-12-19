# Functional Requirements

**ID:** `FR-002` 
**Category:** Security

## Consumers may be authenticated

Consumers authenticate with a username and password managed by .NET Identity. User accounts are provisioned by an administrator; public self-registration is not available.

After successful authentication, the API issues a JWT bearer token. Consumers present the token in the `Authorization: Bearer` header when calling protected endpoints. The token contains identity and role claims used by the API's .NET authorization policies to determine access.

Administrators assign roles to users. Authorization policies map those roles and claims to permitted actions and services. A shared key is not used as the user authentication mechanism.

The JWT lifetime is configurable and corresponds to the configured remembered-session duration. Logging out removes the token from the client, but does not revoke it; it remains valid until it expires.



