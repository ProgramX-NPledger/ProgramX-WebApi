# Main content area

The current upcoming detail page uses the dashboard card, displays the parent-facing OSM description as text, shows an assigned event kit list in a separate card, and provides a copyable public link and locally generated QR code. Its WhatsApp button pre-fills the activity title, date, time and a public preview link. The preview link serves Open Graph metadata before opening the detail page; WhatsApp controls whether and when it displays the preview. The additional detail features described below remain proposed.

## Dashboard display

Contains a date sorted list of meetings and events, date decending (most recent at top).

A card appearance will be used, with appropriate styling for header and date/time. 

At the bottom right of each card will be a link saying "More details >", which displays the meeting or event in more detail. See the section "Detail display" for formatting guidance.

The background of the card will be the same background as that used in OSM to represent the meeting or event.

Cards will have rounded corners.

Each card will have the following information:
* The type. Meetings will have a white on green banner running along the top-edge of the card and say "Meeting". Events will have a white on blue and say "Event".
* Summary or Description text. Include up to five lines, appending an ellipsis if there is more text available.
* If Location is available, display "Location is available, log in to Parent Portal to find it" with a link to Parent Portal: `https://www.scouts.org.uk/news/`
* If there is a Kit list, include "Kit: " then the name of the kit list
* If there is a Confirmation deadline on the event, include "Confirmation deadline". If the date is in the next 5 days, make it red.
* If there are Attachments, include a list of them for download running along the bottom of the card (above any banners)
* If the Parents required > Parents that have signed up, include a banner "This meeting needs more helpers. Let us know if you can help on WhatsApp or by Parent Portal with a link to Parent Portal at https://www.onlinescoutmanager.co.uk/main.php". The banner will be white on orange and will appear at the bottom-edge of the card.
* If the meeting has "Programmes at Home" or "Events at Home" enabled, include a banner running along the bottom-edge of the card say "Participate at Home using Parent Portal" with a link to Parent Portal: `https://www.onlinescoutmanager.co.uk/main.php`

## Detail display

This is a different page and will contain the following information:

* The type. Meetings will have a white on green banner running along the top-edge of the card and say "Meeting". Events will have a white on blue and say "Event".
* Title
* From date, to date
* From time, to time
* Summary text
* If Location is available, display "Location is available, log in to Parent Portal to find it" with a link to Parent Portal: `https://www.scouts.org.uk/news/`
* If the Parents required > Parents that have signed up, include a banner "This meeting needs more helpers. Let us know if you can help on WhatsApp or by Parent Portal with a link to Parent Portal at https://www.onlinescoutmanager.co.uk/main.php". The banner will be white on orange and will appear at the bottom-edge of the card.
* If the meeting has "Programmes at Home" include a banner running along the bottom-edge of the card say "Participate at Home using Parent Portal" with a link to Parent Portal: `https://www.onlinescoutmanager.co.uk/main.php`
* A "perma-link" may be shared via WhatsApp and includes the `service=1stmarown-scouts` navigation parameter. That parameter does not activate the application links; include `app=scouting` when a shared URL should also activate them in the recipient's session.
* A QR Code is provided which is the same as the perma-link.

