# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.

## Services

The API will provide services over and above the core services required. These services are details in the table. Core services do not require a separate API area endpoint.

| Service | Is core | Purpose | Authorisation requirements | API area endpoint | In this phase? |
|---|---|---|---|---|---|
| Authentication | Yes | Validates username/password credentials with .NET Identity and issues JWT bearer tokens. | Sign-in is public; account and role administration requires an appropriate policy. | | Yes |
| Home | Yes | Provides an overview of all authenticated services | If authorised for a service, fuller report; otherwise summary | | Yes |
| Scouts | No | Interacts with Online Scout Manager to provide an unauthenticated link to the authenticated Parent Portal | Always authorised | `scouts` | No |

This is not an exhaustive list.
