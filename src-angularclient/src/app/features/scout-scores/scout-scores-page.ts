import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideLightbulb } from '@lucide/angular';
import { api } from '../../core/api';
import type {
  CommitScoutScoreImportItem,
  ScoutScoreDashboard,
  ScoutAttendancePreview,
  ScoutScoreImportPreview,
  ScoutScoreManagementPage,
  ScoutScoreMember,
  ScoutScoreReason,
  ScoutScoreSortBy,
  ScoutScoreTerm
} from '../../core/api-contract';

type ScorePage = 'dashboard' | 'management' | 'add' | 'upload' | 'attendance';

const bestPatrolTips = [
  "Attend sessions to gain a point, or tell a Leader if a session can't be attended.",
  'Pass inspection: correct necker, smart shirt, badges in the right places.',
  'Help your Leaders and Troop-mates! (Setting up and packing away activities, etc.)',
  'Respect your Leaders and Troop-mates! (No bad behaviour, boisterous/aggressive behaviour, etc.)',
  'Be a Duty Patrol Leader.'
];

@Component({
  selector: 'app-scout-scores-page',
  imports: [FormsModule, LucideLightbulb],
  template: `
    <div class="page-content score-page">
      <header class="page-heading">
        <div>
          <p class="eyebrow eyebrow--plain">1st Marown Scouts</p>
          <h1>Scout scores</h1>
          <p>See how Patrols are doing and celebrate the effort behind every score.</p>
        </div>
      </header>

      @if (identityError()) {
        <p class="alert alert-warning" role="status">{{ identityError() }}</p>
      }

      @if (page() === 'dashboard') {
        <section class="score-panel" aria-labelledby="dashboard-heading">
          <div class="section-heading mt-0">
            <div>
              <h2 id="dashboard-heading">Patrol dashboard</h2>
              <p>Scores are grouped by Patrol for the selected OSM term.</p>
            </div>
            @if (terms().length > 0) {
              <label class="term-select">
                <span>Term</span>
                <select class="select select-bordered" name="dashboardTerm" [ngModel]="selectedTermId()" (ngModelChange)="selectTerm($event)">
                  @for (term of terms(); track term.id) {
                    <option [value]="term.id">{{ term.name }}{{ term.isCurrent ? ' · Current' : '' }}</option>
                  }
                </select>
              </label>
            }
          </div>

          @if (dashboardLoading()) {
            <div class="empty-state" role="status">Loading score dashboard…</div>
          } @else if (dashboardError()) {
            <div class="alert alert-error" role="alert">{{ dashboardError() }}</div>
            <button class="btn btn-outline btn-sm" type="button" (click)="loadDashboard()">Try again</button>
          } @else if (dashboard(); as data) {
            <div class="term-caption">
              <span>{{ data.termName }}</span>
              <span>{{ formatDate(data.startDate) }} – {{ formatDate(data.endDate) }}</span>
            </div>
            @if (chartAvailable(data)) {
              <div class="chart-shell">
                <svg class="score-chart" [attr.viewBox]="'0 0 ' + chartWidth(data) + ' 320'" [style.min-width.px]="chartWidth(data)" role="img" [attr.aria-label]="'Cumulative Patrol scores for ' + data.termName + ', with weeks beginning on Monday'">
                  <line x1="54" y1="20" x2="54" y2="276" class="chart-axis"></line>
                  <line x1="54" y1="276" [attr.x2]="chartWidth(data) - 22" y2="276" class="chart-axis"></line>
                  <line x1="54" y1="148" [attr.x2]="chartWidth(data) - 22" y2="148" class="chart-grid"></line>
                  <line x1="54" y1="20" [attr.x2]="chartWidth(data) - 22" y2="20" class="chart-grid"></line>
                  <text x="4" y="25" class="chart-label">{{ chartMaximum(data) }}</text>
                  <text x="4" y="153" class="chart-label">{{ chartMidpoint(data) }}</text>
                  <text x="24" y="281" class="chart-label">{{ chartMinimum(data) }}</text>
                  @for (tick of chartWeekTicks(data); track tick.date) {
                    <line [attr.x1]="tick.x" y1="276" [attr.x2]="tick.x" y2="282" class="chart-axis"></line>
                    <text [attr.x]="tick.x" y="304" text-anchor="middle" class="chart-label chart-week-label">{{ formatDate(tick.date) }}</text>
                  }
                  @for (series of data.series; track series.patrolId; let index = $index) {
                    <path [attr.d]="chartPath(series, data)" fill="none" [attr.stroke]="chartColor(index)" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"></path>
                    @for (point of chartPoints(series, data); track point.date) {
                      <circle [attr.cx]="point.x" [attr.cy]="point.y" r="3" [attr.fill]="chartColor(index)"></circle>
                    }
                  }
                </svg>
              </div>
              @if (data.series.length > 0) {
                <div class="chart-legend" aria-label="Patrol chart legend">
                  @for (series of data.series; track series.patrolId; let index = $index) {
                    <span><i [style.backgroundColor]="chartColor(index)"></i>{{ series.patrolName }}</span>
                  }
                </div>
              } @else {
                <div class="empty-state">No displayed scores have been recorded for this term yet.</div>
              }
            } @else {
              <p class="alert alert-warning" role="status">Chart data is unavailable. The API must be updated.</p>
            }
            @if (data.undisplayedWeeks; as undisplayed) {
              @if (undisplayed.count > 0 && data.includesUndisplayed) {
                <div class="alert alert-success undisplayed-warning all-scores-notice" role="status">
                  <p>You're seeing all Scores because you're logged in with the <code>scouting</code> role.</p>
                  <p class="undisplayed-warning-detail">
                    Other users will not see these Scores,
                    @if (undisplayed.mostRecentDisplayedWeekStart && undisplayed.mostRecentDisplayedWeekEnd) {
                      and only see until {{ formatDate(undisplayed.mostRecentDisplayedWeekStart) }} – {{ formatDate(undisplayed.mostRecentDisplayedWeekEnd) }}.
                    } @else {
                      and see no scores for this term.
                    }
                  </p>
                </div>
              } @else if (undisplayed.count > 0) {
                <div class="alert alert-warning undisplayed-warning" role="status">
                  <p>There {{ undisplayed.count === 1 ? 'is 1 week' : 'are ' + undisplayed.count + ' weeks' }} of scores not displayed.</p>
                  @if (undisplayed.mostRecentDisplayedWeekStart; as startDate) {
                    @if (undisplayed.mostRecentDisplayedWeekEnd; as endDate) {
                      <p class="undisplayed-warning-detail">The most recent week's displayed scores are from {{ formatDate(startDate) }} – {{ formatDate(endDate) }}.</p>
                    }
                  } @else {
                    <p class="undisplayed-warning-detail">No displayed scores have been recorded in this term.</p>
                  }
                </div>
              }
            } @else {
              <p class="muted" role="status">Undisplayed score information is unavailable. The API must be updated.</p>
            }
          } @else {
            <div class="empty-state">There are no OSM terms available.</div>
          }
        </section>

        <section class="score-panel best-patrol-tip" aria-labelledby="best-patrol-tip-heading">
          <h2 id="best-patrol-tip-heading"><svg lucideLightbulb [size]="18" aria-hidden="true"></svg> Ways to help win Best Patrol</h2>
          <p>{{ bestPatrolTip }}</p>
        </section>

        @if (isManager()) {
          <section class="manager-invite section-heading mt-0" aria-label="Score management">
            <div>
              <h2>Manage score entries</h2>
              <p>Add individual scores, review the ledger, or preview a CSV import.</p>
            </div>
            <button class="btn btn-primary" type="button" (click)="openManagement()">Manage scores</button>
          </section>
        }

        @if (dashboard(); as data) {
          <section class="patrol-grid" aria-label="Patrol score summaries">
            @for (patrol of data.patrols; track patrol.patrolId) {
              <article class="patrol-card">
                <div class="patrol-card-heading section-heading mt-0">
                  <div class="patrol-title">
                    @if (patrolColor(patrol.patrolId, data); as color) {
                      <span class="patrol-color" [style.backgroundColor]="color" aria-hidden="true"></span>
                    } @else {
                      <span class="muted" role="status">Chart colour unavailable</span>
                    }
                    <h2>{{ patrol.patrolName }}</h2>
                  </div>
                  <strong class="patrol-total" [class.negative]="patrol.currentTotal < 0">{{ signed(patrol.currentTotal) }}</strong>
                </div>
                <p class="total-caption">Current term total</p>
                @let difference = patrol.latestScoringWeek?.difference ?? patrol.weeklyDifference;
                <div class="weekly-summary">
                  <span>{{ patrol.latestScoringWeek ? 'Latest scoring week vs previous week' : 'This week vs previous week' }}</span>
                  @if (difference === null) {
                    <strong class="muted">No score data</strong>
                  } @else {
                    <strong [class.positive]="difference > 0" [class.negative]="difference < 0">
                      {{ signed(difference) }}
                    </strong>
                  }
                </div>
                @if (patrol.latestScoringWeek; as week) {
                  <p class="muted week-range">
                    Latest: {{ formatDate(week.startDate) }} – {{ formatDate(week.endDate) }}<br>
                    Previous: {{ formatDate(week.previousStartDate) }} – {{ formatDate(week.previousEndDate) }}
                  </p>
                }
                <h3>{{ patrol.latestScoringWeek ? 'Latest scoring week' : 'This week' }}</h3>
                @let weekScores = patrol.latestScoringWeek?.scores ?? patrol.currentWeekScores;
                @if (weekScores.length > 0) {
                  <ul class="week-list">
                    @for (item of weekScores; track $index) {
                      <li>
                        <time [attr.datetime]="item.date">{{ formatDate(item.date) }}</time>
                        <span>{{ item.reason }}</span>
                        <strong [class.positive]="item.score > 0" [class.negative]="item.score < 0">{{ signed(item.score) }}</strong>
                      </li>
                    }
                  </ul>
                } @else {
                  <p class="muted">No scores recorded this week.</p>
                }
              </article>
            }
          </section>
          @if (data.patrols.length === 0) {
            <div class="empty-state">No Patrols have displayed scores in this term.</div>
          }
          @let activityWeek = data.activityWeek;
          <section class="score-panel activity-week-panel" aria-labelledby="activity-week-heading">
            <div class="section-heading mt-0">
              <div>
                <h2 id="activity-week-heading">
                  {{ activityWeek?.isCurrentWeek ? "This week's activity" : activityWeek ? "Latest week's activity" : 'Weekly activity' }}
                  @if (activityWeek?.startDate; as startDate) {
                    @if (activityWeek?.endDate; as endDate) {
                      <span class="activity-week-dates"> · {{ formatDate(startDate) }} – {{ formatDate(endDate) }}</span>
                    }
                  }
                </h2>
                <p>{{ data.termName }}</p>
              </div>
            </div>
            @if (activityWeek === null) {
              <p class="alert alert-warning" role="status">Weekly activity is unavailable. The API must be updated.</p>
            } @else if (activityWeek.scores.length > 0) {
              <div class="table-scroll">
                <table class="score-table" aria-label="Weekly Patrol activity">
                  <thead><tr><th scope="col">Date</th><th scope="col">Patrol</th><th scope="col">Reason</th><th scope="col">Score</th></tr></thead>
                  <tbody>
                    @for (activity of activityWeek.scores; track $index) {
                      <tr>
                        <td><time [attr.datetime]="activity.date">{{ formatDate(activity.date) }}</time></td>
                        <td>{{ activity.patrolName }}</td>
                        <td>{{ activity.reason }}</td>
                        <td><strong [class.positive]="activity.score > 0" [class.negative]="activity.score < 0">{{ signed(activity.score) }}</strong></td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <div class="empty-state">No displayed scores were recorded in this activity week.</div>
            }
          </section>
        }
      }

      @if (page() === 'management' || page() === 'upload') {
        <section class="score-panel" aria-labelledby="management-heading">
          <div class="section-heading mt-0">
            @if (page() === 'management') {
            <div>
              <p class="eyebrow">Scouting role</p>
              <h2 id="management-heading">Score management</h2>
              <p>Review active entries, import a CSV, or add a score.</p>
            </div>
            <div class="heading-actions">
              <button class="btn btn-outline" type="button" (click)="showDashboard()">Back to dashboard</button>
              <button class="btn btn-primary" type="button" (click)="openAddScore()">Add score</button>
              <button class="btn btn-outline" type="button" (click)="page.set('upload')">Upload Scores</button>
              <button class="btn btn-outline" type="button" (click)="openAttendance()">Update Attendance</button>
            </div>
            } @else {
              <div><h2 id="management-heading">Upload Scores</h2></div>
              <button class="btn btn-outline" type="button" [disabled]="importing()" (click)="showManagement()">Back to management</button>
            }
          </div>

          @if (page() === 'upload') {
          <section class="import-panel" aria-labelledby="import-heading">
            <div>
              <h3 id="import-heading">Import scores from CSV</h3>
              <p>Upload a CSV with Date, Member, Reason, and Notes columns. Preview validates every row before commit.</p>
            </div>
            <label class="file-picker">
              <span>Choose CSV file</span>
              <input type="file" accept=".csv,text/csv" (change)="selectCsv($event)">
            </label>
            @if (importError()) {
              <p class="form-error" role="alert">{{ importError() }}</p>
            }
            @if (importPreview(); as preview) {
              <div class="preview-wrap">
                <h4>Import preview · {{ preview.rows.length }} rows</h4>
                <div class="table-scroll">
                  <table class="score-table preview-table">
                    <thead><tr><th>Row</th><th>Date</th><th>Member</th><th>Reason mapping</th><th>Notes</th><th>Patrol</th><th>Validation</th></tr></thead>
                    <tbody>
                      @for (row of preview.rows; track row.rowNumber) {
                        <tr>
                          <td>{{ row.rowNumber }}</td>
                          <td>{{ row.scoreDate ? formatDate(row.scoreDate) : '—' }}</td>
                          <td>{{ row.member || '—' }}</td>
                          <td>
                            @if (row.memberNotFound) {
                              <span>{{ row.reason || '—' }}</span>
                            } @else if (row.candidateReasons.length > 1 || !row.reasonId) {
                              <select class="select select-bordered select-sm" [name]="'reason-' + row.rowNumber"
                                [ngModel]="row.reasonId ?? ''" (ngModelChange)="mapImportReason(row.rowNumber, $event)">
                                <option value="">Choose reason</option>
                                @for (reason of row.candidateReasons; track reason.id) {
                                  <option [value]="reason.id">{{ reason.name }} ({{ signed(reason.score) }})</option>
                                }
                              </select>
                            } @else {
                              <span>{{ row.reason }} ({{ signed(row.score ?? 0) }})</span>
                            }
                          </td>
                          <td class="import-notes">{{ row.details || '—' }}</td>
                          <td>{{ row.patrolName ?? '—' }}</td>
                          <td>
                            @if (row.memberNotFound) {
                              <strong>Skipped: Member not found in OSM.</strong>
                            }
                            @if (row.errors.length > 0) {
                              <ul class="row-errors">@for (error of row.errors; track error) { <li>{{ error }}</li> }</ul>
                            } @else {
                              <span class="valid-label">Ready</span>
                            }
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
                <div class="preview-actions">
                  <p class="muted">Rows with Members not found in OSM will be skipped. Correct missing names or ambiguous Members in the CSV and upload it again.</p>
                  <button class="btn btn-primary" type="button" [disabled]="!canCommitImport() || importing()" (click)="commitImport()">
                    {{ importing() ? 'Importing…' : 'Commit all rows' }}
                  </button>
                </div>
              </div>
            }
          </section>
          }

          @if (page() === 'management') {
          @if (managementError()) {
            <div class="alert alert-error" role="alert">{{ managementError() }}</div>
          }
          @if (managementSuccess()) {
            <div class="alert alert-success" role="status">{{ managementSuccess() }}</div>
          }

          <div class="filter-grid" aria-label="Filter scores">
            <label><span>Term</span>
              <select class="select select-bordered" name="filterTerm" [(ngModel)]="filterTermId" (ngModelChange)="applyFilters()">
                <option value="">All terms</option>
                @for (term of terms(); track term.id) { <option [value]="term.id">{{ term.name }}</option> }
              </select>
            </label>
            <label><span>Score</span>
              <select class="select select-bordered" name="filterScore" [(ngModel)]="filterScore" (ngModelChange)="applyFilters()">
                <option value="">All scores</option><option value="1">+1</option><option value="-1">−1</option>
              </select>
            </label>
            <label><span>Reason</span>
              <select class="select select-bordered" name="filterReason" [(ngModel)]="filterReasonId" (ngModelChange)="applyFilters()">
                <option value="">All reasons</option>
                @for (reason of reasons(); track reason.id) { <option [value]="reason.id">{{ reason.name }} ({{ signed(reason.score) }})</option> }
              </select>
            </label>
            <label><span>Entered by</span>
              <input class="input input-bordered" name="filterEnteredBy" [(ngModel)]="filterEnteredBy" (ngModelChange)="applyFilters()" placeholder="Username">
            </label>
          </div>

          <div class="table-toolbar">
            <p>{{ management()?.totalCount ?? 0 }} active score entries</p>
            <div class="table-actions">
              @if (isManager()) {
              <button class="btn btn-outline btn-sm" type="button" [disabled]="selectedIds().length === 0 || deleting() || togglingDisplayed() || managementLoading()" (click)="toggleDisplayed()">
                {{ togglingDisplayed() ? 'Updating…' : 'Toggle displayed' }}
              </button>
              }
              <button class="btn btn-error btn-sm" type="button" [disabled]="selectedIds().length === 0 || deleting() || togglingDisplayed() || managementLoading()" (click)="deleteSelected()">
                {{ deleting() ? 'Deleting…' : 'Delete selected (' + selectedIds().length + ')' }}
              </button>
            </div>
          </div>
          @if (managementLoading()) {
            <div class="empty-state" role="status">Loading score entries…</div>
          } @else if (management()?.items?.length) {
            <div class="table-scroll">
              <table class="score-table">
                <thead>
                  <tr>
                    <th><input type="checkbox" aria-label="Select all scores on this page" [checked]="allPageSelected()" [disabled]="deleting() || togglingDisplayed()" (change)="togglePageSelection($event)"></th>
                    <th><button type="button" (click)="sort('enteredAt')">Date entered{{ sortMarker('enteredAt') }}</button></th>
                    <th><button type="button" (click)="sort('scoreDate')">Date of score{{ sortMarker('scoreDate') }}</button></th>
                    <th><button type="button" (click)="sort('score')">Score{{ sortMarker('score') }}</button></th>
                    <th><button type="button" (click)="sort('reason')">Reason{{ sortMarker('reason') }}</button></th>
                    <th><button type="button" (click)="sort('displayed')">Displayed{{ sortMarker('displayed') }}</button></th>
                    <th><button type="button" (click)="sort('enteredBy')">Entered by{{ sortMarker('enteredBy') }}</button></th>
                    <th><button type="button" (click)="sort('term')">Term{{ sortMarker('term') }}</button></th>
                  </tr>
                </thead>
                <tbody>
                  @for (item of management()!.items; track item.id) {
                    <tr>
                      <td><input type="checkbox" [attr.aria-label]="'Select score from ' + formatDate(item.scoreDate)" [checked]="selectedIds().includes(item.id)" [disabled]="deleting() || togglingDisplayed()" (change)="toggleSelection(item.id, $event)"></td>
                      <td>{{ formatDateTime(item.enteredAt) }}</td>
                      <td>{{ formatDate(item.scoreDate) }}</td>
                      <td><strong [class.positive]="item.score > 0" [class.negative]="item.score < 0">{{ signed(item.score) }}</strong></td>
                      <td>{{ item.reason }}</td>
                      <td>{{ item.displayed ? 'Yes' : 'No · hidden' }}</td>
                      <td>{{ item.enteredBy || '—' }}</td>
                      <td>{{ item.termName ?? 'Unassigned' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <nav class="paginator" aria-label="Score entries pages">
              <span>Page {{ management()!.page }} of {{ pageCount() }}</span>
              <div>
                <button class="btn btn-outline btn-sm" type="button" [disabled]="management()!.page <= 1" (click)="changePage(management()!.page - 1)">Previous</button>
                <button class="btn btn-outline btn-sm" type="button" [disabled]="management()!.page >= pageCount()" (click)="changePage(management()!.page + 1)">Next</button>
              </div>
            </nav>
          } @else {
            <div class="empty-state">No score entries match these filters.</div>
          }
          }
        </section>
      }

      @if (page() === 'attendance') {
        <section class="score-panel" aria-labelledby="attendance-heading">
          <div class="section-heading mt-0">
            <div><h2 id="attendance-heading">Update Attendance</h2><p>Preview attendance scores before saving.</p></div>
            <button class="btn btn-outline" type="button" [disabled]="attendanceLoading()" (click)="showManagement()">Back to management</button>
          </div>
          <p class="attendance-copy">Choose a session date to load the OSM attendance register. Present Members receive +1; Members without a mark receive −1. Members marked No or Absent receive no score. Existing attendance scores are skipped.</p>
          <p class="attendance-copy">Review the preview before confirming. No scores are saved until you confirm.</p>
          <div class="attendance-controls">
            <label><span>Session date</span>
              <input class="input input-bordered" type="date" name="attendanceDate" [disabled]="attendanceLoading()" [(ngModel)]="attendanceDate" (ngModelChange)="attendancePreview.set(null)">
            </label>
            <button class="btn btn-primary" type="button" [disabled]="!attendanceDate || attendanceLoading()" (click)="previewAttendance()">Preview attendance</button>
          </div>
          @if (attendanceError()) { <p class="form-error" role="alert">{{ attendanceError() }}</p> }
          @if (attendancePreview(); as preview) {
            <div class="table-scroll"><table class="score-table">
              <thead><tr><th>Member</th><th>Patrol</th><th>Attendance</th><th>Score</th></tr></thead>
              <tbody>@for (row of preview.rows; track row.memberId) {
                <tr><td>{{ row.name }}</td><td>{{ row.patrolName }}</td>
                  <td>{{ row.mark === 'Yes' ? 'Present' : row.mark ?? 'Unmarked' }}</td>
                  <td>{{ row.alreadyScored ? 'Already scored — skipped' : row.present === null ? 'No score' : row.present ? '+1' : '−1' }}</td></tr>
              }</tbody>
            </table></div>
            @if (preview.rows.length === 0) { <p>No eligible Members found for this session.</p> }
            <button class="btn btn-primary" type="button" [disabled]="attendanceLoading() || !hasAttendanceToSave()" (click)="commitAttendance()">Confirm scores</button>
          }
        </section>
      }

      @if (page() === 'add') {
        <section class="score-panel add-panel" aria-labelledby="add-heading">
          <div class="section-heading mt-0">
            <div>
              <p class="eyebrow">Score management</p>
              <h2 id="add-heading">Add a score</h2>
              <p>Choose a Member and reason. The score date is recorded in GMT.</p>
            </div>
            <button class="btn btn-outline" type="button" (click)="showManagement()">Cancel</button>
          </div>
          @if (entryError()) { <div class="alert alert-error" role="alert">{{ entryError() }}</div> }
          @if (entryLoading()) {
            <div class="empty-state" role="status">Loading Members and score reasons…</div>
          } @else {
            <div class="entry-fields">
              <label class="entry-date"><span class="field-title">Score date</span>
                <input class="input input-bordered" name="scoreDate" type="date" [(ngModel)]="scoreDate">
              </label>
              <label class="entry-details"><span class="field-title">Details <small>(optional)</small></span>
                <textarea class="textarea textarea-bordered" name="scoreDetails" rows="3" maxlength="2000" [(ngModel)]="scoreDetails"></textarea>
              </label>
              <label class="displayed-toggle"><input type="checkbox" name="displayed" [(ngModel)]="scoreDisplayed"> Display this score publicly</label>
            </div>
            <h3 class="field-title">Choose a Member</h3>
            <div class="choice-grid member-grid">
              @for (member of members(); track member.memberId) {
                <button class="choice-button" type="button" [class.selected]="selectedMemberId() === member.memberId"
                  [attr.aria-pressed]="selectedMemberId() === member.memberId" (click)="selectedMemberId.set(member.memberId)">
                  <strong>{{ member.name }}</strong><span>{{ member.patrolName }}</span>
                </button>
              }
            </div>
            <h3 class="field-title">Choose a reason</h3>
            <div class="choice-grid reason-grid">
              @for (reason of reasons(); track reason.id) {
                <button class="choice-button reason-choice" type="button" [class.selected]="selectedReasonId() === reason.id"
                  [class.positive-border]="reason.score > 0" [class.negative-border]="reason.score < 0"
                  [attr.aria-pressed]="selectedReasonId() === reason.id" (click)="selectedReasonId.set(reason.id)">
                  <strong>{{ reason.name }}</strong><span [class.positive]="reason.score > 0" [class.negative]="reason.score < 0">{{ signed(reason.score) }}</span>
                </button>
              }
            </div>
            <div class="entry-submit">
              <p class="muted">Members are resolved from OSM. Their names are used only for this selection and are not saved.</p>
              <button class="btn btn-primary" type="button" [disabled]="!selectedMemberId() || !selectedReasonId() || !scoreDate || savingScore()" (click)="saveScore()">
                {{ savingScore() ? 'Saving…' : 'Confirm score' }}
              </button>
            </div>
          }
        </section>
      }
    </div>
  `,
})
export class ScoutScoresPageComponent implements OnInit {
  protected readonly bestPatrolTip = bestPatrolTips[Math.floor(Math.random() * bestPatrolTips.length)];
  readonly page = signal<ScorePage>('dashboard');
  readonly terms = signal<ScoutScoreTerm[]>([]);
  readonly reasons = signal<ScoutScoreReason[]>([]);
  readonly dashboard = signal<ScoutScoreDashboard | null>(null);
  readonly dashboardLoading = signal(true);
  readonly dashboardError = signal('');
  readonly isManager = signal(false);
  readonly identityError = signal('');
  readonly selectedTermId = signal('');
  readonly management = signal<ScoutScoreManagementPage | null>(null);
  readonly managementLoading = signal(false);
  readonly managementError = signal('');
  readonly managementSuccess = signal('');
  readonly selectedIds = signal<string[]>([]);
  readonly deleting = signal(false);
  readonly togglingDisplayed = signal(false);
  readonly importing = signal(false);
  readonly importError = signal('');
  readonly importPreview = signal<ScoutScoreImportPreview | null>(null);
  readonly attendancePreview = signal<ScoutAttendancePreview | null>(null);
  readonly attendanceLoading = signal(false);
  readonly attendanceError = signal('');
  readonly members = signal<ScoutScoreMember[]>([]);
  readonly entryLoading = signal(false);
  readonly entryError = signal('');
  readonly selectedMemberId = signal('');
  readonly selectedReasonId = signal('');
  readonly savingScore = signal(false);

