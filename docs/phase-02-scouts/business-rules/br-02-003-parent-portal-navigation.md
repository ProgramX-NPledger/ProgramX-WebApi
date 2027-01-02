# Business Rules

**ID:** `BR-2.003` 
**Category:** Reporting

## Parent Portal navigation is recorded

The business must be able to tell when a user navigates from the application into Parent Portal during a session. Each time a user follows a Parent Portal link, the existing page-visit record for that action is flagged as a Parent Portal navigation, alongside the page it was followed from and the time.

Parent Portal navigation reports use the same fields, including any authenticated username, and the same [page visits and privacy](../documentation/README.md#page-visits-and-privacy) retention. Failure to record must never prevent the user reaching Parent Portal.
