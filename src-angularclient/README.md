# ProgramX Angular client

Angular 21 single-page application styled with Tailwind CSS and daisyUI. The interface uses a 70px application rail, a profile/sign-out menu in the shell, and the approved ProgramX color palette.

## Run locally

```powershell
npm install
npm start
```

Open the URL printed by Angular CLI. The app starts on the authenticated home page using the local `alex.harrison` identity. Demo sign-in credentials for `alex.harrison` and `james.price` are `SecurePassword`.

## Routes

- `/` — home and service catalog
- `/signin` — account sign-in
- `/create-account` — local account creation
- `/administration` — account and service catalog administration

## Build

```powershell
npm run build
```

## API integration point

`src/app/core/api.ts` is the single client selection seam. The typed interface lives in `api-contract.ts`; scaffold-only fixtures and behavior are isolated in `mock-api.ts`. Replace the client wired by `api.ts` to connect the UI to the API.

In development, the fixed corner selector switches the mock API among Data, Loading, Empty, and Error states. The selection is persisted locally and is disabled in production builds. The header theme control persists light/dark mode.