  filterTermId = '';
  filterScore = '';
  filterReasonId = '';
  filterEnteredBy = '';
  sortBy: ScoutScoreSortBy = 'scoreDate';
  sortDirection: 'asc' | 'desc' = 'desc';
  scoreDate = new Date().toISOString().slice(0, 10);
  attendanceDate = new Date().toISOString().slice(0, 10);
  scoreDetails = '';
  scoreDisplayed = true;

  private dashboardRequest = 0;
  private managementRequest = 0;

  async ngOnInit(): Promise<void> {
    void this.loadIdentity();
    await this.loadDashboard();
  }

  async loadDashboard(): Promise<void> {
    const requestId = ++this.dashboardRequest;
    this.dashboardLoading.set(true);
    this.dashboardError.set('');
    try {
      const terms = this.terms().length ? this.terms() : await api.listScoutScoreTerms();
      if (requestId !== this.dashboardRequest) return;
      this.terms.set(terms);
      if (terms.length === 0) {
        this.dashboard.set(null);
        return;
      }
      const selected = terms.find(term => term.id === this.selectedTermId())
        ?? terms.find(term => term.isCurrent)
        ?? [...terms].sort((left, right) => right.startDate.localeCompare(left.startDate))[0];
      this.selectedTermId.set(selected.id);
      const dashboard = await api.getScoutScoreDashboard(selected.id);
      if (requestId === this.dashboardRequest) this.dashboard.set(dashboard);
    } catch (error) {
      if (requestId === this.dashboardRequest) this.dashboardError.set(this.errorMessage(error));
    } finally {
      if (requestId === this.dashboardRequest) this.dashboardLoading.set(false);
    }
  }

