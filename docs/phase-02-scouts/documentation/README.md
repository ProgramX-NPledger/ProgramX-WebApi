# Phase 2: Scouts

The Scouts dashboard shows upcoming meetings and events, recent posts and available files. The information is not specific to an individual member; use **Parent Portal** for member-specific details, attendance and booking.

## Where information comes from

```mermaid
flowchart LR
    Browser["Web browser"] -->|"Views the dashboard"| ProgramX["Program.X platform"]
    subgraph OSM["Online Scout Manager (OSM)"]
        Programme["Programme, events and files"]
        Portal["Parent Portal"]
    end
    ProgramX -->|"Reads programme information and files"| Programme
    Browser -->|"Sign in for other OSM information"| Portal
```

Scouts programme and event information is maintained in OSM and read by Program.X. No routine management or administration of meetings, events, activities or files is required in Program.X. An administrator must connect OSM during setup and may need to reconnect it if authorization expires.

The dashboard's **Recent posts** are an exception: they come from external feeds, not OSM. A **Did you know** card above Files displays one randomly selected tip each time the dashboard loads.

Program.X caches public programme details and file lists in SQL until the cache is cleared. Changes made directly in OSM, including removals and new activities, do not appear automatically. An administrator can select **Flush OSM cache** in Administration to clear the cache; subsequent requests reload data from OSM. Reconnecting OSM also clears it. Downloads are fetched from OSM and checked against the current file manifest.

The Administration OSM card checks connectivity by requesting the configured section's terms from OSM and shows when the most recent item was cached. It also distinguishes scopes configured for the next connection from granted scopes reported by OSM. Granted scopes may be unavailable for older authorizations or if OSM does not report them. An empty cache is shown explicitly; use **Check status** to refresh these values.

## Privacy and Parent Portal

Scouts programme information published by Program.X is intended to contain no personally identifiable information (PII). Leader and trustee messages are an exception: their author names and content are public. Page-visit records are separate and may contain personal data, as described below. The section owner must ensure that the following contain no PII before publishing:

- All title fields, including meeting, event and activity titles.
- All description fields, including introductions, instructions and resources.
- Activities, including those selected for participation at home.

The section owner must also ensure that published files and other content are suitable for public access. Program.X does not automatically filter all published text or files for PII, so this depends on checking the source content in OSM. Cached content remains in SQL until flushed, and changes made directly in OSM remain invisible until then.

For other OSM information not published by Program.X, including member-specific details, attendance and booking, open **Parent Portal** and sign in.

## Page visits and privacy

The site reports page views, including in-app navigation, to the API for storage in SQL. Records include the signed-in username when available, the UTC recording time, a keyed fingerprint of the visitor's IP address when it can be verified, browser user agent, referrer origin, requested page, and the complete query string, and a flag showing whether the visitor followed a link from that page into Parent Portal (set by an additional report sent when the link is selected). Guest visits have no username. For the initial page load, the browser also reports the HTTP status and request/response timing when available; these are not applicable to in-app navigation.

IP fingerprints are pseudonymous, not anonymous. Query strings can contain personal information or credentials and are initially stored without redaction; avoid placing sensitive information in URLs. Limit SQL access to authorised operators and provide an appropriate privacy notice.

A daily cleanup runs while the API is running. After three days it removes the IP fingerprint and browser user agent, and reduces the query string to the `service`, `app`, `src` and `typ` parameters. Signed-in usernames remain until the record is deleted after 12 months, so those records remain identifiable after the three-day cleanup. If the API is stopped or SQL is unavailable, cleanup is delayed until it next succeeds.

### Scout requests

Users with the `scouting` role can open **Scout requests** to review visits to the Scouts and Scout scores pages for a selected term. It charts daily visits against Parent Portal visits, shows visits by the `src` and `typ` query string parameters, and lists each request with sorting, filtering and 20 rows per page. The list includes any recorded username, the referrer and, for the first three days, the browser user agent. IP fingerprints and full query strings are not shown. Usernames are recorded only for visits reported after this feature is deployed; earlier visits are not backfilled.

Page-view reporting depends on browser JavaScript and network access. Blocked requests, navigation away before reporting, failures before the application loads and rate limiting can prevent a visit from being recorded.

## Open Scouts

Select **Scouts** in the left-hand navigation when it is available. The link appears for signed-in administrators, users with the Scouts role, or when Scouting is activated for the current browser tab. The [Scout scores](../../phase-03-scout-scores/documentation/README.md) link is always shown.

To activate the Scouts link for a tab, open `/?app=scouting` on your Program.X site. To activate it and open the dashboard directly, use `/?app=scouting&service=1stmarown-scouts`. Activation is remembered in that tab through reloads and sign-in or sign-out. It controls navigation visibility and is not an authorization credential.

