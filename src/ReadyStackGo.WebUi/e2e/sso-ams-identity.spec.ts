import { test, expect } from '@playwright/test';
import { IDP, RSGO, api, pickTestUser, screenshots, setLocalPassword, signInWithPassword, signOut, testIdp } from './helpers/sso';

/**
 * Sign-in with the built-in template "ams.identity" (plan docs/plans/ams-identity-anmeldung.md E8,
 * registration with credentials and its manual way out: docs/specs/registrierung-mit-zugangsdaten.md);
 * the provider is the second issuer of the test identity provider
 * (http://test-idp:9090/identity/main/oidc): no PAR, an id token with the subject only, email and
 * names at the UserInfo endpoint.
 *
 * Runs with playwright.sso.config.ts after sso-wysch.spec.ts, which leaves the administrator
 * "alex" (alex@example.com) and the test identity provider stopped. This spec starts the
 * provider again and gives the administrator its own local password.
 */

const shot = screenshots('ams-identity-anmeldung');
const shotCredentials = screenshots('registrierung-mit-zugangsdaten');

const AUTHORITY = 'http://test-idp:9090/identity/main/oidc';
const ADMIN = 'alex';
const ADMIN_PASSWORD = 'AmsIdentity123';

/** Delays every management call of the test identity provider (0 switches it off). */
async function managementDelay(milliseconds: number) {
  const response = await fetch(`${IDP}/test/management/delay/${milliseconds}`, { method: 'POST' });
  expect(response.status).toBe(204);
}

test.describe.configure({ mode: 'serial' });

