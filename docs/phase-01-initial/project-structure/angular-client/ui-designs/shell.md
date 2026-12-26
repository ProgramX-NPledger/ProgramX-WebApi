# Shell

The shell is the main structure of the user interface and represents the top-level of the user-interface.

## Left-hand navigation rail

There will be a **rail** occupying the entire height of the left-hand edge of the viewport. This will provide all links that are available for the user to use, based on their authentication/authorisation status. Its width will be no more than 70 pixels. All text and iconography will be centre-aligned.

In Phase 1, Home is the only user-facing service catalog entry. Authentication is provided through the API and is not shown as a navigation service.

This rail will be broken into 3 sections:

1. **Logo** - A 64x64 square which will be used to display a logo. This logo has not yet been designed.
2. **Applications** - A list of applications (known as "services") available to the user, ordered by the administrator-configured display order. Each will be represented by an icon, with brief (small) text underneath. A tabbed look and feel will be used, with the selected tab using the themed colour for the application. The order, link, contents, colour and icon will be determined by a call to the API.
3. **Profile** - Hugging the bottom of the rail, icons to allow the following features:
   - Logout - logging out of the application. This will ask the user to confirm logout. After confirming the user is logged out and the main home page re-shown.

If the user selects a service, its "tab" will be selected with its background set to a very pale version of the theme colour. The left hand border should be the theme colour. The top-left and bottom-left corners should be subtly rounded. The appearance should be of a selected tab in a notebook.

## Main content area

This area will be the remaining viewport area and will be occupied by the currently selected application. Its use is determined by that application. In Phase 1, Home displays a welcome, the current user's username, email address, and assigned role, and the authorized service catalog.

Guests can open Home without calling the authenticated home API. They see a welcome and a sign-in link, not the protected service catalog. If the home request receives a 401, Home returns to the guest view with a session-expired notice; other API failures remain visible as errors.

Home also shows a health check for guests and signed-in users, independently of the account and catalog. It displays the overall API health and database status, or an unavailable message if the health endpoint cannot be reached or returns an invalid response. A refresh button retries the check. The panel is not displayed on the Scouts dashboard.

The GitHub panel separates the latest main-branch workflow and its frontend and API build jobs from the identity of the frontend actually being viewed. The sections appear side by side when space permits and stack on narrower screens. The deployment workflow embeds the frontend commit, branch and run attempt; the successful frontend deployment job's completion time is retrieved from the public GitHub Actions API and shown in the viewer's local timezone. These details do not assert which API version is running. Local and older builds may have no deployment metadata, and GitHub API failures or rate limits are shown as unavailable. Refresh retries the requests.

Health and GitHub status indicators use text, colour and icons: green for success, red for failure, amber for pending, and grey for unknown or unavailable results.

