import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LucideArrowLeft, LucideCircleCheck, LucideCircleX, LucideUserPlus } from '@lucide/angular';
import { api } from '../../core/api';

@Component({
  selector: 'app-create-account-page',
  imports: [FormsModule, RouterLink, LucideArrowLeft, LucideCircleCheck, LucideCircleX, LucideUserPlus],
  template: `
    <div class="auth-page">
      <header class="auth-header">
        <a class="brand-lockup" routerLink="/" aria-label="ProgramX home">
          <span class="brand-mark">PX</span>
          <span>ProgramX</span>
        </a>
        <a class="btn btn-ghost btn-sm" routerLink="/signin">
          <svg lucideArrowLeft [size]="16" aria-hidden="true"></svg>
          Back to sign in
        </a>
      </header>
      <main class="auth-content">
        <section class="auth-panel card">
          <div class="card-body">
            @if (successMessage()) {
              <div class="text-center">
                <span class="section-icon mx-auto"><svg lucideCircleCheck [size]="21" aria-hidden="true"></svg></span>
                <h1 class="mt-4">Account created</h1>
                <p class="auth-intro">{{ successMessage() }}</p>
                <a class="btn btn-primary mt-5 w-full" routerLink="/signin">Continue to sign in</a>
              </div>
            } @else {
              <span class="section-icon"><svg lucideUserPlus [size]="19" aria-hidden="true"></svg></span>
              <h1>Create account</h1>
              <p class="auth-intro">Create your ProgramX account to access district services.</p>
              @if (errorMessage()) {
                <div role="alert" class="alert alert-error mt-3">
                  <svg lucideCircleX [size]="19" aria-hidden="true"></svg>
                  <span>{{ errorMessage() }}</span>
                </div>
              }
              <form class="auth-form" (ngSubmit)="createAccount()">
                <label class="form-control">
                  <span class="label-text mb-1 font-semibold">Username <span class="text-error">*</span></span>
                  <input class="input input-bordered" name="username" [(ngModel)]="username" required minlength="3" autocomplete="username" [attr.aria-invalid]="validationMessage() ? 'true' : null">
                  @if (validationMessage()) {
                    <span class="label-text-alt mt-1 text-warning">{{ validationMessage() }}</span>
                  } @else {
                    <span class="field-note mt-1">At least 3 characters; use your name or preferred username.</span>
                  }
                </label>
                <label class="form-control">
                  <span class="label-text mb-1 font-semibold">Email <span class="text-error">*</span></span>
                  <input class="input input-bordered" name="email" [(ngModel)]="email" type="email" required autocomplete="email">
                </label>
                <label class="form-control">
                  <span class="label-text mb-1 font-semibold">Password <span class="text-error">*</span></span>
                  <input class="input input-bordered" name="password" [(ngModel)]="password" type="password" required minlength="8" autocomplete="new-password">
                  <span class="field-note mt-1">Use at least 8 characters.</span>
                </label>
                <label class="form-control">
                  <span class="label-text mb-1 font-semibold">Confirm password <span class="text-error">*</span></span>
                  <input class="input input-bordered" name="confirmPassword" [(ngModel)]="confirmPassword" type="password" required autocomplete="new-password">
                </label>
                <button class="btn btn-primary mt-1 w-full" type="submit" [disabled]="submitting()">
                  <svg lucideUserPlus [size]="17" aria-hidden="true"></svg>
                  {{ submitting() ? 'Creating account…' : 'Create account' }}
                </button>
              </form>
              <div class="auth-footer">
                <span>Already have an account?</span>
                <a class="link link-primary font-semibold" routerLink="/signin">Sign in</a>
              </div>
            }
          </div>
        </section>
      </main>
    </div>
  `
})
export class CreateAccountPageComponent {
  protected username = '';
  protected email = '';
  protected password = '';
  protected confirmPassword = '';
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal('');
  protected readonly successMessage = signal('');
  protected readonly validationMessage = signal('');

  protected async createAccount(): Promise<void> {
    this.errorMessage.set('');
    this.validationMessage.set('');
    if (this.username.trim().length < 3) {
      this.validationMessage.set('Enter a username with at least 3 characters.');
      return;
    }
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.email.trim())) {
      this.errorMessage.set('Enter a valid email address.');
      return;
    }
    if (this.password.length < 8) {
      this.validationMessage.set('Use a password with at least 8 characters.');
      return;
    }
    if (this.password !== this.confirmPassword) {
      this.validationMessage.set('The passwords do not match.');
      return;
    }
    this.submitting.set(true);
    try {
      const account = await api.createAccount({
        username: this.username.trim(),
        email: this.email.trim(),
        password: this.password
      });
      this.successMessage.set(`Welcome, ${account.username}. Your account is ready to use.`);
    } catch (error) {
      this.errorMessage.set(error instanceof Error ? error.message : 'Account creation failed. Please try again.');
    } finally {
      this.submitting.set(false);
    }
  }
}