  async selectTerm(termId: string): Promise<void> {
    this.selectedTermId.set(termId);
    await this.loadDashboard();
  }

  async openManagement(): Promise<void> {
    if (!this.isManager()) return;
    this.page.set('management');
    this.managementSuccess.set('');
    await Promise.all([this.loadReasons(), this.loadManagement()]);
  }

  openAttendance(): void {
    this.attendancePreview.set(null);
    this.attendanceError.set('');
    this.page.set('attendance');
  }

  hasAttendanceToSave(): boolean {
    return this.attendancePreview()?.rows.some(row => row.present !== null && !row.alreadyScored) ?? false;
  }

  async previewAttendance(): Promise<void> {
    const date = this.attendanceDate;
    this.attendancePreview.set(null);
    this.attendanceError.set('');
    this.attendanceLoading.set(true);
    try {
      const preview = await api.previewScoutAttendance(date);
      if (this.attendanceDate === date && this.page() === 'attendance') this.attendancePreview.set(preview);
    } catch (error) {
      this.attendanceError.set(this.errorMessage(error));
    } finally {
      this.attendanceLoading.set(false);
    }
  }

  async commitAttendance(): Promise<void> {
    const preview = this.attendancePreview();
    if (!preview || preview.date !== this.attendanceDate || !this.hasAttendanceToSave()) return;
    this.attendanceLoading.set(true);
    this.attendanceError.set('');
    try {
      const result = await api.commitScoutAttendance(preview.date, preview.revision);
      this.attendancePreview.set(null);
      this.page.set('management');
      this.managementSuccess.set(`${result.createdCount} attendance scores added; ${result.skippedCount} skipped.`);
      await Promise.all([this.loadManagement(), this.loadDashboard()]);
    } catch (error) {
      this.attendancePreview.set(null);
      this.attendanceError.set(this.errorMessage(error));
    } finally {
      this.attendanceLoading.set(false);
    }
  }

