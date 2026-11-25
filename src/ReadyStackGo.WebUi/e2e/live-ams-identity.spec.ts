import { test, expect, type Page } from '@playwright/test';
import { randomBytes } from 'crypto';
import { RSGO, api, signInWithPassword, signOut } from './helpers/sso';

/**
 * Sign-in with the example template "ams.identity" against a REAL ams.identity (plan
 * docs/plans/ams-identity-anmeldung.md E9). Never part of a CI run: the suite is skipped unless
 * all variables below are set. Run it with scripts/live-ams-identity.sh, which starts a fresh
 * installation with the template mounted.
 *
 *   RSGO_LIVE_AMS_IDENTITY_AUTHORITY      OpenID Connect address of the tenant, https://host/identity/tenant/oidc
 *   RSGO_LIVE_AMS_IDENTITY_CLIENT_ID      client registered at ams.identity for this installation
 *   RSGO_LIVE_AMS_IDENTITY_CLIENT_SECRET  its secret
 *   RSGO_LIVE_AMS_IDENTITY_USERNAME       test user at ams.identity
 *   RSGO_LIVE_AMS_IDENTITY_PASSWORD       its password
 *   RSGO_LIVE_AMS_IDENTITY_EMAIL          its email address (the first administrator gets it, so the sign-in is matched)
 *
 * The client needs the redirect URI <address of ReadyStackGo>/api/auth/oidc/ams-identity/callback
 * and the scopes profile and email.
 *
 * The fields of the provider's sign-in page can be named with
 * RSGO_LIVE_AMS_IDENTITY_ACCOUNT_SELECTOR, _PASSWORD_SELECTOR, _SUBMIT_SELECTOR and, if a consent
 * page follows, _CONSENT_SELECTOR. The defaults fit a form with account name and password, on one
 * page or on two.
 *
 * The run prints which claims arrived and from which source (id token or UserInfo), without
 * their values. That settles the assumption the template is built on.
 */

const variable = (name: string) => process.env[name]?.trim() || undefined;

const AUTHORITY = variable('RSGO_LIVE_AMS_IDENTITY_AUTHORITY');
const CLIENT_ID = variable('RSGO_LIVE_AMS_IDENTITY_CLIENT_ID');
const CLIENT_SECRET = variable('RSGO_LIVE_AMS_IDENTITY_CLIENT_SECRET');
const USERNAME = variable('RSGO_LIVE_AMS_IDENTITY_USERNAME');
const PASSWORD = variable('RSGO_LIVE_AMS_IDENTITY_PASSWORD');
const EMAIL = variable('RSGO_LIVE_AMS_IDENTITY_EMAIL');

const ACCOUNT_SELECTOR =
  variable('RSGO_LIVE_AMS_IDENTITY_ACCOUNT_SELECTOR') ??
  'form input:not([type="password"]):not([type="hidden"]):not([type="checkbox"])';
const PASSWORD_SELECTOR = variable('RSGO_LIVE_AMS_IDENTITY_PASSWORD_SELECTOR') ?? 'input[type="password"]';
const SUBMIT_SELECTOR = variable('RSGO_LIVE_AMS_IDENTITY_SUBMIT_SELECTOR') ?? 'form button[type="submit"]';
const CONSENT_SELECTOR = variable('RSGO_LIVE_AMS_IDENTITY_CONSENT_SELECTOR');

const configured = [AUTHORITY, CLIENT_ID, CLIENT_SECRET, USERNAME, PASSWORD, EMAIL].every(Boolean);

const ADMIN = 'admin';
// Only this run knows the password of the first administrator.
const ADMIN_PASSWORD = `Live-${randomBytes(12).toString('hex')}-A1`;

const atReadyStackGo = (page: Page) => page.url().startsWith(`${RSGO}/`);

/**
 * Starts a sign-in with `start` and signs the test user in on the provider's page. The page of
 * the provider must load first; a session there may send the browser back by itself, then there
 * is nothing to fill in.
 */
async function signInAtProvider(page: Page, start: () => Promise<unknown>) {
  const account = page.locator(ACCOUNT_SELECTOR).first();
  const password = page.locator(PASSWORD_SELECTOR).first();

  await Promise.all([
    page.waitForURL((url) => !url.href.startsWith(`${RSGO}/`), { timeout: 45_000 }),
    start(),
  ]);
  await expect
    .poll(async () => atReadyStackGo(page) || (await account.isVisible()) || (await password.isVisible()), {
      timeout: 45_000,
      message: 'Neither the sign-in page of the provider nor a return to ReadyStackGo appeared. Check the client ID and the redirect URI at the provider.',
    })
    .toBe(true);
  if (atReadyStackGo(page)) return;

  // The password may be asked on the same page as the account name or on the next one.
  if (await account.isVisible()) {
    await account.fill(USERNAME!);
    if (!(await password.isVisible())) {
      await page.locator(SUBMIT_SELECTOR).first().click();
    }
  }
  await password.waitFor({ state: 'visible', timeout: 30_000 });
  await password.fill(PASSWORD!);
  await page.locator(SUBMIT_SELECTOR).first().click();

  if (CONSENT_SELECTOR) {
    const consent = page.locator(CONSENT_SELECTOR).first();
    await expect.poll(async () => atReadyStackGo(page) || (await consent.isVisible()), { timeout: 30_000 }).toBe(true);
    if (!atReadyStackGo(page)) await consent.click();
  }
}

