# Authentication and Authorization

All communications to the UI and to the API must be over a secure network connection when in production. This will require configurability of endpoints across environments for the Angular client application.

## Authentication

Authentication is performed as an explicit step in the UI.

The natural position for a user is not to be authenticated.

Users authenticate with a username and password managed by .NET Identity. In Phase 1, administrators provision accounts and assign roles through a protected administration API and UI; public self-registration is not available. The first administrator is created through a one-time secure bootstrap operation, unavailable once an administrator exists; no default credentials are provided. MFA and password recovery are out of scope.

After successful authentication, the API issues a signed JWT bearer token. The client sends it in the `Authorization: Bearer` header when calling protected endpoints. The configurable JWT lifetime defines the remembered-session duration, is measured in minutes, and defaults to 600 minutes (10 hours). On logout, the client discards the token; the API does not revoke it, so it remains valid until expiration.

## Authorisation

Use .NET authorization policies on protected endpoints. The initial roles are `admin` and `normal`. The `admin` role can access all services, including account, role, and service catalog administration. The `normal` role can access Home and non-administrative services permitted by policy, but cannot administer accounts, roles, or the service catalog. Policies evaluate role and claim information from validated JWTs to determine access.

Validate tokens and claims and return consistent unauthorized and forbidden responses. Authentication endpoints needed to sign in are available without a JWT; account creation and role assignment require the `admin` policy, enforced by the API even when the corresponding UI is hidden.
