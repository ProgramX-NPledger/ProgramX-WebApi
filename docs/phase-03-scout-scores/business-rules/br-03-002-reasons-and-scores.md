# Business Rules

**ID:** `BR-03.002`
**Category:** Data

## Score reasons and values

The reason catalogue is fixed for this phase and cannot be modified by users. Each catalogue entry has a score:

|Reason|Score|
|---|---|
|Attended session|+1|
|Did not attend (and no absence explained)|-1|
|Inspection infraction|-1|
|Won game|+1|
|Duty Patrol Leader|+1|
|Scouting Value: Respect|+1|
|Scouting Value: Respect|-1|
|Scouting Value: Co-operation|+1|
|Scouting Value: Co-operation|-1|
|Scouting Value: Belief|+1|
|Scouting Value: Belief|-1|
|Scouting Value: Care|+1|
|Scouting Value: Care|-1|
|Scouting Value: Integrity|+1|
|Scouting Value: Integrity|-1|

The two `Scouting Value: Respect` entries are distinct catalogue entries with different score values. Display each reason with its signed score so the choices are distinguishable. CSV reason text alone is ambiguous for these entries and requires manual mapping during preview.
