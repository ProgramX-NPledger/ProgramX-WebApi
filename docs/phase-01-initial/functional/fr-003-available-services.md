# Functional Requirements

**ID:** `FR-003` 
**Category:** Security

## Available services provided according to authorisation level

Consumers must be given a list of available services which includes the service-name, friendly name, icon URL and primary theme colour. 

The API uses .NET authorization policies to determine service access from the roles and claims in a valid JWT. Administrators assign roles to users, and policies map those roles to permitted services and actions.

If the consumer does not have authorisation to use the service, no service is returned. Protected endpoints must enforce the corresponding authorization policy as well as filtering the available-services list.



