# Main content area

## Dashboard display

Upcoming meetings and events are ordered by ascending date. Each rounded card shows its type, date, title, time, available badges and tags extracted from square brackets in its description. The title and "More details" link open the ProgramX detail page. Multi-day events show their inclusive duration when available. A helper banner appears when the required helper count exceeds the accepted count.

The card shows a dark-grey paperclip with "Downloadable files" when files are available and a home icon with "Participate at home" when the feature is enabled. Availability is checked independently; see the [dashboard design](dashboard.md).

## Detail display

The detail page reuses the dashboard card and displays the parent-facing description as sanitised Markdown. Links open in the current tab and images are not loaded. Bracketed text in links and code remains literal instead of becoming a tag. Events can also show the maximum attendees, an assigned kit list, and a "How to book" card with the confirmation deadline and change settings. Missing attendance or booking information is identified as unavailable.

An enabled meeting or event has a **Participate at Home** card in the main column. It shows the introduction as text and lists the selected at-home activities. Each link opens `/scouts/upcoming/{type}/{id}/at-home/{activityId}` in ProgramX, where the title, description, resources and instructions are displayed as text. The page reloads the upcoming detail and only displays an activity selected for at-home use; it does not link to Parent Portal. Unavailable at-home content is reported with a retry.

The side column shows an activity's files when available, with download errors and retry. A share card provides a copyable public link, a locally generated QR code and a WhatsApp share button. The public link includes `service=1stmarown-scouts`, which selects the dashboard but does not activate the Scouting navigation links. The WhatsApp link uses `https://apps.programx.co.uk` and includes `app=scouting` to activate those links in the recipient's session, as well as `service=1stmarown-scouts`. WhatsApp may display a generic site preview instead of activity-specific metadata.

## Additional proposals

The following dashboard presentation ideas are not implemented:

- Use the meeting or event's OSM background colour and show a parent-facing description truncated after five lines.
- Indicate when a location is available in Parent Portal without displaying the address.
- Show the kit-list name and highlight a confirmation deadline within five days.
- List downloadable attachments directly on the dashboard card.
- Provide direct WhatsApp and Parent Portal links for responding to a helper request.
