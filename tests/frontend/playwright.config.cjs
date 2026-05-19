const path = require('path');

const repoRoot = path.resolve(__dirname, '..', '..');
const frontendRoot = path.resolve(repoRoot, 'frontend', 'CineBase.Web');
const edgeExecutablePath = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';

/** @type {import('playwright/test').PlaywrightTestConfig} */
module.exports = {
  testDir: __dirname,
  testMatch: ['**/*.spec.cjs'],
  fullyParallel: false,
  workers: 1,
  timeout: 30000,
  expect: {
    timeout: 5000
  },
  reporter: [['list']],
  outputDir: path.resolve(frontendRoot, 'test-results'),
  use: {
    baseURL: 'http://localhost:5001',
    browserName: 'chromium',
    headless: true,
    trace: 'retain-on-failure',
    launchOptions: {
      executablePath: edgeExecutablePath
    }
  },
  webServer: {
    command: 'dotnet run --project frontend/CineBase.Web/CineBase.Web.csproj --no-launch-profile --urls http://localhost:5001',
    cwd: repoRoot,
    url: 'http://localhost:5001',
    reuseExistingServer: true,
    stdout: 'pipe',
    stderr: 'pipe',
    timeout: 120000
  }
};
