# Functional Requirements

**ID:** `FR-03.001`
**Category:** Display

## The dashboard displays scores for a selected OSM term

Users may select from terms retrieved from OSM. Where available, the current term is selected by default.

The top of the page is a line chart for the selected term:

* **X-axis:** Every week in the selected term, beginning on Monday in GMT and including partial weeks at the start and end. Show a date label for every week, even when there are no displayed scores, and allow horizontal scrolling when needed.
* **Series:** One line per Patrol, showing its cumulative score by date.
* **Y-axis:** Cumulative Patrol score.

A key will be displayed.

The chart title will be "Patrol scores in (term name)".

Only scores marked as displayed contribute to public dashboard data, including the chart, cards, and weekly score lists. Individual hidden scores must not be returned in public responses. The chart retains the selected term's X-axis but plots only observed displayed score dates. A Patrol's line breaks when a Monday–Sunday week has no displayed scores for that Patrol, and no line extends before its first or after its last displayed score. An isolated observation is shown as a point.

When the selected term contains non-deleted scores marked not displayed, show a yellow panel below the graph with the number of distinct Monday–Sunday weeks containing those scores. The public response may disclose this aggregate count, but not the hidden dates, scores, Patrols, or identities. Show the most recent week containing displayed scores in lighter text, or state that no displayed scores have been recorded.

Signed-in users with the `scouting` role are the exception: the dashboard includes all non-deleted scores, whether displayed or not. In place of the yellow panel, a green panel says they are seeing all scores because of that role, and in lighter text that other users will not see the hidden scores, with the latest week those users can see. The API verifies the role before including hidden scores.

Each score is associated with the OSM term containing its score date. A date will not belong to more than one term. A score with no matching term is unassigned and is not included in a selected-term dashboard.

