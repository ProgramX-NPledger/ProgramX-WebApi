# Functional Requirements

**ID:** `FR-03.001`
**Category:** Display

## The dashboard displays scores for a selected OSM term

Users may select from terms retrieved from OSM. Where available, the current term is selected by default.

The top of the page is a line chart for the selected term:

* **X-axis:** Every date in the selected term.
* **Series:** One line per Patrol, showing its cumulative score by date.
* **Y-axis:** Cumulative Patrol score.

A key will be displayed.

The chart title will be "Patrol scores in (term name)".

Only scores marked as displayed contribute to public dashboard data, including the chart, cards, and weekly score lists. Hidden scores must not be returned in public responses. The chart must retain every date on the selected term's X-axis even when no displayed scores exist for a date.

Each score is associated with the OSM term containing its score date. A date will not belong to more than one term. A score with no matching term is unassigned and is not included in a selected-term dashboard.

