const fs = require('fs');
const path = require('path');

const repoRoot = path.resolve(__dirname, '..', '..');
const frontendRoot = path.resolve(repoRoot, 'frontend', 'CineBase.Web');
const outputDir = process.env.CINEBASE_PLAYWRIGHT_OUTPUT_DIR || path.resolve(frontendRoot, 'test-results');
const edgeExecutablePath = [
  process.env.CINEBASE_PLAYWRIGHT_EXECUTABLE_PATH,
  process.platform === 'win32' ? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe' : null
].find((candidate) => candidate && fs.existsSync(candidate));
const baseURL = process.env.CINEBASE_PLAYWRIGHT_BASE_URL || 'http://localhost:5101';
const useExternalServer = process.env.CINEBASE_USE_EXTERNAL_SERVER === 'true';

const webServer = useExternalServer
  ? undefined
  : {
      command: `dotnet run --project frontend/CineBase.Web/CineBase.Web.csproj --no-launch-profile --urls ${baseURL}`,
      cwd: repoRoot,
      url: baseURL,
      reuseExistingServer: false,
      stdout: 'pipe',
      stderr: 'pipe',
      timeout: 120000
    };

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
  outputDir,
  use: {
    baseURL,
    browserName: 'chromium',
    headless: true,
    trace: 'retain-on-failure',
    ...(edgeExecutablePath
      ? {
          launchOptions: {
            executablePath: edgeExecutablePath
          }
        }
      : {})
  },
  ...(webServer ? { webServer } : {})
};
