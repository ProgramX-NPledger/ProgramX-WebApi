# Phase 3: Scout scores

**Scout scores** shows how Patrols are scoring in each term. Select **Scout scores** in the left-hand navigation. The dashboard is public; you do not need to sign in.

## Dashboard

Choose a **Term** from the list. The current term is selected when there is one. The page shows:

- A chart of each Patrol's running total by week.
- A card for each Patrol with its term total, the change between its latest scoring week and the week before, and that latest week's scores.
- A table of the latest week's activity across all Patrols.

Member names are not shown.

### Hidden scores

A score can be saved without being displayed. When a term has hidden scores, a yellow panel says how many weeks are not displayed and gives the dates of the most recent displayed week.

Users with the `scouting` role see all scores, including hidden ones. A green panel replaces the yellow one to say so, and shows what other users can see.

## Manage scores

The remaining features require the `scouting` role. This is different from the **Scouts** role that an administrator can grant on the Administration page; see [roles](../../phase-01-initial/documentation/README.md#roles).

Sign in and select **Manage scores** on the dashboard. The list shows 15 entries per page. You can sort by any column and filter by term, score, reason and **Entered by**. Select **Back to dashboard** to return.

### Add a score

1. Select **Add score**.
2. Set the score date. Today is selected initially.
3. Optionally enter details (up to 2,000 characters).
4. Clear **Display this score publicly** to hide the score.
5. Choose a Member and a reason, then select **Confirm score**.

The reason determines whether the score is +1 or −1. The score is credited to the Member's Patrol.

### Import scores from CSV

Select **Upload Scores** in score management.

The file must be no larger than 2 MB and have exactly these column headings: `Date`, `Member`, `Reason`, `Notes`.

- Enter dates as `dd/MM/yyyy`.
- Enter Member names as they appear in OSM (capital letters do not matter).

Select **Choose CSV file** to see a preview. Nothing is saved at this stage.

- Where a reason is not recognised, choose one from the list in the preview.
- Rows whose Member is not found in OSM are skipped.
- Other errors, such as an invalid date or a name shared by two Members, must be corrected in the file before you upload it again.

Select **Commit all rows** to import up to 1,000 rows. Imported scores are always displayed publicly.

### Update attendance

Select **Update Attendance**, choose a session date, and select **Preview attendance**. Review the proposed scores before selecting **Confirm scores**. Present Members receive +1; Members without a mark receive −1; Members marked No or Absent receive no score. Existing attendance scores for that date are skipped. The register must include a meeting on the selected date, and the preview must be repeated if attendance or existing scores change before confirmation. Scores created this way are displayed publicly.

### Delete scores

Select one or more entries (up to 100), select **Delete selected** and confirm. Deleted scores disappear from the dashboard and the list. They are kept for audit and cannot be restored here.

There is no way to edit a score, including whether it is displayed. Delete it and add it again.

## If something is unavailable

Terms and Members come from Online Scout Manager (OSM). If they cannot be loaded, an administrator may need to select **Connect OSM** on the Administration page.
