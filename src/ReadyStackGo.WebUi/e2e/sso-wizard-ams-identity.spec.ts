import { test, expect } from '@playwright/test';
import { IDP, RSGO, api, pickTestUser, screenshots, setLocalPassword, signInWithPassword, signOut } from './helpers/sso';

/**
 * Setup wizard with the built-in template "ams.identity" against the test identity provider
 * (design docs/specs/registrierung-mit-zugangsdaten/entwurf, section 4). Runs only with
 * playwright.sso.config.ts on a fresh installation of its own (scripts/sso-e2e.sh runs this
 * project first, then resets the stack for the WYSCH projects): the first administrator enters
 * the tenant address and an account that may manage deployments, ReadyStackGo registers itself
 * at the management API of the provider, the sign-in creates the administrator, and the login
 * page signs in through the same provider afterwards.
 */

const shot = screenshots('registrierung-mit-zugangsdaten');

/** The tenant of the test identity provider, as the container and the browser reach it. */
const TENANT = 'http://test-idp:9090/identity/main/oidc';

test.describe.configure({ mode: 'serial' });

test.describe('Setup wizard with ams.identity (test identity provider)', () => {
  test('wizard: register with an account, sign in, the account becomes the first administrator', async ({ page }) => {
    await page.goto('/wizard');
    await expect(page.getByRole('heading', { name: 'How do you want to sign in?' })).toBeVisible();
    await expect(page.getByTestId('sign-in-option-ams-identity')).toContainText('Registers itself with an account you enter once.');

    await page.getByTestId('sign-in-option-ams-identity').click();
    await shot(page, 'wizard-anmeldeart-ams-identity');
    await page.getByRole('button', { name: /^Continue$/ }).click();

    await expect(page.getByRole('heading', { name: 'Connect with ams.identity' })).toBeVisible();
    await expect(page.getByTestId('sso-base-url')).toHaveValue(RSGO);
    // The registration name follows the address of this installation.
    await expect(page.getByTestId('sso-input-registrationName')).toHaveValue(/^localhost-\d+$/);
    const register = page.getByTestId('sso-register');
    await expect(register).toBeDisabled();

    await page.getByTestId('sso-authority').fill(TENANT);
    await page.getByTestId('sso-input-username').fill('alex.admin');
    await page.getByTestId('sso-input-password').fill('wrong-password');
    await expect(register).toBeEnabled();

    // Wrong password: the kind's title, both fields marked, the password emptied, the form usable.
    await register.click();
    const error = page.getByTestId('sso-credentials-error');
    await expect(error).toContainText('ams.identity rejected the account name or password');
    await expect(page.getByTestId('sso-input-password')).toHaveValue('');
    await expect(page.getByTestId('sso-input-username')).toHaveValue('alex.admin');
    await expect(page.getByText('Check the account name.')).toBeVisible();
    await shot(page, 'wizard-ams-identity-fehler-zugangsdaten');

    // An account without the right to manage deployments.
    await page.getByTestId('sso-input-username').fill('victor.viewer');
    await page.getByTestId('sso-input-password').fill('victor-viewer-password');
    await register.click();
    await expect(error).toContainText('This account may not register clients');
    await expect(error).toContainText('use built-in sign-in now');
    await expect(page.getByText('This account may not manage deployments.')).toBeVisible();

    // The right account: the text under the replaced account name goes, the notice stays until
    // the next attempt; ReadyStackGo registers and sends the browser to the sign-in.
    await page.getByTestId('sso-input-username').fill('alex.admin');
    await expect(page.getByText('This account may not manage deployments.')).toHaveCount(0);
    await expect(error).toBeVisible();
    await page.getByTestId('sso-input-password').fill('alex-admin-password');
    await shot(page, 'wizard-ams-identity-registrieren');
    await page.getByTestId('sso-input-password').press('Enter');

    await pickTestUser(page, 'Alex Verified');
    await expect(page.getByTestId('sso-signed-in')).toContainText('Signed in as');
    await expect(page.getByTestId('sso-signed-in')).toContainText('via ams.identity');
    await expect(page.getByTestId('sso-signed-in')).toContainText('provider “ams-identity”, enabled');
    await shot(page, 'wizard-ams-identity-angemeldet');

    await page.getByRole('button', { name: /^Continue$/ }).click();
    await expect(page.getByRole('heading', { name: /Configure email/ })).toBeVisible();
    await page.getByRole('button', { name: 'Skip for now' }).click();
    await page.waitForURL(/\/onboarding/, { timeout: 15000 });
    await api(page, 'POST', '/api/organizations', { id: 'sso-org', name: 'SSO Org' });
    await api(page, 'POST', '/api/onboarding/dismiss', {});
  });

  test('login page: "Sign in with ams.identity" signs the administrator in again', async ({ page }) => {
    await page.goto('/');
    await signOut(page);
    await expect(page.getByTestId('sign-in-with-ams-identity')).toContainText('ams.identity');

    await page.getByTestId('sign-in-with-ams-identity').click();
    await pickTestUser(page, 'Alex Verified');
    await page.waitForURL((url) => !url.pathname.startsWith('/login') && !url.pathname.startsWith('/oidc-callback'));

    await page.goto('/profile');
    await expect(page.getByTestId('linked-ams-identity')).toBeVisible();
  });

  test('provider page: a client changed at ams.identity needs a Reconnect, which registers again with an account', async ({ page }) => {
    // The wizard registered rsgo:<registration name>:web; the name is suggested from the address.
    const registrationName = `localhost-${new URL(RSGO).port || '80'}`;
    const clientId = `rsgo:${registrationName}:web`;

    // The client gets a new secret at the provider: the next sign-in is rejected (invalid_client).
    const changed = await fetch(`${IDP}/test/clients/${encodeURIComponent(clientId)}/new-secret`, { method: 'POST' });
    expect(changed.status).toBe(204);
    await signOut(page);
    await page.getByTestId('sign-in-with-ams-identity').click();
    await pickTestUser(page, 'Alex Verified');
    await page.waitForURL(/\/login\?error=/);

    // The administrator has no local password yet: the emergency access gives one.
    expect(setLocalPassword('alex', 'AmsIdentity123')).toContain("local password set for user 'alex'");
    await signInWithPassword(page, 'alex', 'AmsIdentity123');

    await page.goto('/settings/oidc');
    const row = page.getByTestId('provider-ams-identity');
    await expect(row).toContainText('Reconnect needed');
    await expect(row).toContainText('the client was probably removed or changed');
    await expect(row.getByRole('button', { name: 'Reconnect' })).toBeVisible();

    await page.goto('/settings/oidc/providers/ams-identity');
    await expect(page.getByTestId('reconnect-needed')).toContainText('The client was probably removed or changed there');
    const connection = page.getByTestId('connection-card');
    await expect(connection).toContainText('Registered automatically by the ams.identity template');
    await expect(connection).toContainText(`as ${registrationName}`);
    await expect(connection).toContainText(clientId);
    await shot(page, 'sso-provider-ams-identity');

    // Reconnect: the same registration is renewed, its name is only readable.
    await page.getByTestId('provider-reconnect').click();
    const card = page.getByTestId('reconnect-card');
    await expect(card).toContainText('Register again at ams.identity');
    await expect(page.getByTestId('credentials-input-registrationName')).toHaveValue(registrationName);
    await expect(page.getByTestId('credentials-input-registrationName')).toHaveAttribute('readonly', '');
    await page.getByTestId('credentials-input-username').fill('alex.admin');
    await page.getByTestId('credentials-input-password').fill('alex-admin-password');
    await shot(page, 'sso-provider-ams-identity-reconnect', { dark: true, docs: 'sso-ams-identity-06-reconnect.png' });
    await page.getByTestId('credentials-register').click();

    // Not the only way in (local password): the new credentials are active right away.
    await expect(page.getByTestId('credentials-registered')).toContainText('Registered again at ams.identity');
    await expect(page.getByTestId('credentials-registered')).toContainText('active already');
    await expect(page.getByTestId('reconnect-needed')).toHaveCount(0);
    // A full-page picture of a scrolled page draws the fixed header in the middle.
    await page.evaluate(() => window.scrollTo(0, 0));
    await shot(page, 'sso-provider-ams-identity-neu-registriert');

    // The login page signs in through the provider again.
    await signOut(page);
    await page.getByTestId('sign-in-with-ams-identity').click();
    await pickTestUser(page, 'Alex Verified');
    await page.waitForURL((url) => !url.pathname.startsWith('/login') && !url.pathname.startsWith('/oidc-callback'));
  });
});
