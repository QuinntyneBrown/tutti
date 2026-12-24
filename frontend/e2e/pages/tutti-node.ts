// A real Tutti node for browser tests: the published build on a free port, with its own data folder and
// no mesh interface or telemetry, so it never meets an installed node. Built the way the installers build it.
import { execSync, spawn, type ChildProcess } from 'node:child_process';
import { mkdtemp, rm } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import path from 'node:path';

const frontend = path.resolve(__dirname, '..', '..');
const repository = path.resolve(frontend, '..');

export const freePort = () =>
  new Promise<number>((resolve, reject) => {
    const server = createServer();
    server.on('error', reject);
    server.listen(0, '127.0.0.1', () => {
      const { port } = server.address() as { port: number };
      server.close(() => resolve(port));
    });
  });

export class TuttiNode {
  private process?: ChildProcess;
  private output = '';

  private constructor(
    private readonly folder: string,
    readonly port: number,
  ) {}

  get origin(): string {
    return `http://localhost:${this.port}`;
  }

  /** The published web root: what `dotnet publish` put next to the node. */
  get webRoot(): string {
    return path.join(this.folder, 'app', 'wwwroot');
  }

  /** `npm run build`, then `dotnet publish` into a temporary folder. */
  static async publish(): Promise<TuttiNode> {
    const folder = await mkdtemp(path.join(tmpdir(), 'tutti-pwa-'));
    execSync('npm run build', { cwd: frontend, stdio: 'pipe' });
    execSync(`dotnet publish backend/src/Tutti.Node -c Release -o "${path.join(folder, 'app')}" --nologo`, {
      cwd: repository,
      stdio: 'pipe',
    });
    return new TuttiNode(folder, await freePort());
  }

  async start(): Promise<void> {
    const app = path.join(this.folder, 'app');
    this.output = '';
    const node = spawn(
      'dotnet',
      [
        'Tutti.Node.dll',
        `--Tutti:Web:Port=${this.port}`,
        `--Tutti:Data:Directory=${path.join(this.folder, 'data')}`,
        '--Tutti:Mesh:Interface=none-for-tests',
        '--Tutti:Telemetry:Listen=off',
        '--Tutti:Telemetry:Destination=off',
        '--Tutti:Service:StopGrace=00:00:00',
      ],
      { cwd: app },
    );
    this.process = node;
    node.stdout?.on('data', (data) => (this.output += data));
    node.stderr?.on('data', (data) => (this.output += data));
    const deadline = Date.now() + 60_000;
    while (Date.now() < deadline && node.exitCode === null) {
      if (await fetch(`${this.origin}/api/health`).then((r) => r.ok, () => false)) return;
      await new Promise((r) => setTimeout(r, 200));
    }
    throw new Error(`The node did not start:\n${this.output}`);
  }

  async stop(): Promise<void> {
    const node = this.process;
    this.process = undefined;
    if (!node || node.exitCode !== null) return;
    const exited = new Promise((r) => node.once('exit', r));
    node.kill();
    await exited;
  }

  async dispose(): Promise<void> {
    await this.stop();
    await rm(this.folder, { recursive: true, force: true, maxRetries: 10 });
  }
}
