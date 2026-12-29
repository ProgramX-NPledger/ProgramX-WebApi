# Functional Requirements

**ID:** `FR-003` 
**Category:** Security

## Available services provided according to authorisation level

Consumers must be given a list of available services which includes the service name, friendly name, icon URL, primary theme colour, and display order.

In Phase 1, Home is the only user-facing service catalog entry. Authentication is a core API capability, not a navigation service.

Service metadata, including display order, is stored in the database and managed through admin-protected API endpoints and the **Services** tab of the Administration page. All catalog management operations require the `admin` policy. Home displays services in the configured order; the navigation rail's links are fixed in the Angular client.

The Phase 1 Home page displays a welcome, the current user's username, email address, and assigned role, and the authorized service catalog.

Home is also accessible without authentication. A guest sees a welcome and sign-in link; the authenticated catalog is not requested or displayed until sign-in.

The API uses .NET authorization policies to determine service access from the roles and claims in a valid JWT. The initial roles are `admin` and `normal`: `admin` can access all services, including account, role, and service catalog administration; `normal` can access Home and non-administrative services allowed by policy, but not account, role, or catalog administration. Suspended users cannot obtain new JWTs; already-issued tokens remain valid until expiry.

Some services may require an application context to be enabled for navigation. When an incoming URL contains an `app` query parameter with the service/application ID, the API must validate that ID and add the corresponding application context to the consumer's session for the remainder of that session's configured JWT lifetime. An application-context claim is a candidate representation for both authenticated and unauthenticated sessions; for unauthenticated consumers, it must not imply an authenticated identity. The query parameter or claim does not grant authorization: a service is returned only when its application context is enabled and the consumer's authorization policy permits it.

If the consumer does not have authorisation to use the service, no service is returned. Home must omit unauthorized services entirely and must not include summaries or metadata for them. Protected endpoints must enforce the corresponding authorization policy as well as filtering the available-services list.