  showDashboard(): void {
    this.page.set('dashboard');
    this.managementSuccess.set('');
  }

  async openAddScore(): Promise<void> {
    this.page.set('add');
    this.entryError.set('');
    this.entryLoading.set(true);
    this.selectedMemberId.set('');
    this.selectedReasonId.set('');
    this.scoreDate = new Date().toISOString().slice(0, 10);
    this.scoreDetails = '';
    this.scoreDisplayed = true;
    try {
      const [members] = await Promise.all([api.listScoutScoreMembers(), this.loadReasons()]);
      this.members.set(members);
    } catch (error) {
      this.entryError.set(this.errorMessage(error));
    } finally {
      this.entryLoading.set(false);
    }
  }

  showManagement(): void {
    this.page.set('management');
    void this.loadManagement();
  }

  async saveScore(): Promise<void> {
    const memberId = this.selectedMemberId();
    const reasonId = this.selectedReasonId();
    if (!memberId || !reasonId || !this.scoreDate) {
      this.entryError.set('Choose a Member, score date, and reason.');
      return;
    }
    this.savingScore.set(true);
    this.entryError.set('');
    try {
      await api.addScoutScore({
        memberId,
        scoreDate: `${this.scoreDate}T00:00:00Z`,
        reasonId,
        details: this.scoreDetails.trim() || null,
        displayed: this.scoreDisplayed
      });
      this.page.set('management');
      this.managementSuccess.set('Score added successfully.');
      await Promise.all([this.loadManagement(), this.loadDashboard()]);
    } catch (error) {
      this.entryError.set(this.errorMessage(error));
    } finally {
      this.savingScore.set(false);
    }
  }

