# Authentication and Authorization

All communications to the UI and to the API must be over a secure network connection when in production. This will require configurability of endpoints across environments for the Angular client application.

## Authentication

Authentication is performed as an explicit step in the UI.

The natural position for a user is not to be authenticated.

Users authenticate with a username and password managed by .NET Identity. Accounts are provisioned by an administrator; public self-registration is not available. MFA is not implemented.

After successful authentication, the API issues a signed JWT bearer token. The client sends it in the `Authorization: Bearer` header when calling protected endpoints. The configurable JWT lifetime defines the remembered-session duration. On logout, the client discards the token; the API does not revoke it, so it remains valid until expiration.

## Authorisation

Use .NET authorization policies on protected endpoints. Administrators assign roles to users, and policies evaluate role and claim information from validated JWTs to determine access.

Validate tokens and claims and return consistent unauthorized and forbidden responses. Authentication endpoints needed to sign in are available without a JWT; any account or role administration exposed by the API must require an appropriate policy.
