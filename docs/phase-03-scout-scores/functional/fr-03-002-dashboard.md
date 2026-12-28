# Functional Requirements

**ID:** `FR-03.002`
**Category:** Display

## Aggregated Patrol scores are displayed beneath the chart

Display one card per Patrol for the selected term, using only scores marked as displayed. Cards are displayed in two columns when the viewport permits.

Each card will contain:
* Heading: Patrol name
* Current cumulative score through today (in bold)
* Difference between the sum of displayed scores in that Patrol's latest scoring week and the preceding calendar week. Weeks run Monday through Sunday using GMT calendar dates:
  * A negative difference uses a red downward arrow followed by the signed difference
  * A positive difference uses a green upward arrow followed by the signed difference
  * No arrow is shown when the difference is zero
* Dates of the latest scoring week and the preceding week, and a list of displayed scores dated in the latest scoring week:
  * If a positive score, use "+(score) (reason)" in green text
  * If a negative score, use "-(score) (reason)" in red text

Beneath the Patrol cards, show one activity card with a table of displayed scores for the current Monday–Sunday in the current term, or the latest week containing displayed scores in another selected term. Use GMT calendar dates and restrict scores to the selected term. Show the week dates in a lighter colour after the heading, followed by date, Patrol, reason, and signed score in the table, newest first. Show an empty state when there are no scores; when another term has no displayed scores, there is no week range to show.

Public cards and score lists must not include Member IDs, member names, or the identity of the person who entered a score.

