# Syndication

This is a list of recent blog posts from the following sites:

| Site name | URL | Short pill text | Pill colour |
|---|---|---|---|
| 1st Marown Scouts | https://1stmarown.manxscouts.org.uk/feed/ | 1st Marown Scouts | Purple |
| Manx Scouts | https://scouts.im/events | Manx Scouts | Red |
| The Scouts Association | https://www.scouts.org.uk/news | The Scouts Association | Green |

The API reads the 1st Marown RSS feed, extracts event dates from the Manx page's public JavaScript, and looks for structured article metadata on the Scouts Association news page. The Manx source depends on an unofficial page format and may need updating if that site changes. The Association page may reject server requests or lack supported structured metadata; unavailable sources are logged and shown as a warning.

Show up to 10 items in descending date order. Manx items use their event date; other items use publication dates.

Each item displays its source pill, title and date. The title links to the original post, or to the events page for Manx events.

Links open in a new tab.

