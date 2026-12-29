# Dashboard

The Dashboard displays a summary of all items the user may find interesting. This includes:

* Meetings
* Events
* Files
* Web site posts

An active message card spans the page above these columns, titled "From your Leaders and Trustees". It shows public messages newest first, with heading, safely rendered Markdown body, author and Isle of Man local posting time. A user with the `scouting` role also sees each message's local expiry date and time, when it has one, and can open **Edit messages** to add or soft-delete messages. Expired messages do not appear publicly but remain in the management grid.

Dashboard titles, dates, times, helper status, parent-facing descriptions and linked badges are retrieved across available current and future terms through the ProgramX API. Processed data is cached in SQL until invalidated; an administrator must flush the cache to pick up changes made directly in OSM. Multi-day events show their inclusive number of calendar days beneath the date box when an end date is available. Meeting and event cards display available badge images and coloured tags extracted from bracketed text in descriptions. Badge images load from the OSM CDN. Cards are ordered by ascending date. Their headings use the same bold, dark styling as detail headings and are underlined on hover; headings and the "More details" link open the detail page.

Below the tags, a dark-grey paperclip and "Downloadable files" indicate available activity files. A home icon and "Participate at home" appear alongside it when enabled. The dashboard checks file and at-home availability separately after loading activities. An unavailable check or unknown at-home status produces a warning with retry without hiding the activity list. See the [API design](../../dotnet-api/api-design.md#scouts-api) for the upstream requests and OAuth boundary.

Dashboard errors and partial-availability warnings appear together beneath the page content, with red text and an error icon. Existing retry controls remain available alongside the relevant messages.

The loading-state requirement is to show a labelled spinner for each pending ProgramX API request, stopping it on completion, failure, timeout or cancellation and showing the result, empty state or actionable error. Independent requests should have independent accessible loading states and respect reduced-motion preferences. Currently the activity list, recent posts and section files have separate loading states; the subsequent file-availability and at-home checks show warnings on failure but no separate loading spinner.

The rate-limit requirement is to show a message and respect `Retry-After` before allowing a retry, without retrying automatically. Currently the dashboard activity-list error displays the supplied value but does not disable its retry button. The meeting or event detail page blocks retries until a valid future `Retry-After` expires; other retry controls do not yet consistently enforce it.

The dashboard header links to Parent Portal. The footer explains that events are not member-specific and may not be bookable, and provides the requested personal-data caveat and Parent Portal links.

The Dashboard is horizontally formatted thusly:

| Size | Purpose | Reference |
|---|---|---|
| 70% | List of events and meetings | main.md |
| 20% | Feeds from other online sources | syndication.md |
| 10% | Files for download | files.md |

At viewport widths from 761px to 1100px, activities and recent posts use 70% and 30%, with files below. At 760px and below, all sections stack.

