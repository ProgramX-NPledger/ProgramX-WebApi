import { Routes } from '@angular/router';
import { administratorGuard } from './core/admin.guard';
import { scoutingGuard } from './core/scouting.guard';
import { ScoutRequestsPageComponent } from './features/scout-requests/scout-requests-page';
import { AdministrationPageComponent } from './features/administration/administration-page';
import { SignInPageComponent } from './features/auth/sign-in-page';
import { HomePageComponent } from './features/home/home-page';
import { ScoutsDashboardComponent } from './features/scouts/scouts-dashboard.component';
import { ActivityDetailComponent } from './features/scouts/activity-detail.component';
import { UpcomingActivityDetailComponent } from './features/scouts/upcoming-activity-detail.component';
import { AtHomeActivityComponent } from './features/scouts/at-home-activity.component';
import { ScoutScoresPageComponent } from './features/scout-scores/scout-scores-page';
import { ScoutMessagesPageComponent } from './features/scouts/scout-messages-page.component';

export const routes: Routes = [
  { path: '', component: HomePageComponent, title: 'Home · ProgramX' },
  { path: 'signin', component: SignInPageComponent, title: 'Sign in · ProgramX' },
  { path: 'administration', component: AdministrationPageComponent, canActivate: [administratorGuard], title: 'Administration · ProgramX' },
  { path: 'scouts/activities/:type/:id', component: ActivityDetailComponent, title: 'Scouts activity · ProgramX' },
  { path: 'scouts/upcoming/:type/:id/at-home/:activityId', component: AtHomeActivityComponent, title: 'At-home activity · ProgramX' },
  { path: 'scouts/upcoming/:type/:id', component: UpcomingActivityDetailComponent, title: 'Scouts activity · ProgramX' },
  { path: 'scouts/messages', component: ScoutMessagesPageComponent, title: 'Scouts messages · ProgramX' },
  { path: 'scout-scores', component: ScoutScoresPageComponent, title: 'Scout scores · ProgramX' },
  { path: 'scout-requests', component: ScoutRequestsPageComponent, canActivate: [scoutingGuard], title: 'Scout requests · ProgramX' },
  { path: '**', redirectTo: '' }
];
