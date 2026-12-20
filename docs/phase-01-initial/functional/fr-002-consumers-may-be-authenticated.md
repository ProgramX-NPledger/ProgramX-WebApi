# Functional Requirements

**ID:** `FR-002` 
**Category:** Security

## Consumers may be authenticated

Consumers authenticate with a username and password managed by .NET Identity. In Phase 1, administrators provision, suspend, and reactivate user accounts, set each user's permanent initial password, and assign roles through protected administration API endpoints; no administrator UI is provided, and public self-registration is not available. Administrators communicate initial passwords out-of-band. Permanently deleting accounts is not supported in Phase 1, as specified by [BR-005](../business-rules/br-005-accounts-can-be-reactivated-but-not-permanently-deleted.md). An authorized operator creates the first administrator using a one-time CLI/console bootstrap operation. It is unavailable once an administrator exists, and no default credentials are provided.

All account passwords must follow [BR-003](../business-rules/br-003-passwords-must-meet-strength-requirements.md).

New accounts receive the `normal` role by default. An administrator must explicitly assign the `admin` role, as specified by [BR-004](../business-rules/br-004-new-accounts-default-to-normal-role.md).

After successful authentication, the API issues a JWT bearer token. Consumers present the token in the `Authorization: Bearer` header when calling protected endpoints. The token contains identity and role claims used by the API's .NET authorization policies to determine access.

The initial roles are `admin` and `normal`. Authorization policies map those roles and claims to permitted actions and services. The `admin` role can access all services, including account, role, and service catalog administration. The `normal` role can access Home and non-administrative services permitted by policy, but cannot administer accounts, roles, or the service catalog. A shared key is not used as the user authentication mechanism.

The JWT lifetime is configurable in minutes, with a default of 600 minutes (10 hours), and corresponds to the remembered-session duration. Logging out removes the token from the client, but does not revoke it; it remains valid until it expires.

Suspended users cannot authenticate to obtain new JWTs. Role changes and account suspensions do not revoke existing JWTs; existing tokens retain their original claims and access until they expire.

Email invitations and password recovery are out of scope for Phase 1.



