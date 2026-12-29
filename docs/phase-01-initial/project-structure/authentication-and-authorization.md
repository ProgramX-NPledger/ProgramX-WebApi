# Authentication and Authorization

All communications to the UI and to the API must be over a secure network connection when in production. This will require configurability of endpoints across environments for the Angular client application.

## Authentication

Authentication is performed as an explicit step in the UI.

The natural position for a user is not to be authenticated.

Users authenticate with a username and password managed by .NET Identity. In Phase 1, administrators provision, suspend, and reactivate accounts, set users' permanent initial passwords, and assign roles through the Administration page, which uses protected administration API endpoints. Initial passwords are communicated out-of-band and public self-registration is not available. Permanently deleting accounts is not supported in Phase 1 per [BR-005](../business-rules/br-005-accounts-can-be-reactivated-but-not-permanently-deleted.md). All passwords, including the first administrator's, must meet [BR-003](../business-rules/br-003-passwords-must-meet-strength-requirements.md). An authorized operator creates the first administrator using the one-time CLI/console operation or the secret-protected bootstrap endpoint described in [build and delivery](build-and-delivery.md). Both are unavailable once an account exists, and no default credentials are provided. MFA, email invitations, and password recovery are out of scope.

After successful authentication, the API issues a signed JWT bearer token. The client sends it in the `Authorization: Bearer` header when calling protected endpoints. The configurable JWT lifetime defines the remembered-session duration, is measured in minutes, and defaults to 600 minutes (10 hours). On logout, the client discards the token; the API does not revoke it, so it remains valid until expiration.

Suspended users cannot authenticate to obtain new JWTs. Role changes and suspensions do not revoke existing JWTs; existing tokens retain their original claims and access until they expire.

## Authorisation

Use .NET authorization policies on protected endpoints. The initial roles are `admin` and `normal`; new accounts default to `normal`, and an administrator must explicitly assign `admin` as specified by [BR-004](../business-rules/br-004-new-accounts-default-to-normal-role.md). The `admin` role can access all services, including account, role, and service catalog administration. The `normal` role can access Home and non-administrative services permitted by policy, but cannot administer accounts, roles, or the service catalog. Policies evaluate role and claim information from validated JWTs to determine access.

Later phases add two roles: `scouts`, which controls navigation visibility, and `scouting`, which protects score management, message management and Scout requests. The API checks `scouting` membership against Identity on each request, so a change to it applies without a new sign-in. See [roles](../documentation/README.md#roles) for how they are assigned.

Validate tokens and claims and return consistent unauthorized and forbidden responses. Authentication endpoints needed to sign in are available without a JWT; account creation, suspension, role assignment, and service catalog administration require the `admin` policy, enforced by the API. Client-side visibility is not an authorization boundary.