  async loadReasons(): Promise<void> {
    if (this.reasons().length > 0) return;
    const reasons = await api.listScoutScoreReasons();
    this.reasons.set(reasons.sort((a, b) => a.name.localeCompare(b.name) || b.score - a.score));
  }

  async loadManagement(): Promise<void> {
    const requestId = ++this.managementRequest;
    this.managementLoading.set(true);
    this.managementError.set('');
    try {
      const result = await api.listScoutScores({
        page: this.management()?.page ?? 1,
        pageSize: 15,
        sortBy: this.sortBy,
        sortDirection: this.sortDirection,
        termId: this.filterTermId || undefined,
        score: this.filterScore ? Number(this.filterScore) : undefined,
        reasonId: this.filterReasonId || undefined,
        enteredBy: this.filterEnteredBy.trim() || undefined
      });
      if (requestId === this.managementRequest) {
        this.management.set(result);
        const visible = new Set(result.items.map(item => item.id));
        this.selectedIds.update(ids => ids.filter(id => visible.has(id)));
      }
    } catch (error) {
      if (requestId === this.managementRequest) this.managementError.set(this.errorMessage(error));
    } finally {
      if (requestId === this.managementRequest) this.managementLoading.set(false);
    }
  }

  applyFilters(): void {
    this.management.update(current => current ? { ...current, page: 1 } : current);
    void this.loadManagement();
  }

