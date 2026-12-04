import { test, expect } from '@playwright/test';
import { RSGO, signOut } from './helpers/sso';
import { AUTHORITY, PASSWORD, USERNAME, signInAtProvider, variable } from './helpers/liveAmsIdentity';

/**
 * The setup wizard with the built-in template "ams.identity" against a REAL ams.identity: the
 * first administrator enters the tenant address and an account that may manage deployments,
 * ReadyStackGo registers itself at the tenant, the test user signs in there and becomes the
 * first administrator, and the login page signs in through the same provider. Never part of a
 * CI run: skipped unless all variables below are set. Run it with scripts/live-ams-identity.sh
 * on a fresh installation.
 *
 *   RSGO_LIVE_AMS_IDENTITY_AUTHORITY          OpenID Connect address of the tenant
 *   RSGO_LIVE_AMS_IDENTITY_ADMIN_USERNAME     account with the right ManageDeployments
 *   RSGO_LIVE_AMS_IDENTITY_ADMIN_PASSWORD     its password
 *   RSGO_LIVE_AMS_IDENTITY_USERNAME           user who signs in and becomes the first administrator
 *   RSGO_LIVE_AMS_IDENTITY_PASSWORD           its password
 *   RSGO_LIVE_AMS_IDENTITY_REGISTRATION_NAME  optional; default: the suggestion (localhost-<port>)
 *
 * The run leaves the deployment rsgo:<registration name> at the tenant; a second run from the
 * same address renews it.
 */

const ADMIN_USERNAME = variable('RSGO_LIVE_AMS_IDENTITY_ADMIN_USERNAME');
const ADMIN_PASSWORD = variable('RSGO_LIVE_AMS_IDENTITY_ADMIN_PASSWORD');
const REGISTRATION_NAME = variable('RSGO_LIVE_AMS_IDENTITY_REGISTRATION_NAME');

const configured = [AUTHORITY, ADMIN_USERNAME, ADMIN_PASSWORD, USERNAME, PASSWORD].every(Boolean);

test.describe.configure({ mode: 'serial' });

test.describe('Setup wizard with a real ams.identity', () => {
  test.skip(
    !configured,
    'Set RSGO_LIVE_AMS_IDENTITY_AUTHORITY, _ADMIN_USERNAME, _ADMIN_PASSWORD, _USERNAME and _PASSWORD (scripts/live-ams-identity.sh).',
  );

  test('wizard: register at the tenant, sign in, the account becomes the first administrator', async ({ page }) => {
    await page.goto('/wizard');
    await page.getByTestId('sign-in-option-ams-identity').click();
    await page.getByRole('button', { name: /^Continue$/ }).click();
    await expect(page.getByRole('heading', { name: 'Connect with ams.identity' })).toBeVisible();
    await expect(page.getByTestId('sso-base-url')).toHaveValue(RSGO);

    await page.getByTestId('sso-authority').fill(AUTHORITY!);
    await page.getByTestId('sso-input-username').fill(ADMIN_USERNAME!);
    await page.getByTestId('sso-input-password').fill(ADMIN_PASSWORD!);
    if (REGISTRATION_NAME) await page.getByTestId('sso-input-registrationName').fill(REGISTRATION_NAME);

    // Registering leads straight to the sign-in at the tenant; an error stays on the card.
    await signInAtProvider(page, async () => {
      await page.getByTestId('sso-register').click();
      const error = page.getByTestId('sso-credentials-error');
      // Fail fast with the message of the registration instead of waiting for the provider's page.
      await Promise.race([
        page.waitForURL((url) => !url.href.startsWith(`${RSGO}/`), { timeout: 45_000 }),
        error.waitFor({ state: 'visible', timeout: 45_000 }).then(async () => {
          throw new Error(`The registration failed: ${await error.textContent()}`);
        }),
      ]);
    });

    await page.waitForURL((url) => url.href.startsWith(`${RSGO}/wizard`), { timeout: 60_000 });
    const signedIn = page.getByTestId('sso-signed-in');
    await expect(signedIn).toContainText('Signed in as');
    await expect(signedIn).toContainText('via ams.identity');
    console.log(`Wizard result: ${(await signedIn.textContent())?.replace(/\s+/g, ' ')}`);
  });

  test('login page: the administrator signs in through ams.identity', async ({ page }) => {
    await signOut(page);
    await signInAtProvider(page, () => page.getByTestId('sign-in-with-ams-identity').click());
    await page.waitForURL(
      (url) => url.href.startsWith(`${RSGO}/`) && !url.pathname.startsWith('/login') && !url.pathname.startsWith('/oidc-callback'),
      { timeout: 60_000 },
    );
    await expect(page).not.toHaveURL(/\/login/);
  });
});
