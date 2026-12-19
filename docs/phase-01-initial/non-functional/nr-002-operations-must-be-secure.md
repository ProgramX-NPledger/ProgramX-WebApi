# Non-functional Requirements

**ID:** `NR-002` 
**Category:** Security

## Operations must be secure

Production UI and API traffic must use HTTPS. Protected API endpoints must validate JWT bearer tokens and enforce their .NET authorization policies; account, role, and service catalog administration must require the `admin` policy. Do not commit credentials or bake them into container images. Production API access to Azure SQL must use the Azure Container Apps managed identity.

Authentication and session requirements are defined in [Authentication and Authorization](../project-structure/authentication-and-authorization.md).


