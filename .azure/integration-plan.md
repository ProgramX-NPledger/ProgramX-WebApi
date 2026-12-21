# Integration Plan

## Backend
- Project: `src-webapi/src/ProgramX.Api`
- Solution: `src-webapi/ProgramX.sln`
- Run command: `dotnet run --project src-webapi/src/ProgramX.Api/ProgramX.Api.csproj`
- Default port: launch profile / `8080` in container
- Build command: `dotnet build src-webapi/ProgramX.sln --configuration Release`
- Health endpoint: `GET /api/health`
- Development database provider: InMemory; production SQL: `ConnectionStrings__DefaultConnection`
- JWT environment variables: `Jwt__SigningKey`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__LifetimeMinutes`
- Migrations: EF Core migrations created and applied explicitly; no automatic startup migration; NO seed data.

## Frontend
- Project: `src-angularclient`
- Build command: `npm run build`
- Dev command: `npm start`
- API seam: `src/app/core/api.ts`
- Live client implementation: `src/app/core/live-api.ts`, wired through `src/app/core/api.ts`; preserve the typed contract in `src/app/core/api-contract.ts`.
- Mock files: `src/app/core/mock-api.ts` removed.
- Frontend environment: Angular development proxy `/api` targets `http://localhost:5202`.

## API routes
- `GET /api/health`
- `POST /api/auth/sign-in`
- `POST /api/auth/sign-out`
- `GET /api/home`
- `GET /api/admin/accounts`
- `POST /api/admin/accounts`
- `PATCH /api/admin/accounts/{id}/status`
- `PATCH /api/admin/accounts/{id}/role`
- `GET /api/admin/services`
- `PUT /api/admin/services/{id}`

## Database
- Type: Microsoft SQL Server / Azure SQL
- EF Core context: `src-webapi/src/ProgramX.Data/ProgramXDbContext.cs`
- Migration tool: `dotnet ef`
- Migration directory: `src-webapi/src/ProgramX.Data/Migrations`
- Connection environment variable: `ConnectionStrings__DefaultConnection`
- No seed data.

## Shared contracts
- Contract project: `src-webapi/src/ProgramX.Contract`
- DTOs and typed error envelope: `Dtos.cs`, `Constants.cs`
- Frontend integration consumes the equivalent REST response shapes in `src-angularclient/src/app/core/api-contract.ts`.

## Services
Essential: Azure SQL, Azure Storage, Azure Container Apps, GitHub Container Registry, GitHub Actions.

## Integration results

- **SQL Server schema:** Added EF Core migrations `20261220134342_InitialSchema` and `20261220140137_ConstrainRoleNames` under `src-webapi/src/ProgramX.Data/Migrations`; both applied successfully to the local SQL Server database. The schema includes Identity account/role tables and `ServiceCatalogEntries`, with unique indexes, foreign keys, and status/audience/order/role constraints. Verified two applied migrations and zero users, roles, user-role links, or services. No seed data was created.
- **Backend smoke test:** Release build passed. Every route registered and returned the expected success or clean unauthenticated/validation response:

  | Route | Response |
  |---|---:|
  | `GET /api/health` | 200 |
  | `POST /api/auth/sign-in` (unknown account) | 422 |
  | `POST /api/auth/sign-out` (unauthenticated) | 401 |
  | `GET /api/home` (unauthenticated) | 401 |
  | `GET /api/admin/accounts` | 401 |
  | `POST /api/admin/accounts` | 401 |
  | `PATCH /api/admin/accounts/{id}/status` | 401 |
  | `PATCH /api/admin/accounts/{id}/role` | 401 |
  | `GET /api/admin/services` | 401 |
  | `PUT /api/admin/services/{id}` | 401 |

- **Frontend wiring:** Replaced the mock client with a typed live REST client using `/api`, Bearer-token authentication, response validation, and DTO mapping. Removed the mock API/state switcher and unsupported anonymous account-creation page (the API only provides administrator-protected account provisioning).
- **End-to-end check:** Ran the API and Angular dev server concurrently against the migrated empty SQL schema. Headless Vivaldi rendered `/signin` with `API status: Connected`; the frontend proxy's `GET /api/health` returned `200` with `{"status":"healthy","services":{"database":"healthy"}}`. The sign-in page displays this live API status. Stopped the API, frontend, and local SQL Server after verification.
- **Verification:** `dotnet build src-webapi/ProgramX.sln --configuration Release` passed with 0 warnings/errors; `dotnet test src-webapi/ProgramX.sln --configuration Release` passed (7/7); `npm --prefix src-angularclient run build` passed; `npm --prefix src-angularclient test -- --watch=false` passed (1/1).

## Phase 2 Scouts integration

- **Backend:** Public `ScoutsController` routes delegate through `IScoutsOsmClient`; Development uses an approved-fixture provider because live OSM provider approval and credentials were not available. Preserve this seam for a confirmed live adapter without exposing credentials or upstream PII.
- **Routes added:** `GET /api/scouts/activities`, `GET /api/scouts/activities/{type}/{id}`, `GET /api/scouts/activities/{type}/{id}/attachments/{attachmentId}`, `GET /api/scouts/rss`.
- **Privacy/cache behavior:** Scouts responses use `Cache-Control: no-store`; unknown content is 404; invalid ranges and types are 400; error envelopes include a correlation ID.
- **Frontend:** Added the Scouts tab, available to accounts with the Scouts role or through persistent `?service=1stmarown-scouts` activation, dashboard, independent loading/error/empty states, RSS panel, activity detail, attachment download, and permalink copy behavior.
- **Live API seam:** `src/app/core/live-api.ts` implements the typed Scouts contract and remains the only REST boundary used by the dashboard.
- **Database:** Apply the `AllowScoutsRole` migration before granting the Scouts role. No OSM content or credentials are persisted; live credential storage requires confirmed OSM contract details.
- **Verification:** Release backend build passed with 0 warnings/errors; NUnit passed 10/10 including the new fixture, range, unknown-content, and attachment tests. Angular production build passed; Angular unit tests passed 4/4. Local API smoke checks passed for health, activity list, detail, RSS, attachment download (`200`, `application/pdf`, `no-store`), and unknown activity (`404`). No Azure deployment was performed.
