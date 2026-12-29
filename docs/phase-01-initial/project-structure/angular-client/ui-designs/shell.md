# Shell

The shell is the main structure of the user interface and represents the top-level of the user-interface.

## Left-hand navigation rail

A **rail** runs down the left-hand edge of the viewport, below the header. It is 70 pixels wide (58 pixels on screens up to 760 pixels wide). Icons and labels are centre-aligned, and long labels wrap onto more than one line.

The links are defined in the Angular client, not by the service catalog API, in this order:

| Link | Theme | Shown to |
|---|---|---|
| Home | Default | Everyone |
| Scouts | Purple | See [Scouting application activation](../../../../phase-02-scouts/README.md#scouting-application-activation) |
| Scout scores | Green | Everyone |
| Scout requests | Orange | The `scouting` role |
| Admin | Default | The `admin` role |

The selected application's link appears as a highlighted tab in its theme colour.

## Header

The header contains the Program.X logo and name, the signed-in user's name and role, a light/dark theme button and the profile menu. The logo is aligned with the rail. The profile menu offers **Sign in** or **Sign out**; signing out does not ask for confirmation.

## Main content area

This area will be the remaining viewport area and will be occupied by the currently selected application. Its use is determined by that application. In Phase 1, Home displays a welcome, the current user's username, email address, and assigned role, and the authorized service catalog.

Guests can open Home without calling the authenticated home API. They see a welcome and a sign-in link, not the protected service catalog. If the home request receives a 401, Home returns to the guest view with a session-expired notice; other API failures remain visible as errors.

Home also shows a health check for guests and signed-in users, independently of the account and catalog. It displays the overall API health and database status, or an unavailable message if the health endpoint cannot be reached or returns an invalid response. A refresh button retries the check. The panel is not displayed on the Scouts dashboard.

The GitHub panel separates the latest main-branch workflow and its frontend and API build jobs from the identity of the frontend actually being viewed. The sections appear side by side when space permits and stack on narrower screens. The deployment workflow embeds the frontend commit, branch and run attempt; the successful frontend deployment job's completion time is retrieved from the public GitHub Actions API and shown in the viewer's local timezone. These details do not assert which API version is running. Local and older builds may have no deployment metadata, and GitHub API failures or rate limits are shown as unavailable. Refresh retries the requests.

Health and GitHub status indicators use text, colour and icons: green for success, red for failure, amber for pending, and grey for unknown or unavailable results.

