# Non-functional Requirements

**ID:** `NR-002` 
**Category:** Security

## Operations must be secure

Production UI and API traffic must use HTTPS. Protected API endpoints must validate JWT bearer tokens and enforce their .NET authorization policies; account, role, and service catalog administration must require the `admin` policy. Suspended users must not be able to obtain new JWTs, though already-issued JWTs remain valid until expiry. Do not log, commit, or bake credentials into container images. Production API access to Azure SQL must use the Azure Container Apps managed identity.

All account passwords must meet [BR-003](../business-rules/br-003-passwords-must-meet-strength-requirements.md).

Authentication and session requirements are defined in [Authentication and Authorization](../project-structure/authentication-and-authorization.md).


