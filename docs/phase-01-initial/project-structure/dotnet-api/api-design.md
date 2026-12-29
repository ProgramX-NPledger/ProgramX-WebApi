# API Design

## Responsibilities
- Design RESTful routes and resource models.
- Define request validation, response types, status codes, and error contracts.
- Document pagination, filtering, versioning, and endpoint behavior.

## Services

The API will provide services over and above the core services required. These services are details in the table. Core services do not require a separate API area endpoint.

| Service | Is core | Purpose | Authorisation requirements | API area endpoint | In this phase? |
|---|---|---|---|---|---|
| Authentication | Yes | Core API capability for sign-in, JWT issuance, and account/role administration; not a user-facing navigation service. | Sign-in is public; account provisioning, suspension/reactivation, and role administration require the `admin` policy. | | Yes |
| Home | Yes | The Phase 1 user-facing catalog entry; displays a welcome, the current user's username, email address, and assigned role, and the database-backed catalog of authorized services in administrator-configured order. | Catalog management requires the `admin` policy. Only authorised services are returned; no summary or metadata is shown for unauthorised services. | | Yes |
| Scouts | No | Provides an authorised, read-only view of selected Online Scout Manager (OSM) meetings, events and files, and links to Parent Portal. | Reading is public. Managing messages and scores, and viewing Scout requests, require the `scouting` role. | `/api/scouts` | Added in Phases 2 and 3 |

This is not an exhaustive list.
