# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.

## Services

The API will provide services over and above the core services required. These services are details in the table. Core services do not require a separate API area endpoint.

| Service | Is core | Purpose | Authorisation requirements | API area endpoint | In this phase? |
|---|---|---|---|---|---|
| Authentication | Yes | Validates username/password credentials with .NET Identity, issues JWT bearer tokens, and provides account/role administration. | Sign-in is public; account and role administration requires the `admin` policy. | | Yes |
| Home | Yes | Provides the database-backed service catalog, ordered by administrator-configured display order, and an overview of services the consumer is authorised to use. | Catalog management requires the `admin` policy. Only authorised services are returned; no summary or metadata is shown for unauthorised services. | | Yes |
| Scouts | No | Interacts with Online Scout Manager to provide an unauthenticated link to the authenticated Parent Portal | Always authorised | `scouts` | No |

This is not an exhaustive list.
