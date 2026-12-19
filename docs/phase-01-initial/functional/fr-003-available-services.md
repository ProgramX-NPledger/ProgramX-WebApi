# Functional Requirements

**ID:** `FR-003` 
**Category:** Security

## Available services provided according to authorisation level

Consumers must be given a list of available services which includes the service-name, friendly name, icon URL and primary theme colour. 

Service metadata is stored in the database and managed through the administrator UI and API. All catalog management operations require the `admin` policy.

The API uses .NET authorization policies to determine service access from the roles and claims in a valid JWT. The initial roles are `admin` and `normal`: `admin` can access all services, including account, role, and service catalog administration; `normal` can access Home and non-administrative services allowed by policy, but not account, role, or catalog administration.

If the consumer does not have authorisation to use the service, no service is returned. Home must omit unauthorized services entirely and must not include summaries or metadata for them. Protected endpoints must enforce the corresponding authorization policy as well as filtering the available-services list.