You can also open the dashboard directly at `/?service=1stmarown-scouts`; this selects the dashboard but does not itself activate the navigation link. Public activity information is accessible without signing in.

## Messages from leaders and trustees

Active messages appear above Activities and are public, including their author names. Anyone with the `scouting` role can select **Edit messages** to add messages or select and soft-delete them. The management list includes expired messages and shows 15 per page. Deletions require confirmation and retain audit records.

Enter a heading, body and author; the author defaults to your username. The body supports Markdown, including links, lists and emphasis. Images and raw HTML are not displayed. Expiration is optional and uses Isle of Man local time, including daylight saving; skipped or repeated clock-change times must be changed. Messages disappear at their expiration time. Only publish content and author names suitable for public access.

## Meetings and events

Each meeting or event detail page has a term roadmap showing the weeks in its term, wrapping to fit the screen. Arrows mark the activity's week and, when it falls within a displayed week, today. Dots mark weeks before the activity's week. Week labels start on Monday.

Upcoming activities are ordered by date. A card can show the date, time, linked badges and whether helpers are needed. A multi-day event shows its duration when available. Cards appear first; tags, event badges, file availability and at-home availability load independently, with placeholders while they are being checked. A missing meeting time is filled in when its details arrive.

Select the activity title or **More details** to open its details. Depending on the information available, the page can include a description, attendance limit, kit list and booking information. A **Downloadable files** indicator means files are available; **Participate at home** indicates at-home activities are enabled.

The **Adult helpers** card shows how many adults were requested and whether more helpers are needed. Contact Leaders through Parent Portal or WhatsApp to arrange to help. If OSM does not provide the helper information, the card says so.

For booking, attendance or the most accurate member-specific information, use **Parent Portal**. An event appearing here does not guarantee it is available for a particular member to book.

### Formatting descriptions and adding tags

Meeting and event descriptions support **Markdown**, a way to format ordinary text using simple symbols. Enter it in the parent-facing description in OSM; Program.X displays the resulting formatting on the activity detail page. For example, `**important**` makes **important** bold, `*note*` makes *note* italic, and `[Scouts website](https://www.scouts.org.uk/)` creates a link. See the [Markdown basic syntax guide](https://www.markdownguide.org/basic-syntax/) for more examples.

For example, enter:

```text
[Outdoors] [Bring a coat]

## What to bring

Please bring **warm clothes** and:

- A waterproof coat
- A water bottle

See the [Scouts website](https://www.scouts.org.uk/) for more information.
```

Program.X shows the heading, bold text, list and clickable link in the description. Links open in the current tab. Markdown images are not loaded, and raw HTML is not supported as formatting.

Text enclosed in square brackets, such as `[Outdoors]`, becomes a coloured tag on the dashboard and activity detail page instead of appearing in the description. You can add multiple tags, including tags containing spaces; the same tag is assigned a consistent colour. Brackets in Markdown links and code are not treated as tags. To display literal brackets in ordinary text, escape them with backslashes, for example `\[example\]`.

Save changes in OSM, then ask an administrator to select **Flush OSM cache**. The next request reloads the description. As with all published descriptions, do not include PII.

## Participate at home

When enabled for a meeting or event, its detail page includes **Participate at Home**, with an introduction and links to the selected activities. Select an activity to read its available description, resources and instructions. Use **Back to meeting or event** to return.

## Files and recent posts

- Select a file in the dashboard's **Files** section to download it. An activity's detail page can also list files specific to that meeting or event.
- **Recent posts** links to articles and videos from the available sources. Select a title to open its original page.
- The **Parent Portal** button opens Online Scout Manager in a new tab.

## Share an activity

On an activity detail page, use **Copy** to copy its link, scan the QR code with a phone, or select **Share on WhatsApp**. Anyone with the link can view the activity, and all three options activate Scouting navigation for the recipient. WhatsApp links use `https://apps.programx.co.uk` and may show a generic website preview rather than activity-specific details. Copied links and QR codes use the current site's address and include `src=share&typ=link`, so visits from them appear under that source in **Scout requests**; a local development address generally works only on that device.

## When information is unavailable

Errors for individual activity details appear in red on the affected card, with a reference ID and **Try again**. Give the reference ID to an administrator if the problem persists; it can help identify the corresponding API log entry. A network failure may occur before the request reaches the API, so no server log will always be available. Other dashboard errors appear at the bottom of the page. Available activities, posts and files remain visible when an independent check fails. If information is still unavailable, use Parent Portal.

See the [Home and administration guide](../../phase-01-initial/documentation/README.md) for signing in and connecting OSM.
