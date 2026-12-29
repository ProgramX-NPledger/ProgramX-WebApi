# ProgramX Angular client

Angular 21 single-page application styled with Tailwind CSS and daisyUI. The application rail contains Home and Scout scores, and shows Scouts, Scout requests and Admin according to the user's roles (Scouts can also be activated with `?app=scouting`); authentication is available from the profile menu.

## Run locally

```powershell
npm install
npm start
```

Open the URL printed by Angular CLI. When signed out, open the profile menu and select **Sign in**. When signed in, the menu offers **Sign out** instead. Accounts are provisioned by an administrator; no demo accounts are included.

The client uses the live API. See the [repository startup instructions](../README.md#starting) to start the API and create the first administrator.

## Routes

- `/` — home and service catalog; `/?service=1stmarown-scouts` shows the Scouts dashboard
- `/signin` — account sign-in
- `/administration` — account and service catalog administration (`admin` role)
- `/scouts/activities/:type/:id`, `/scouts/upcoming/:type/:id` — meeting and event details
- `/scouts/upcoming/:type/:id/at-home/:activityId` — participate-at-home activity
- `/scouts/messages` — leader and trustee message management (`scouting` role)
- `/scout-scores` — public score dashboard; score management for the `scouting` role
- `/scout-requests` — Scouts page visit reports (`scouting` role)

## Build

```powershell
npm run build
```

## API integration point

`src/app/core/api.ts` exposes the live client in `live-api.ts`; the typed interface lives in `api-contract.ts`. In development, the Angular proxy forwards `/api` requests to `http://localhost:5202`.

The header theme control persists light/dark mode.
