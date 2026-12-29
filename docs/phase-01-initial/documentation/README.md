# Phase 1: Home and administration

## Home

Home is available without signing in. Guests see a welcome and a **Sign in** link; signed-in users also see the applications available to their account. Use **Home** in the left-hand navigation to return to this page.

The theme button in the header switches between light and dark display.

## Sign in and sign out

1. Select **Sign in** on Home or in the profile menu.
2. Enter the username and password provided by your administrator, then select **Sign in**.
3. To sign out, open the profile menu in the header and select **Sign out**.

Contact your administrator if you need an account or cannot sign in. If your session expires, Home asks you to sign in again.

## Status panels

Home includes two independently refreshed panels:

- **Health check** shows whether the API can be reached and reports its overall and database health. **Unavailable** means the check could not be completed; it does not identify the cause. Select **Refresh** to retry.
- **GitHub status** shows the latest main-branch workflow and its frontend and API build results. It also shows the commit, branch and completion time for the frontend being viewed, when deployment information is available. The latest workflow may be different from the deployed frontend, and the panel does not identify the API version. Select the links to view the repository, commits or workflow runs.

Deployment times use your device's local time zone. Local or older builds may not have deployment details. GitHub information can be unavailable, including when GitHub's public API rate limit is reached.

Status text is accompanied by colour and an icon: green indicates success, red failure, amber a pending check, and grey an unknown or unavailable result.

## Administration

Administration is available to administrators. Sign in with an administrator account and select **Admin** in the navigation.

- Under **Accounts**, select **Provision account**, enter a username, email and temporary password, then select **Create account**. New accounts start with the normal role. Passwords must contain at least 12 characters, including an uppercase letter, a lowercase letter, a digit and a non-alphanumeric character.
- Use the account actions to change the normal or administrator role, grant or remove the separate Scouts and Scouting roles, and suspend or reactivate an account.
- Under **Services**, edit a service's name, display order or audience and select **Save** for that row. The displayed status is not editable on this page.
- Use **Connect OSM** to start Online Scout Manager authorization for the Scouts integration. The relevant OSM account and permissions must be available.
- Use **Flush OSM cache** after changing programme details or files in OSM, so that Program.X reloads them.

If administration data or an action fails, review the displayed message and retry where offered.

## Roles

| Role | What it allows | How it is assigned |
|---|---|---|
| `normal` | The default for new accounts. | Set on the Administration page. |
| `admin` | Administration. | Set on the Administration page. |
| `scouts` | Shows the Scouts link in the navigation. | **Grant Scouts** on the Administration page. |
| `scouting` | Manage scores and messages, see hidden scores and message expiry, and view Scout requests. | **Grant Scouting** on the Administration page. |

The first administrator account receives the `scouting` role automatically, as did accounts that were administrators when the role was introduced. Making another account an administrator, or granting it **Scouts**, does not give it `scouting`; use **Grant Scouting**. If you change your own roles, reload the page to update the navigation.

See the [Scouts user guide](../../phase-02-scouts/documentation/README.md) for dashboard access and activities.