/** The status ReadyStackGo shows for a claim of the test sign-in ("Verified", "Received", "Missing", ...). */
async function claimStatus(page: Page, claim: string) {
  const cells = page.getByTestId(`claim-${claim}`).locator('td');
  return ((await cells.last().textContent()) ?? '').trim();
}

test.describe.configure({ mode: 'serial' });

test.describe('Sign-in with a real ams.identity (example template)', () => {
  test.skip(
    !configured,
    'Set RSGO_LIVE_AMS_IDENTITY_AUTHORITY, _CLIENT_ID, _CLIENT_SECRET, _USERNAME, _PASSWORD and _EMAIL (scripts/live-ams-identity.sh).',
  );

  test.beforeAll(async ({ playwright }) => {
    // A fresh installation: the first administrator gets the email address of the test user.
    const api = await playwright.request.newContext({ baseURL: RSGO });
    const response = await api.post('/api/wizard/admin', {
      data: { username: ADMIN, email: EMAIL, password: ADMIN_PASSWORD },
    });
    expect(response.ok(), `The first administrator could not be created (${response.status()}). The test needs a fresh installation.`).toBeTruthy();

    // Finish onboarding through the API so the settings are reachable.
    const login = await api.post('/api/auth/login', { data: { username: ADMIN, password: ADMIN_PASSWORD } });
    expect(login.ok(), `The first administrator could not sign in (${login.status()}).`).toBeTruthy();
    const headers = { Authorization: `Bearer ${(await login.json()).token}` };
    expect((await api.post('/api/organizations', { headers, data: { id: 'live-sso', name: 'Live SSO' } })).ok()).toBeTruthy();
    expect((await api.post('/api/onboarding/dismiss', { headers, data: {} })).ok()).toBeTruthy();
    await api.dispose();
  });

  test('add provider with the template: checks and a test sign-in at ams.identity', async ({ page }) => {
    await signInWithPassword(page, ADMIN, ADMIN_PASSWORD);
    await page.goto('/settings/oidc/add');
    await page.getByTestId('template-ams-identity').click();
    await page.getByTestId('step-primary').click();

    // Provider address: discovery, issuer and endpoints of the real tenant.
    await page.getByTestId('authority').fill(AUTHORITY!);
    await page.getByTestId('step-primary').click();
    await expect(page.getByTestId('redirect-uri'), 'The discovery of the provider address must pass.').toHaveValue(
      `${RSGO}/api/auth/oidc/ams-identity/callback`,
    );
    await page.getByTestId('step-primary').click();

    await page.getByTestId('client-id').fill(CLIENT_ID!);
    await page.getByTestId('client-secret').fill(CLIENT_SECRET!);
    await page.getByTestId('step-primary').click();
    await expect(page.getByTestId('check-userinfo')).toHaveAttribute('data-result', 'passed');
    await expect(page.getByTestId('checks-failed')).toHaveCount(0);

    await signInAtProvider(page, () => page.getByTestId('run-test-sign-in').click());
    await page.waitForURL((url) => url.href.startsWith(`${RSGO}/`), { timeout: 60_000 });

    // What arrived and from where, without the values: the answer to the open questions of the
    // specification (does the id token carry the claims, or only UserInfo?).
    const result = page.getByTestId('test-result');
    await expect(result).toBeVisible();
    const claims: Record<string, string> = {};
    for (const claim of ['sub', 'email', 'preferred_username', 'name']) {
      claims[claim] = await claimStatus(page, claim);
    }
    const sessionId = new URL(page.url()).searchParams.get('session');
    const session = await api<{ testSignIn: { sources: Record<string, string | null> | null } }>(
      page, 'GET', `/api/settings/oidc/setup/${sessionId}`);
    const sources = session.testSignIn.sources;
    test.info().annotations.push({ type: 'claims of the test sign-in', description: JSON.stringify(claims) });
    test.info().annotations.push({ type: 'sources of the claims', description: JSON.stringify(sources) });
    console.log(`Claims of the test sign-in: ${JSON.stringify(claims)}`);
    console.log(`Sources of the claims (idToken or userInfo): ${JSON.stringify(sources)}`);

    expect(claims.email, 'ams.identity must deliver the email address (scope email, through the id token or UserInfo).').not.toBe('Missing');
    expect(
      claims.email,
      'ams.identity must report the email address as confirmed (email_verified). Without it ReadyStackGo matches nobody by email unless "Trust unverified email addresses" is switched on.',
    ).toBe('Verified');
    await expect(result).toContainText('These details are enough to sign in');

    await page.getByTestId('step-primary').click();
    await expect(page.getByTestId('enable-provider')).toBeEnabled();
    await page.getByTestId('step-primary').click();
    await page.waitForURL(/\/settings\/oidc\?saved=ams-identity/);
    await expect(page.getByTestId('provider-ams-identity')).toContainText('Enabled');
  });

  test('sign-in page: the test user signs in and works with the session of ReadyStackGo', async ({ page }) => {
    await signOut(page);
    await signInAtProvider(page, () => page.getByTestId('sign-in-with-ams-identity').click());
    await page.waitForURL(
      (url) => url.href.startsWith(`${RSGO}/`) && !url.pathname.startsWith('/login') && !url.pathname.startsWith('/oidc-callback'),
      { timeout: 60_000 },
    );

    // Matched through the confirmed email address to the administrator, which is now linked.
    await page.goto('/profile');
    await expect(page.getByTestId('linked-ams-identity')).toBeVisible();
  });

  test('emergency access: the local password still signs in', async ({ page }) => {
    await signInWithPassword(page, ADMIN, ADMIN_PASSWORD);

    await expect(page).not.toHaveURL(/\/login/);
  });
});
