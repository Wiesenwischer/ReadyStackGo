import { defineConfig, devices } from '@playwright/test';

/**
 * Browser tests against real identity providers (e2e/live-*.spec.ts, scripts/live-ams-identity.sh).
 * Never part of a CI run; each spec skips itself unless its environment variables are set.
 * No trace and no video: they would record the password of the test user.
 */
export default defineConfig({
  testDir: './e2e',
  testMatch: ['**/live-*.spec.ts'],
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: 0,
  reporter: 'list',
  timeout: 5 * 60 * 1000,
  expect: { timeout: 15 * 1000 },
  use: {
    baseURL: process.env.E2E_BASE_URL || 'http://localhost:8080',
    trace: 'off',
    video: 'off',
    screenshot: 'off',
    actionTimeout: 20 * 1000,
    navigationTimeout: 30 * 1000,
    // A provider with a certificate of an internal authority; the ReadyStackGo container must trust it itself.
    ignoreHTTPSErrors: process.env.RSGO_LIVE_IGNORE_HTTPS_ERRORS === '1',
  },
  // Each project needs a fresh installation of its own; scripts/live-ams-identity.sh runs them one by one.
  projects: [
    {
      name: 'live-wizard',
      testMatch: ['**/live-wizard-ams-identity.spec.ts'],
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
    },
    {
      name: 'live',
      testMatch: ['**/live-ams-identity.spec.ts'],
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
    },
  ],
});
