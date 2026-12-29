# Functional Requirements

**ID:** `FR-03.007`
**Category:** Data

## Addition of score

When adding a score, a user with the `scouting` role must go to a new page with prominent and easy-to-touch options.

The primary interface will be touch, perhaps on a mobile phone.

The following fields will be displayed:

|Field|Source|Field type|Description|Required?|
|---|---|---|---|---|
|Member|OSM|List of buttons, the second line of the button will be their Patrol|The member to which the score will be applied|Yes|
|Date|Use the current date|Date picker|Date-only value of the score, interpreted using the GMT calendar date|Yes|
|Reason|List of buttons, the second line of the button will be the score (red for -'ve, green for +'ve, including sign)|The score reason|Yes|
|Details|-|Memo field|Description of the score|No|
|Displayed|-|Checkbox (defaults to set)|Whether the score should be displayed publicly|

On confirmation:
* the Member ID, Patrol ID, and Patrol name are obtained from OSM; the Patrol ID and name are stored with the score
* the score attached to the fixed Reason catalogue entry is retrieved and stored with the score
* the score date is associated with the OSM term containing that date; if no term matches, it remains unassigned

The Member ID may be stored internally for attribution but must not be included in public responses. The Member name may be displayed transiently in the selection UI but must never be persisted.

There is no date-entry range restriction. Hidden scores are retained but excluded from all dashboard views, except for users with the `scouting` role.

On completion, the user is sent back to the Management screen with a toast display confirming addition of score.