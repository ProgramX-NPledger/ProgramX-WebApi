import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { LucideArrowLeft, LucideCircleX, LucideLogIn, LucideShieldCheck } from '@lucide/angular';
import { api } from '../../core/api';
import type { HealthResponse } from '../../core/api-contract';

@Component({
  selector: 'app-sign-in-page',
  imports: [FormsModule, RouterLink, LucideArrowLeft, LucideCircleX, LucideLogIn, LucideShieldCheck],
  template: `
    <div class="auth-page">
      <header class="auth-header">
        <a class="brand-lockup" routerLink="/" aria-label="Program.X platform home">
          <span class="brand-mark"><img src="programx-logo.png" alt="" aria-hidden="true"></span>
          <span>Program.X platform</span>
        </a>
        <a class="btn btn-ghost btn-sm" routerLink="/">
          <svg lucideArrowLeft [size]="16" aria-hidden="true"></svg>
          Return to Home
        </a>
      </header>
      <main class="auth-content">
        <section class="auth-panel card">
          <div class="card-body">
            <span class="section-icon"><svg lucideShieldCheck [size]="19" aria-hidden="true"></svg></span>
            <h1>Sign in</h1>
            <p class="auth-intro">Sign in to your Program.X account.</p>
            <p class="field-note">Page visits and Parent Portal link clicks are tracked. While signed in, your username is recorded and kept with these records for 12 months.</p>
            <p class="field-note" role="status">API status: {{ apiStatus() }}</p>
            @if (errorMessage()) {
              <div role="alert" class="alert alert-error mt-3">
                <svg lucideCircleX [size]="19" aria-hidden="true"></svg>
                <span>{{ errorMessage() }}</span>
              </div>
            }
            <form class="auth-form" (ngSubmit)="signIn()">
              <label class="form-control">
                <span class="label-text mb-1 font-semibold">Username <span class="text-error">*</span></span>
                <input class="input input-bordered" name="username" [(ngModel)]="username" required autocomplete="username" [attr.aria-invalid]="validationMessage() ? 'true' : null">
                <span class="field-note mt-1">Use the username provided by your administrator.</span>
              </label>
              <label class="form-control">
                <span class="label-text mb-1 font-semibold">Password <span class="text-error">*</span></span>
                <input class="input input-bordered" name="password" [(ngModel)]="password" type="password" required autocomplete="current-password">
                @if (validationMessage()) {
                  <span class="label-text-alt mt-1 text-warning">{{ validationMessage() }}</span>
                }
              </label>
              <button class="btn btn-primary mt-1 w-full" type="submit" [disabled]="submitting()">
                <svg lucideLogIn [size]="17" aria-hidden="true"></svg>
                {{ submitting() ? 'Signing in…' : 'Sign in' }}
              </button>
            </form>
            <div class="auth-footer">
              <span>Need an account? Contact your administrator.</span>
            </div>
          </div>
        </section>
      </main>
    </div>
  `
})
export class SignInPageComponent {
  protected username = '';
  protected password = '';
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal('');
  protected readonly validationMessage = signal('');
  protected readonly apiStatus = signal('Checking…');

  constructor(private readonly router: Router, private readonly route: ActivatedRoute) {
    void this.checkApiHealth();
  }

  private async checkApiHealth(): Promise<void> {
    try {
      const health: HealthResponse = await api.getHealth();
      this.apiStatus.set(health.status === 'healthy' ? 'Connected' : 'Unavailable');
    } catch {
      this.apiStatus.set('Unavailable');
    }
  }

  protected async signIn(): Promise<void> {
    this.errorMessage.set('');
    this.validationMessage.set('');
    if (!this.username.trim() || !this.password) {
      this.validationMessage.set('Enter both your username and password to continue.');
      return;
    }
    this.submitting.set(true);
    try {
      const identity = await api.signIn({ username: this.username.trim(), password: this.password });
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
      if (returnUrl === '/administration' && identity.role !== 'admin') {
        this.errorMessage.set('Administrator access is required to open this page.');
        return;
      }
      await this.router.navigateByUrl(returnUrl === '/administration' ? returnUrl : '/');
    } catch (error) {
      this.errorMessage.set(error instanceof Error ? error.message : 'Sign in failed. Please try again.');
    } finally {
      this.submitting.set(false);
    }
  }
}