  sort(column: ScoutScoreSortBy): void {
    if (this.sortBy === column) this.sortDirection = this.sortDirection === 'asc' ? 'desc' : 'asc';
    else {
      this.sortBy = column;
      this.sortDirection = 'asc';
    }
    this.management.update(current => current ? { ...current, page: 1 } : current);
    void this.loadManagement();
  }

  sortMarker(column: ScoutScoreSortBy): string {
    return this.sortBy !== column ? '' : this.sortDirection === 'asc' ? ' ↑' : ' ↓';
  }

  async changePage(page: number): Promise<void> {
    if (!this.management() || page < 1 || page > this.pageCount()) return;
    this.management.update(current => current ? { ...current, page } : current);
    await this.loadManagement();
  }

  pageCount(): number {
    return Math.max(1, Math.ceil((this.management()?.totalCount ?? 0) / 15));
  }

  toggleSelection(id: string, event: Event): void {
    const selected = (event.target as HTMLInputElement).checked;
    this.selectedIds.update(ids => selected
      ? ids.includes(id) ? ids : [...ids, id]
      : ids.filter(item => item !== id));
  }

  allPageSelected(): boolean {
    const items = this.management()?.items ?? [];
    return items.length > 0 && items.every(item => this.selectedIds().includes(item.id));
  }

