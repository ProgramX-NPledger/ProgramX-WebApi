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
- Migrations: no migration files or automatic startup migration. Integrate owns migrations; explicitly create NO seed data.

## Frontend
- Project: `src-angularclient`
- Build command: `npm run build`
- Dev command: `npm start`
- API seam: `src/app/core/api.ts`
- Live client implementation: replace/export in `src/app/core/mock-api.ts` or rewire `api.ts`; preserve the typed contract in `src/app/core/api-contract.ts`.
- Mock files: `src/app/core/mock-api.ts`
- Frontend environment: set API base URL at integration seam rather than rewriting call sites.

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
- Migration directory to create: `src-webapi/src/ProgramX.Data/Migrations`
- Connection environment variable: `ConnectionStrings__DefaultConnection`
- No seed data.

## Shared contracts
- Contract project: `src-webapi/src/ProgramX.Contract`
- DTOs and typed error envelope: `Dtos.cs`, `Constants.cs`
- Frontend integration consumes the equivalent REST response shapes in `src-angularclient/src/app/core/api-contract.ts`.

## Services
Essential: Azure SQL, Azure Storage, Azure Container Apps, GitHub Container Registry, GitHub Actions.
