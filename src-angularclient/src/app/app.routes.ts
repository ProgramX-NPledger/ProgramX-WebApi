import { Routes } from '@angular/router';
import { administratorGuard } from './core/admin.guard';
import { AdministrationPageComponent } from './features/administration/administration-page';
import { SignInPageComponent } from './features/auth/sign-in-page';
import { HomePageComponent } from './features/home/home-page';

export const routes: Routes = [
  { path: '', component: HomePageComponent, title: 'Home · ProgramX' },
  { path: 'signin', component: SignInPageComponent, title: 'Sign in · ProgramX' },
  { path: 'administration', component: AdministrationPageComponent, canActivate: [administratorGuard], title: 'Administration · ProgramX' },
  { path: '**', redirectTo: '' }
];
