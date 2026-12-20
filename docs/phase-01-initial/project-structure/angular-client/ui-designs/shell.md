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

