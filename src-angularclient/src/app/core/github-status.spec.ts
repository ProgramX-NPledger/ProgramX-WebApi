import { GithubStatusClient } from './github-status';

describe('GitHub status', () => {
  const client = new GithubStatusClient();
  const commit = 'a'.repeat(40);
  const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status });

  afterEach(() => vi.restoreAllMocks());

  it('uses the latest main deployment workflow and reports the separate build jobs', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(json({ workflow_runs: [
        { event: 'pull_request' },
        { event: 'push', id: 123, run_attempt: 2, head_sha: commit, status: 'completed', conclusion: 'failure' }
      ] }))
      .mockResolvedValueOnce(json({ jobs: [
        { name: 'Test and build Angular client', status: 'completed', conclusion: 'success' },
        { name: 'Test and publish API image', status: 'completed', conclusion: 'failure' }
      ] }));
    expect(await client.getWorkflow()).toEqual({
      runId: '123', commit, status: 'failure', frontendBuild: 'success', apiBuild: 'failure'
    });
    expect(String(fetchMock.mock.calls[1][0])).toContain('/runs/123/attempts/2/jobs');
  });

  it('reads deployment identity and only confirms the matching successful deployment attempt', async () => {
    const deployment = { commit, branch: 'main', runId: '122', runAttempt: '2' };
    const fetchMock = vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(json(deployment))
      .mockResolvedValueOnce(json({ jobs: [{
        name: 'Deploy Angular client to Static Web Apps', head_sha: commit, run_attempt: 2,
        status: 'completed', conclusion: 'success', completed_at: '2026-12-26T01:04:47Z'
      }] }));
    expect(await client.getDeployment()).toEqual(deployment);
    expect(await client.getDeploymentTime(deployment)).toBe('2026-12-26T01:04:47Z');
    expect(String(fetchMock.mock.calls[1][0])).toContain('/runs/122/attempts/2/jobs');
    fetchMock.mockResolvedValueOnce(json({ jobs: [{
      name: 'Deploy Angular client to Static Web Apps', head_sha: 'b'.repeat(40), run_attempt: 2,
      status: 'completed', conclusion: 'success', completed_at: '2026-12-26T01:04:47Z'
    }] }));
    expect(await client.getDeploymentTime(deployment)).toBeNull();
    fetchMock.mockResolvedValueOnce(json({ jobs: [{
      name: 'Deploy Angular client to Static Web Apps', head_sha: commit, run_attempt: 2,
      status: 'completed', conclusion: 'failure', completed_at: '2026-12-26T01:04:47Z'
    }] }));
    expect(await client.getDeploymentTime(deployment)).toBeNull();
  });

  it('rejects invalid metadata and surfaces GitHub failures', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(json(null));
    expect(await client.getDeployment()).toBeNull();
    fetchMock.mockResolvedValueOnce(json({ commit: '../invalid', branch: 'main', runId: '1', runAttempt: '1' }));
    await expect(client.getDeployment()).rejects.toThrow();
    fetchMock.mockResolvedValueOnce(json({ message: 'rate limited' }, 403));
    await expect(client.getWorkflow()).rejects.toThrow('403');
  });
});
