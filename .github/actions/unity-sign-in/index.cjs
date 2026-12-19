const fs = require('node:fs');
const path = require('node:path');
const { spawn, spawnSync } = require('node:child_process');
const { DefaultArtifactClient } = require('@actions/artifact');

const wait = ms => new Promise(resolve => setTimeout(resolve, ms));

async function main() {
  const work = path.join(process.env.RUNNER_TEMP, 'watchers-native');
  const auth = path.join(work, 'auth');
  const cli = path.join(work, 'cli', 'unity.exe');
  const signIn = path.join(process.env.GITHUB_WORKSPACE, 'native/unity/Builds/SignIn');
  fs.mkdirSync(auth, { recursive: true });
  fs.mkdirSync(signIn, { recursive: true });

  // Keep the parent action and stdin pipe alive throughout authentication.
  // A separate short PowerShell step can close the CLI's console/input early.
  const child = spawn(cli, ['auth', 'login', '--non-interactive'], {
    stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true,
  });
  if (child.pid) fs.writeFileSync(path.join(auth, 'pid.txt'), String(child.pid));
  let output = '', closed = false, spawnFailed = false, url;
  child.on('error', () => { spawnFailed = true; });
  child.on('close', () => { closed = true; });
  for (const [stream, filename] of [[child.stdout, 'stdout.txt'], [child.stderr, 'stderr.txt']]) {
    stream.on('data', chunk => {
      fs.appendFileSync(path.join(auth, filename), chunk);
      output = (output + chunk.toString('utf8')).slice(-65536);
      // Wait for a complete line; chunks may split an authorization URL.
      const match = output.match(/https:\/\/services\.api\.unity\.com\/app-linking\/[^\s"<>]+(?=\s)/);
      if (match) url = match[0];
    });
  }

  try {
    const linkDeadline = Date.now() + 90000;
    while (!url && Date.now() < linkDeadline && !spawnFailed && !closed) await wait(250);
    if (!url) throw new Error('Unity did not produce a browser sign-in link. Private authentication output was not published.');
    const file = path.join(signIn, 'UNITY-SIGN-IN.txt');
    fs.writeFileSync(file, [
      'Sign in to Unity to activate the temporary Windows build runner.',
      'Use your own Unity account. This workflow uses Unity Personal and does not purchase a license.',
      'This link expires. Rerun the failed job if it has timed out.',
      '', url, '',
      `Repository commit: ${process.env.GITHUB_SHA}`,
      `Workflow run: ${process.env.GITHUB_RUN_ID} / attempt ${process.env.GITHUB_RUN_ATTEMPT}`,
      '',
    ].join('\n'));
    const name = `unity-sign-in-${process.env.GITHUB_RUN_ID}-${process.env.GITHUB_RUN_ATTEMPT}`;
    await new DefaultArtifactClient().uploadArtifact(name, [file], signIn, { retentionDays: 1 });
    fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY,
      `Unity sign-in is waiting. Download **${name}** and open the link in UNITY-SIGN-IN.txt.\n`);
    console.log('Sign-in link published; keeping Unity login alive while waiting for your browser confirmation.');

    const deadline = Date.now() + 14 * 60000;
    while (Date.now() < deadline) {
      const status = spawnSync(cli, ['auth', 'status', '--json', '--non-interactive'], {
        encoding: 'utf8', windowsHide: true, timeout: 30000,
      });
      fs.writeFileSync(path.join(auth, 'status.json'), (status.stdout || '') + (status.stderr || ''));
      if (status.status === 0) {
        console.log('Unity account sign-in completed. Editor installation can proceed.');
        return;
      }
      if (spawnFailed || (closed && /sign-in cancelled|sign-in failed/i.test(output)))
        throw new Error('Unity login ended before authentication completed. Rerun this job for a fresh link.');
      await wait(3000);
    }
    throw new Error('Unity browser sign-in timed out. Rerun this job for a fresh link.');
  } finally {
    child.stdin.end();
    if (!closed) child.kill();
  }
}

main().catch(error => {
  // CLI output, tokens, account metadata and license details remain private.
  console.error(error.message);
  process.exitCode = 1;
});