test.describe('Single sign-on with the ams.identity template (test identity provider)', () => {
  test.beforeAll(async () => {
    await testIdp('start');
    expect(setLocalPassword(ADMIN, ADMIN_PASSWORD)).toContain(`local password set for user '${ADMIN}'`);
  });

  test.afterAll(async () => {
    // A failed test must not leave the provider slow for the next spec.
    await managementDelay(0).catch(() => undefined);
  });

  test('add provider: address of the tenant, checks with UserInfo, test sign-in, save', async ({ page }) => {
    await signInWithPassword(page, ADMIN, ADMIN_PASSWORD);
    await page.goto('/settings/oidc/add');

    // The built-in template sits between WYSCH and Generic OIDC.
    await expect(page.getByTestId('template-ams-identity')).toContainText('ams.identity');
    await page.getByTestId('template-ams-identity').click();
    await shot(page, 'vorlage', { docs: 'sso-ams-identity-01-template.png' });
    await page.getByTestId('step-primary').click();

    // Provider address: the base address of the tenant is the typical mistake.
    await expect(page.getByTestId('authority')).toHaveAttribute('placeholder', /\/identity\/main\/oidc$/);
    await page.getByTestId('authority').fill('http://test-idp:9090/identity/main');
    await page.getByTestId('step-primary').click();
    await expect(page.getByTestId('discovery-result')).toHaveAttribute('data-result', 'failed');
    await expect(page.getByTestId('discovery-result')).toContainText('Discovery document not found');
    await expect(page.getByText('It ends with /identity/<tenant>/oidc.')).toBeVisible();
    await shot(page, 'anbieter-adresse-fehler');
    await page.getByTestId('authority').fill(AUTHORITY);
    await shot(page, 'anbieter-adresse', { docs: 'sso-ams-identity-02-address.png' });
    await page.getByTestId('step-primary').click();

    // This installation: the suggested name and the redirect URI to register at the provider.
    await expect(page.getByTestId('provider-name')).toHaveValue('ams-identity');
    await expect(page.getByTestId('redirect-uri')).toHaveValue(`${RSGO}/api/auth/oidc/ams-identity/callback`);
    await shot(page, 'installation');
    await page.getByTestId('step-primary').click();

    // Register: the built-in template registers with an account. The name of another
    // installation and a wrong password are refused, then the manual way out takes client ID and
    // secret from the provider.
    const nameField = page.getByTestId('credentials-input-registrationName');
    await expect(nameField).toHaveValue(/^localhost-\d+$/);
    const suggested = await nameField.inputValue();
    await shotCredentials(page, 'sso-lauf-registrieren-leer', { docs: 'sso-ams-identity-03-register.png' });
    await page.getByTestId('credentials-input-username').fill('alex.admin');
    await page.getByTestId('credentials-input-password').fill('alex-admin-password');
    await nameField.fill('taken.example.com');
    await page.getByTestId('credentials-register').click();
    await expect(page.getByTestId('credentials-error')).toContainText('The name taken.example.com is already taken');
    await expect(page.getByText('Already registered by another installation.')).toBeVisible();
    // Other errors keep the input, the password included.
    await expect(page.getByTestId('credentials-input-password')).toHaveValue('alex-admin-password');
    await shotCredentials(page, 'sso-lauf-registrieren-fehler-name-vergeben');
    await nameField.fill(suggested);
    await expect(page.getByText('Already registered by another installation.')).toHaveCount(0);

    await page.getByTestId('credentials-input-password').fill('wrong-password');
    await page.getByTestId('credentials-register').click();
    await expect(page.getByTestId('credentials-error')).toContainText('ams.identity rejected the account name or password');
    await expect(page.getByTestId('credentials-input-password')).toHaveValue('');
    await shotCredentials(page, 'sso-lauf-registrieren-fehler-zugangsdaten');

    // The right account registers. The provider answers slowly for the picture of the running
    // state: the fields and the button are disabled, the way out is hidden.
    await managementDelay(2000);
    await page.getByTestId('credentials-input-password').fill('alex-admin-password');
    await page.getByTestId('credentials-register').click();
    await expect(page.getByTestId('credentials-register')).toHaveText('Registering…');
    await expect(page.getByTestId('credentials-register')).toBeDisabled();
    await expect(page.getByTestId('credentials-input-username')).toBeDisabled();
    await expect(page.getByTestId('credentials-manual')).toHaveCount(0);
    await expect(page.getByTestId('credentials-error')).toHaveCount(0);
    // "Back" stays, disabled (design 713:9076).
    await expect(page.getByRole('button', { name: 'Back', exact: true })).toBeDisabled();
    // A full-page picture of a scrolled page draws the fixed header in the middle.
    await page.evaluate(() => window.scrollTo(0, 0));
    await shotCredentials(page, 'sso-lauf-registrieren-laeuft', { busy: true });
    await expect(page.getByTestId('credentials-registered')).toContainText(`Registered as rsgo:${suggested}:web`);
    await managementDelay(0);
    await expect(page.getByRole('button', { name: 'Back', exact: true })).toBeEnabled();
    await page.evaluate(() => window.scrollTo(0, 0));
    await shotCredentials(page, 'sso-lauf-registriert');

    // "Register again" shows the form again; from there the manual way out.
    await page.getByTestId('register-again').click();
    await expect(page.getByTestId('credentials-register')).toHaveText('Register automatically');
    await expect(page.getByTestId('credentials-input-username')).toHaveValue('');

    // The manual way out and back to the registration with an account.
    await page.getByTestId('credentials-manual').click();
    await expect(page.getByTestId('client-id')).toBeVisible();
    await shotCredentials(page, 'sso-lauf-registrieren-von-hand');
    await page.getByTestId('credentials-automatic').click();
    await expect(page.getByTestId('credentials-register')).toBeVisible();
    await page.getByTestId('credentials-manual').click();
    await page.getByTestId('client-id').fill('rsgo-manual');
    await page.getByTestId('client-secret').fill('e2e-manual-secret');
    await page.getByTestId('step-primary').click();

    // Checks: the UserInfo endpoint the template needs is found; without PAR the client is
    // checked by the test sign-in.
    await expect(page.getByTestId('check-userinfo')).toHaveAttribute('data-result', 'passed');
    await expect(page.getByTestId('check-par')).toHaveAttribute('data-result', 'skipped');
    await expect(page.getByTestId('check-client')).toHaveAttribute('data-result', 'skipped');
    await expect(page.getByTestId('checks-failed')).toHaveCount(0);
    await shot(page, 'pruefungen');

    // Test sign-in: email, username and display name arrive through UserInfo.
    await page.getByTestId('run-test-sign-in').click();
    await pickTestUser(page, 'Alex Verified');
    await expect(page.getByTestId('test-result')).toContainText('These details are enough to sign in');
    await expect(page.getByTestId('claim-email')).toContainText('alex@example.com');
    await expect(page.getByTestId('claim-email')).toContainText('Verified');
    await expect(page.getByTestId('claim-preferred_username')).toContainText('alex');
    await expect(page.getByTestId('claim-name')).toContainText('Alex Verified');
    await shot(page, 'test-anmeldung', { docs: 'sso-ams-identity-04-test-sign-in.png', dark: true });

    // The API names the source of each claim: this provider delivers them at UserInfo.
    const sessionId = new URL(page.url()).searchParams.get('session');
    const session = await api<{ testSignIn: { sources: Record<string, string | null> } }>(
      page, 'GET', `/api/settings/oidc/setup/${sessionId}`);
    expect(session.testSignIn.sources).toEqual({
      email: 'userInfo', emailVerified: 'userInfo', username: 'userInfo', displayName: 'userInfo',
    });

    await page.getByTestId('step-primary').click();
    await expect(page.getByTestId('enable-provider')).toBeEnabled();
    await shot(page, 'speichern');
    await page.getByTestId('step-primary').click();
    await page.waitForURL(/\/settings\/oidc\?saved=ams-identity/);
    await expect(page.getByTestId('provider-ams-identity')).toContainText('Enabled');
    await expect(page.getByTestId('provider-ams-identity')).toContainText('ams.identity');
    await shot(page, 'liste');
  });

  test('sign-in page: "Sign in with ams.identity" signs the administrator in', async ({ page }) => {
    await signOut(page);
    await expect(page.getByTestId('sign-in-with-ams-identity')).toContainText('ams.identity');
    await shot(page, 'anmeldeseite', { docs: 'sso-ams-identity-05-login.png' });

    await page.getByTestId('sign-in-with-ams-identity').click();
    await pickTestUser(page, 'Alex Verified');
    await page.waitForURL((url) => !url.pathname.startsWith('/login') && !url.pathname.startsWith('/oidc-callback'));

    // Matched through the confirmed email address to the existing account, which is now linked.
    await page.goto('/profile');
    await expect(page.getByTestId('linked-ams-identity')).toBeVisible();
    await expect(page.getByTestId('connected-accounts')).toContainText('ams.identity');
    await shot(page, 'profil');
  });

  test('sign-in page: an unconfirmed email address is not matched', async ({ page }) => {
    await signOut(page);
    await page.getByTestId('sign-in-with-ams-identity').click();
    await pickTestUser(page, 'Uma Unverified');

    await page.waitForURL(/\/login\?error=/);
    await expect(page.getByRole('alert')).toContainText('not confirmed');
  });

  test('emergency access: the local password still signs in while the provider is down', async ({ page }) => {
    await testIdp('stop');

    await signInWithPassword(page, ADMIN, ADMIN_PASSWORD);

    await expect(page).not.toHaveURL(/\/login/);
  });
});