  togglePageSelection(event: Event): void {
    const checked = (event.target as HTMLInputElement).checked;
    const pageIds = new Set((this.management()?.items ?? []).map(item => item.id));
    this.selectedIds.update(ids => checked
      ? [...new Set([...ids, ...pageIds])]
      : ids.filter(id => !pageIds.has(id)));
  }

  async deleteSelected(): Promise<void> {
    const ids = this.selectedIds();
    if (ids.length === 0 || !window.confirm(`Soft-delete ${ids.length} selected score${ids.length === 1 ? '' : 's'}?`)) return;
    this.deleting.set(true);
    this.managementError.set('');
    this.managementSuccess.set('');
    try {
      await api.bulkDeleteScoutScores(ids);
      this.selectedIds.set([]);
      this.managementSuccess.set(`${ids.length} score${ids.length === 1 ? '' : 's'} deleted.`);
      await Promise.all([this.loadManagement(), this.loadDashboard()]);
    } catch (error) {
      this.managementError.set(this.errorMessage(error));
    } finally {
      this.deleting.set(false);
    }
  }

  async toggleDisplayed(): Promise<void> {
    const ids = this.selectedIds();
    if (ids.length === 0 || this.togglingDisplayed() || this.deleting() || this.managementLoading()) return;
    this.togglingDisplayed.set(true);
    this.managementError.set('');
    this.managementSuccess.set('');
    try {
      await api.toggleScoutScoresDisplayed(ids);
      this.selectedIds.set([]);
      this.managementSuccess.set(`Displayed status updated for ${ids.length} score${ids.length === 1 ? '' : 's'}.`);
      await Promise.all([this.loadManagement(), this.loadDashboard()]);
    } catch (error) {
      this.managementError.set(`${this.errorMessage(error)} Refresh scores before retrying.`);
    } finally {
      this.togglingDisplayed.set(false);
    }
  }

  async selectCsv(event: Event): Promise<void> {
    const file = (event.target as HTMLInputElement).files?.[0];
    this.importPreview.set(null);
    this.importError.set('');
    if (!file) return;
    if (!file.name.toLowerCase().endsWith('.csv')) {
      this.importError.set('Choose a CSV file.');
      return;
    }
    try {
      this.importPreview.set(await api.previewScoutScoreImport(file));
    } catch (error) {
      this.importError.set(this.errorMessage(error));
    }
  }

  mapImportReason(rowNumber: number, reasonId: string): void {
    const preview = this.importPreview();
    if (!preview) return;
    const reason = preview.rows.find(row => row.rowNumber === rowNumber)?.candidateReasons.find(item => item.id === reasonId);
    if (!reason) return;
    const rows = preview.rows.map(row => row.rowNumber === rowNumber
      ? {
          ...row,
          reasonId: reason.id,
          score: reason.score,
          errors: row.errors.filter(error =>
            error !== 'Reason is required.' &&
            error !== 'Map this row to a reason from the fixed catalogue.' &&
            error !== 'Select which signed score this reason represents.')
        }
      : row);
    this.importPreview.set({ rows });
  }

  canCommitImport(): boolean {
    const rows = this.importPreview()?.rows ?? [];
    const importable = rows.filter(row => !row.memberNotFound);
    return importable.length > 0 && importable.every(row =>
      row.errors.length === 0 && !!row.memberId && !!row.scoreDate && !!row.reasonId);
  }

