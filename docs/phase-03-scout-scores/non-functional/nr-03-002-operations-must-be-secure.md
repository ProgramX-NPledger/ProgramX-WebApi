# Non-functional Requirements

**ID:** `NR-03.002`
**Category:** Security

## Operations must be secure

Production UI and API traffic must use HTTPS. Public score dashboard endpoints do not require authentication. Score management, Member lookup for score entry, and score mutation endpoints must validate JWT bearer tokens and enforce the `scouting` role. Existing account, role, and service catalog administration must continue to require the `admin` policy. Suspended users must not be able to obtain new JWTs, though already-issued JWTs remain valid until expiry. The API must authenticate to Azure SQL using SQL username/password credentials supplied through secure runtime configuration, not a managed identity. Do not log, commit, or bake credentials into container images. Member IDs and score-entry identities must not be exposed by public responses.

All account passwords must meet [BR-003](../../phase-01-initial/business-rules/br-003-passwords-must-meet-strength-requirements.md).

Authentication and session requirements are defined in [Authentication and Authorization](../../phase-01-initial/project-structure/authentication-and-authorization.md).


