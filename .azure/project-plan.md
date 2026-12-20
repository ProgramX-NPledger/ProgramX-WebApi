# Project Plan

**Status**: Awaiting Integration
**Created**: 2026-12-20
**Mode**: AUGMENT

---

## 1. Project Overview

**Goal**: Implement and deliver the Phase 1 ProgramX platform: an Angular application and .NET Web API with account authentication, role-based administration, public service discovery, Azure SQL persistence, tests, and GitHub Actions deployment.

**App Type**: SPA + API

**API Login**: Yes

**Mode**: AUGMENT

**Deployment Plan**: No deployment plan found

---

## 2. Backend - ASP.NET Core

| Component | Technology |
|-----------|-----------|
| **Language** | C# |
| **Runtime** | .NET |
| **Framework** | ASP.NET Core |
| **Package Manager** | dotnet (NuGet) |
| **Test Runner** | NUnit |
| **Mocking Library** | Moq |
| **Test Command** | dotnet test |
| **Orchestration** | docker-compose |

The API will use controllers, application use cases, domain entities, repository interfaces, and Entity Framework Core infrastructure. The first administrator is created by a one-time authorized CLI/console bootstrap operation. Production SQL credentials come from secure runtime configuration; migrations run before API deployment and never automatically at API startup.

---

## 3. Frontend — Web App

| Component | Technology |
|-----------|-----------|
| **Language** | TypeScript |
| **Framework** | Angular |
| **Styling** | Tailwind CSS |
| **Component Library** | daisyUI |
| **Package Manager** | npm |
| **Test Runner** | Jest |
| **Mocking Library** | jest.mock |
| **Test Command** | npm test |

Angular will use Router, HttpClient, and application services. The shell provides the main canvas in the remaining viewport to the right of an approximately 70 px left rail. Rail entries are tabs for applications/services, with a heavily lightened theme-color background, a theme-color left border, and subtly rounded top-left and bottom-left corners. Selecting a tab navigates to and links that application/service state to the URL. Profile and sign-out remain shell context rather than replacing the application canvas.

---

## 4. Services Required

| Azure Service | Role in App | Environment Variable | Default Value (Local) | Classification |
|---------------|------------|---------------------|----------------------|----------------|
| Azure SQL | Identity, account, role, authorization, and service catalog persistence | `ConnectionStrings__DefaultConnection` | `Server=(localdb)\MSSQLLocalDB;Database=ProgramX;Trusted_Connection=True` | Essential |
| Azure Storage | Host Angular static website assets | `STATIC_SITE_STORAGE_ACCOUNT` | Azure Storage emulator/standard storage | Essential |
| Azure Container Apps | Host the published Alpine .NET API container | `API_BASE_URL` | `http://localhost:8080` | Essential |
| GitHub Container Registry | Store the Alpine .NET API container image | `REGISTRY_HOST` | `ghcr.io` | Essential |
| GitHub Actions | Build, test, migrate, and deploy all deliverables | `DEPLOYMENT_TARGET` | Local build and test | Essential |

---

## 5. Prerequisites

### Run

| Tool | Service(s) | Installed | Version |
|------|------------|-----------|---------|
| .NET SDK 10 | backend | ✅ | 10.0.101 |
| Node.js | frontend | ✅ | v24.12.0 |
| npm | frontend | ✅ | 11.6.2 |
| Angular CLI 21 | frontend | ✅ | 21.2.0 |
| Git | * | ✅ | 2.52.0.windows.1 |

### Debug

| Tool | Service(s) | Installed | Version |
|------|------------|-----------|---------|
| Docker | Azure SQL/API/container dependencies | ✅ | CLI and Engine 29.10.2; daemon ready |
| Docker Compose | Azure SQL/API/container dependencies | ✅ | v5.8.1 |
| Vivaldi (Chromium) | frontend | ✅ | 8.3.4191.59 |
| `ms-dotnettools.csdevkit` | backend | ✅ | 11.12.10 |
| `ms-dotnettools.csharp` | backend | ✅ | 11.10.7 |
| `angular.ng-template` | frontend | ✅ | 22.3.0 |

Double-check all ❓ tools and VS Code extensions before proceeding.

---

## 6. Design System & UI

**Component Library**: daisyUI with Tailwind CSS
**Icons**: Heroicons
**Style Direction**: A calm, data-dense operations interface with a compact 70 px left rail whose application/service tabs use a heavily lightened theme background, a theme-colored left border, and subtle TL/BL corner rounding. The rail surrounds no route-specific content: its selection changes the URL and opens the selected application in the main remaining-viewport canvas. Use clear hierarchy, restrained elevation, and unambiguous account and administration states.
**Typography**: Segoe UI Variable, Segoe UI, system-ui

### Color Palette

