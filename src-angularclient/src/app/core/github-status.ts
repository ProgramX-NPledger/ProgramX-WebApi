import { communicationStatus } from './communication-status';

const repository = 'ProgramX-NPledger/ProgramX-WebApi';
const githubApi = `https://api.github.com/repos/${repository}`;
export const githubRepositoryUrl = `https://github.com/${repository}`;

export interface DeploymentInfo {
  commit: string;
  branch: string;
  runId: string;
  runAttempt: string;
}

export interface WorkflowInfo {
  runId: string;
  commit: string;
  status: string;
  frontendBuild: string;
  apiBuild: string;
}

function record(value: unknown): Record<string, unknown> {
  if (!value || typeof value !== 'object' || Array.isArray(value)) throw new Error('Invalid GitHub response.');
  return value as Record<string, unknown>;
}

function text(value: unknown): string {
  if (typeof value !== 'string' || !value.trim()) throw new Error('Invalid GitHub response.');
  return value;
}

function runId(value: unknown): string {
  const result = typeof value === 'number' && Number.isSafeInteger(value) ? String(value) : text(value);
  if (!/^[1-9]\d*$/.test(result)) throw new Error('Invalid GitHub run identifier.');
  return result;
}

function commitHash(value: unknown): string {
  const hash = text(value);
  if (!/^[a-f0-9]{40}$/i.test(hash)) throw new Error('Invalid commit hash.');
  return hash;
}

async function getJson(url: string, local = false): Promise<unknown> {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), 10_000);
  const stop = communicationStatus.start();
  try {
    const response = await fetch(url, {
      headers: { Accept: 'application/json' },
      cache: local ? 'no-store' : 'default',
      signal: controller.signal
    });
    if (!response.ok) {
      await response.body?.cancel();
      throw new Error(`Request failed (${response.status}).`);
    }
    return await response.json();
  } finally {
    clearTimeout(timeout);
    stop();
  }
}

function jobStatus(job: Record<string, unknown> | undefined): string {
  if (!job) return 'Not available';
  const status = text(job['status']);
  return (status === 'completed' && job['conclusion'] ? text(job['conclusion']) : status).replace(/_/g, ' ');
}

async function jobs(path: string): Promise<Record<string, unknown>[]> {
  const result = record(await getJson(`${githubApi}${path}`))['jobs'];
  if (!Array.isArray(result)) throw new Error('Invalid GitHub jobs response.');
  return result.map(record);
}

export class GithubStatusClient {
  async getWorkflow(): Promise<WorkflowInfo> {
    const response = record(await getJson(
      `${githubApi}/actions/workflows/deploy-to-azure.yml/runs?branch=main&per_page=30`));
    if (!Array.isArray(response['workflow_runs'])) throw new Error('Invalid GitHub workflow response.');
    const latest = response['workflow_runs'].map(record)
      .find(run => run['event'] === 'push' || run['event'] === 'workflow_dispatch');
    if (!latest) throw new Error('No deployment workflow run found.');
    const id = runId(latest['id']);
    const attempt = runId(latest['run_attempt']);
    const workflowStatus = text(latest['status']);
    const buildJobs = await jobs(`/actions/runs/${id}/attempts/${attempt}/jobs?per_page=100`);
    return {
      runId: id,
      commit: commitHash(latest['head_sha']),
      status: (workflowStatus === 'completed' && latest['conclusion'] ? text(latest['conclusion']) : workflowStatus)
        .replace(/_/g, ' '),
      frontendBuild: jobStatus(buildJobs.find(job => job['name'] === 'Test and build Angular client')),
      apiBuild: jobStatus(buildJobs.find(job => job['name'] === 'Test and publish API image'))
    };
  }

  async getDeployment(): Promise<DeploymentInfo | null> {
    const value = await getJson('deployment.json', true);
    if (value === null) return null;
    const deployment = record(value);
    return {
      commit: commitHash(deployment['commit']),
      branch: text(deployment['branch']),
      runId: runId(deployment['runId']),
      runAttempt: runId(deployment['runAttempt'])
    };
  }

  async getDeploymentTime(deployment: DeploymentInfo): Promise<string | null> {
    const deploymentJobs = await jobs(
      `/actions/runs/${deployment.runId}/attempts/${deployment.runAttempt}/jobs?per_page=100`);
    const job = deploymentJobs.find(item => item['name'] === 'Deploy Angular client to Static Web Apps');
    if (!job || job['head_sha'] !== deployment.commit ||
        runId(job['run_attempt']) !== deployment.runAttempt ||
        job['status'] !== 'completed' || job['conclusion'] !== 'success') return null;
    const completedAt = text(job['completed_at']);
    if (Number.isNaN(Date.parse(completedAt))) throw new Error('Invalid deployment date.');
    return completedAt;
  }
}

export const githubStatus = new GithubStatusClient();