  async commitImport(): Promise<void> {
    const rows = this.importPreview()?.rows;
    if (!rows || !this.canCommitImport()) return;
    this.importing.set(true);
    this.importError.set('');
    try {
      const skippedInPreview = rows.filter(row => row.memberNotFound).length;
      const items: CommitScoutScoreImportItem[] = rows.filter(row => !row.memberNotFound).map(row => ({
        memberId: row.memberId!,
        scoreDate: row.scoreDate!,
        reasonId: row.reasonId!,
        details: row.details
      }));
      const result = await api.commitScoutScoreImport({ items });
      const skipped = skippedInPreview + result.skippedCount;
      this.managementSuccess.set(
        `${result.createdCount} score${result.createdCount === 1 ? '' : 's'} imported successfully.` +
        (skipped > 0 ? ` ${skipped} row${skipped === 1 ? '' : 's'} skipped because the Member was not found in OSM.` : '')
      );
      this.importPreview.set(null);
      this.page.set('management');
      await Promise.all([this.loadManagement(), this.loadDashboard()]);
    } catch (error) {
      this.importError.set(this.errorMessage(error));
    } finally {
      this.importing.set(false);
    }
  }

  chartAvailable(dashboard: ScoutScoreDashboard): boolean {
    return dashboard.series.every(series => series.observedPoints !== null);
  }

  private weekStart(date: number): number {
    return date - ((new Date(date).getUTCDay() + 6) % 7) * 86400000;
  }

  chartWidth(dashboard: ScoutScoreDashboard): number {
    const weeks = (this.weekStart(Date.parse(dashboard.endDate)) - this.weekStart(Date.parse(dashboard.startDate))) / 604800000 + 1;
    return Math.max(900, 76 + weeks * 90);
  }

  private chartX(date: number, dashboard: ScoutScoreDashboard): number {
    const start = this.weekStart(Date.parse(dashboard.startDate));
    const end = this.weekStart(Date.parse(dashboard.endDate)) + 6 * 86400000;
    return 54 + (date - start) / (end - start) * (this.chartWidth(dashboard) - 76);
  }

  chartWeekTicks(dashboard: ScoutScoreDashboard): { date: string; x: number }[] {
    const first = this.weekStart(Date.parse(dashboard.startDate));
    const last = this.weekStart(Date.parse(dashboard.endDate));
    const ticks: { date: string; x: number }[] = [];
    for (let date = first; date <= last; date += 604800000) {
      ticks.push({ date: new Date(date).toISOString(), x: this.chartX(date, dashboard) });
    }
    return ticks;
  }

  chartPoints(series: ScoutScoreDashboard['series'][number], dashboard: ScoutScoreDashboard): { date: string; x: number; y: number; weekStart: number }[] {
    const allValues = dashboard.series.flatMap(item => item.points.map(point => point.total));
    const minimum = Math.min(0, ...allValues);
    const maximum = Math.max(0, ...allValues);
    const range = Math.max(1, maximum - minimum);
    return (series.observedPoints ?? []).map(point => {
      const date = Date.parse(point.date);
      const x = this.chartX(date, dashboard);
      const y = 20 + (maximum - point.total) / range * 256;
      const weekStart = this.weekStart(date);
      return { date: point.date, x, y, weekStart };
    });
  }

  chartPath(series: ScoutScoreDashboard['series'][number], dashboard: ScoutScoreDashboard): string {
    const points = this.chartPoints(series, dashboard);
    return points.map((point, index) => {
      const connected = index > 0 && point.weekStart - points[index - 1].weekStart <= 7 * 86400000;
      return `${connected ? 'L' : 'M'}${point.x.toFixed(1)} ${point.y.toFixed(1)}`;
    }).join(' ');
  }

  chartMinimum(dashboard: ScoutScoreDashboard): number { return Math.min(0, ...dashboard.series.flatMap(series => series.points.map(point => point.total))); }
  chartMaximum(dashboard: ScoutScoreDashboard): number { return Math.max(0, ...dashboard.series.flatMap(series => series.points.map(point => point.total))); }
  chartMidpoint(dashboard: ScoutScoreDashboard): number { return Math.round((this.chartMinimum(dashboard) + this.chartMaximum(dashboard)) / 2); }
  chartColor(index: number): string { return ['#2563eb', '#db2777', '#16a34a', '#d97706', '#7c3aed', '#0891b2', '#dc2626', '#4d7c0f'][index % 8]; }
  patrolColor(patrolId: string, dashboard: ScoutScoreDashboard): string | null {
    const index = dashboard.series.findIndex(series => series.patrolId === patrolId);
    return index < 0 ? null : this.chartColor(index);
  }
  signed(score: number): string { return score > 0 ? `+${score}` : String(score); }

  formatDate(value: string): string {
    const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value);
    if (!match) return value;
    return new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
      .format(new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]))));
  }

  formatDateTime(value: string): string {
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : new Intl.DateTimeFormat('en-GB', {
      day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit'
    }).format(date);
  }

  private async loadIdentity(): Promise<void> {
    try {
      const identity = await api.getCurrentUser();
      this.isManager.set(identity?.roles?.includes('scouting') ?? false);
    } catch {
      this.identityError.set('Your score-management access could not be verified. You can still view the public dashboard.');
    }
  }

  private errorMessage(error: unknown): string {
    return error instanceof Error ? error.message : 'The request could not be completed.';
  }
}
