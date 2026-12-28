# Functional Requirements

**ID:** `FR-03.002`
**Category:** Display

## Aggregated Patrol scores are displayed beneath the chart

Display one card per Patrol for the selected term, using only scores marked as displayed. Cards are displayed in two columns when the viewport permits.

Each card will contain:
* Heading: Patrol name
* Current cumulative score through today (in bold)
* Difference between the sum of displayed scores in the current calendar week and the previous calendar week, when available. Weeks run Monday through Sunday using GMT calendar dates:
  * A negative difference uses a red downward arrow followed by the signed difference
  * A positive difference uses a green upward arrow followed by the signed difference
  * No arrow is shown when the difference is zero
* List of displayed scores dated in the current calendar week:
  * If a positive score, use "+(score) (reason)" in green text
  * If a negative score, use "-(score) (reason)" in red text

Public cards and score lists must not include Member IDs, member names, or the identity of the person who entered a score.