| Token | Hex | Usage |
|-------|-----|-------|
| `primary` | `#3557A6` | Primary actions, active rail items, and authorized service links |
| `accent`  | `#1F9D8A` | Supporting highlights, active sessions, and positive status accents |
| `surface` | `#F4F7FB` | Page and card backgrounds |
| `text`    | `#172033` | Headings and body text |
| `muted`   | `#667085` | Secondary text, timestamps, and metadata |
| `border`  | `#D8DEE9` | Dividers, inputs, and card borders |

### Pages

| Page | Route | Purpose | Layout |
|------|-------|---------|--------|
| Application Shell | `/` | Persistent navigation and profile context | `header, sidebar, main` |
| Home | `/` | Welcome, current identity, role, and authorized service catalog | `header, nav, sidebar, main, card-list, actions` |
| Sign In | `/signin` | Username/password authentication | `header, main, form, actions` |
| Protected Administration | `/administration` | Account, role, and service catalog administration | `header, sidebar, main, tabs, table, action-bar, modal` |

### Sample Content

```
Application Shell — profile:
| Field | Value |
| Username | alex.harrison |
| Role | normal |
| Context | NPL District |

Home — authorized services:
| Service | Status | Owner |
| Home | Available | ProgramX Platform |
| Scout Programme | Available | Local District |
| Training Record | Restricted | Volunteer Development |

Sign In — field: username · realistic default: alex.harrison
Sign In — field: password · masked password

Protected Administration — accounts:
| Username | Email | Role | Status |
| alex.harrison | alex.harrison@example.org | normal | Active |
| rebecca.owen | rebecca.owen@example.org | normal | Suspended |
| james.price | james.price@example.org | admin | Active |

Protected Administration — services:
| Service | Display Order | Audience | Status |
| Home | 1 | All users | Available |
| Scout Programme | 2 | Normal users | Available |
| Training Record | 3 | Administrators | Restricted |
```

---

## 7. Project Structure

```
ProgramX-WebApi/
├── .azure/
│   └── project-plan.md
├── .github/
│   └── workflows/
│       └── deploy-to-azure.yml
├── docs/
│   └── phase-01-initial/
├── src-angular/
│   ├── src/
│   │   ├── app/
│   │   │   ├── core/
│   │   │   ├── features/
│   │   │   └── shared/
│   │   └── environments/
│   ├── angular.json
│   └── package.json
├── src-webapi/
│   ├── ProgramX.sln
│   ├── src/
│   │   ├── ProgramX.Contract/
│   │   ├── ProgramX.Model/
│   │   ├── ProgramX.Domain/
│   │   ├── ProgramX.Data/
│   │   └── ProgramX.Api/
│   └── tests/
├── Dockerfile
└── compose.yaml
```

---

## 8. Route Definitions

| # | Method | Path | Description | Request Body | Response Body | Status Codes |
|---|--------|------|-------------|-------------|--------------|-------------|
| 1 | GET | `/api/health` | Health check | — | `{ status, services }` | 200, 503 |
| 2 | POST | `/api/auth/sign-in` | Sign in with username and password | `{ username, password }` | `{ accessToken, username, email, role }` | 200, 422 |
| 3 | POST | `/api/auth/sign-out` | Discard the current server session context | — | — | 204 |
| 4 | GET | `/api/home` | Get current identity and authorized service catalog | — | `{ username, email, role, services }` | 200, 401 |
| 5 | GET | `/api/admin/accounts` | List accounts | — | `{ accounts }` | 200, 401, 403 |
| 6 | POST | `/api/admin/accounts` | Provision an account | `{ username, email, password }` | `{ account }` | 201, 422, 409, 401, 403 |
| 7 | PATCH | `/api/admin/accounts/{id}/status` | Suspend or reactivate an account | `{ status }` | `{ account }` | 200, 404, 422, 401, 403 |
| 8 | PATCH | `/api/admin/accounts/{id}/role` | Assign a role | `{ role }` | `{ account }` | 200, 404, 422, 401, 403 |
| 9 | GET | `/api/admin/services` | List service catalog entries | — | `{ services }` | 200, 401, 403 |
| 10 | PUT | `/api/admin/services/{id}` | Update catalog metadata and display order | `{ name, displayOrder, audience }` | `{ service }` | 200, 404, 422, 401, 403 |

---

## 9. Next Steps

1. Run **azure-project-scaffold** to execute this plan
2. Run **azure-project-integrate** to wire the frontend to live data, smoke-test the backend, and create the migrations
3. Run **azure-debug-plan** → **azure-debug-generate** for Docker emulators and VS Code debugging
4. Run the **azure-deploy** agent when ready; it uses **azure-app-onboard** for architecture, cost estimation, IaC generation, provisioning, and health verification
