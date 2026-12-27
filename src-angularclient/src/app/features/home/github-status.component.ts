import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { LucideRefreshCw } from '@lucide/angular';
import { githubRepositoryUrl, githubStatus } from '../../core/github-status';
import type { DeploymentInfo, WorkflowInfo } from '../../core/github-status';
import { StatusIndicatorComponent } from '../../shared/status-indicator.component';

@Component({
  selector: 'app-github-status',
  imports: [DatePipe, LucideRefreshCw, StatusIndicatorComponent],
  template: `
    <section class="github-panel card" aria-labelledby="github-heading">
      <div class="panel-heading">
        <h2 id="github-heading"><span class="github-icon" aria-hidden="true"></span>GitHub status</h2>
        <button class="btn btn-ghost btn-sm" type="button" [disabled]="loading()" (click)="refresh()">
          <svg lucideRefreshCw [size]="15" aria-hidden="true"></svg> Refresh
        </button>
      </div>
      <p><a [href]="repositoryUrl" target="_blank" rel="noopener noreferrer">ProgramX-NPledger/ProgramX-WebApi</a></p>
      <div class="github-groups">
        <section class="github-group" aria-labelledby="github-workflow-heading">
          <h3 id="github-workflow-heading">Latest main workflow</h3>
          <p class="group-description">Most recent run on the main branch.</p>
          @if (workflowState() === 'loading') {
            <p role="status"><app-status-indicator status="checking" label="Checking GitHub Actions…" /></p>
          } @else if (workflowState() === 'error') {
            <p role="alert"><app-status-indicator status="unavailable" label="GitHub Actions status unavailable. Please try again." /></p>
          } @else if (workflow(); as run) {
            <dl>
              <div><dt>Workflow</dt><dd class="github-state"><app-status-indicator [status]="run.status" /></dd></div>
              <div><dt>Commit</dt><dd><a [href]="repositoryUrl + '/commit/' + run.commit" target="_blank" rel="noopener noreferrer">{{ run.commit.slice(0, 12) }}</a></dd></div>
              <div><dt>Frontend build and tests</dt><dd class="github-state"><app-status-indicator [status]="run.frontendBuild" /></dd></div>
              <div><dt>API build and tests</dt><dd class="github-state"><app-status-indicator [status]="run.apiBuild" /></dd></div>
            </dl>
            <p><a [href]="repositoryUrl + '/actions/runs/' + run.runId" target="_blank" rel="noopener noreferrer">View workflow run</a></p>
          }
        </section>
        <section class="github-group" aria-labelledby="github-deployment-heading">
          <h3 id="github-deployment-heading">This frontend deployment</h3>
          <p class="group-description">The frontend build you are viewing.</p>
          @if (deploymentState() === 'loading') {
            <p role="status"><app-status-indicator status="checking" label="Checking deployment…" /></p>
          } @else if (deploymentState() === 'error') {
            <p role="alert"><app-status-indicator status="unavailable" label="Deployment information unavailable." /></p>
          } @else if (deployment(); as deployed) {
            <dl>
              <div><dt>Commit</dt><dd><a [href]="repositoryUrl + '/commit/' + deployed.commit" target="_blank" rel="noopener noreferrer">{{ deployed.commit.slice(0, 12) }}</a></dd></div>
              <div><dt>Branch</dt><dd>{{ deployed.branch }}</dd></div>
              <div><dt>Deployment completed (local time)</dt><dd>
                @if (deploymentTimeState() === 'loading') {
                  <app-status-indicator status="checking" label="Checking…" />
                } @else if (deploymentTime(); as time) {
                  <time [attr.datetime]="time" [title]="time">{{ time | date:'medium' }}</time>
                } @else if (deploymentTimeState() === 'error') {
                  <app-status-indicator status="unavailable" label="Unavailable" />
                } @else {
                  <app-status-indicator status="unknown" label="Not yet confirmed" />
                }
              </dd></div>
            </dl>
            <p><a [href]="repositoryUrl + '/actions/runs/' + deployed.runId" target="_blank" rel="noopener noreferrer">View deployment run</a></p>
          } @else {
            <p><app-status-indicator status="unknown" label="Deployment details are not available for this build." /></p>
          }
        </section>
      </div>
    </section>
  `,
  styles: [`
    .github-panel { margin-top:20px; padding:16px 18px; border:1px solid #d8dee9; background:var(--color-base-100); }
    .panel-heading { display:flex; align-items:center; justify-content:space-between; gap:12px; }
    h2 { display:flex; align-items:center; gap:8px; margin:0; font-size:17px; }
    .github-icon { width:20px; height:20px; flex:none; background-color:currentColor; mask:url('/github-mark.svg') center / contain no-repeat; }
    .github-groups { display:grid; grid-template-columns:repeat(auto-fit, minmax(min(100%, 340px), 1fr)); gap:14px; margin-top:14px; }
    .github-group { min-width:0; border:1px solid var(--color-base-300); border-radius:8px; padding:14px; }
    h3 { margin:0; font-size:16px; font-weight:700; }
    .group-description { margin:4px 0 12px; color:var(--workspace-muted, #586477); font-size:13px; }
    p { margin:10px 0; }
    a { text-decoration:underline; }
    dl { margin:0; }
    dl div { display:flex; gap:16px; justify-content:space-between; padding:4px 0; }
    dt { font-weight:600; }
    dd { margin:0; text-align:right; overflow-wrap:anywhere; }
    .github-state { text-transform:capitalize; }
  `]
})
export class GithubStatusComponent implements OnInit {
  protected readonly repositoryUrl = githubRepositoryUrl;
  protected readonly workflow = signal<WorkflowInfo | null>(null);
  protected readonly deployment = signal<DeploymentInfo | null>(null);
  protected readonly deploymentTime = signal<string | null>(null);
  protected readonly workflowState = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly deploymentState = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly deploymentTimeState = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly loading = signal(false);
  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    void this.refresh();
  }

  protected async refresh(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    await Promise.all([this.loadWorkflow(), this.loadDeployment()]);
    if (!this.destroyRef.destroyed) this.loading.set(false);
  }

  private async loadWorkflow(): Promise<void> {
    this.workflowState.set('loading');
    try {
      const result = await githubStatus.getWorkflow();
      if (this.destroyRef.destroyed) return;
      this.workflow.set(result);
      this.workflowState.set('data');
    } catch {
      if (!this.destroyRef.destroyed) this.workflowState.set('error');
    }
  }

  private async loadDeployment(): Promise<void> {
    this.deploymentState.set('loading');
    this.deploymentTime.set(null);
    this.deploymentTimeState.set('loading');
    try {
      const result = await githubStatus.getDeployment();
      if (this.destroyRef.destroyed) return;
      this.deployment.set(result);
      this.deploymentState.set('data');
      if (!result) return;
      try {
        const time = await githubStatus.getDeploymentTime(result);
        if (this.destroyRef.destroyed) return;
        this.deploymentTime.set(time);
        this.deploymentTimeState.set('data');
      } catch {
        if (!this.destroyRef.destroyed) this.deploymentTimeState.set('error');
      }
    } catch {
      if (!this.destroyRef.destroyed) this.deploymentState.set('error');
    }
  }
}
