# Dashboard

The Dashboard displays a summary of all items the user may find interesting. This includes:

* Meetings
* Events
* Files
* Web site posts

Dashboard titles, dates, times, helper status and linked meeting badges are retrieved on demand across available current and future terms through the ProgramX API and are not persisted or cached. Multi-day events show their inclusive number of calendar days beneath the date box when an end date is available. Meeting cards display available badge images beneath the time, in addition to example tags. Badge images load from the OSM CDN; badge data is not available for events. Cards are ordered by ascending date, use the supplied OSM background image temporarily, and show a placeholder detail link. Other details and files are not live. The API handles OAuth credentials and tokens as described in the [API design](../../dotnet-api/api-design.md#authentication).

Show a labelled loading spinner for each pending ProgramX API request, including meetings, events, details and files. Stop the relevant spinner when the request succeeds, fails, times out or is cancelled; show the result, an empty state, or an actionable error with retry. Independent requests have independent loading states. Expose loading status to assistive technology and respect reduced-motion preferences. For downloads handed to the browser, show loading until the browser takes over.

For a `429` response, stop the spinner and show a rate-limit message. Respect `Retry-After` when provided before allowing a retry; otherwise ask the user to try again later. Do not retry automatically.

The dashboard header links to Parent Portal. The footer explains that events are not member-specific and may not be bookable, and provides the requested personal-data caveat and Parent Portal links.

The Dashboard is horizontally formatted thusly:

| Size | Purpose | Reference |
|---|---|---|
| 70% | List of events and meetings | main.md |
| 20% | Feeds from other online sources | syndication.md |
| 10% | Files for download | files.md |

At viewport widths from 761px to 1100px, activities and recent posts use 70% and 30%, with files below. At 760px and below, all sections stack.

