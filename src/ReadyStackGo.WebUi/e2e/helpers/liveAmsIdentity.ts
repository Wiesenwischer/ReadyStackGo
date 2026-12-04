import { expect, type Page } from '@playwright/test';
import { RSGO } from './sso';

/**
 * Shared parts of the browser tests against a REAL ams.identity (e2e/live-*.spec.ts,
 * scripts/live-ams-identity.sh): the variables and the sign-in on the provider's page.
 *
 * The fields of the provider's sign-in page can be named with
 * RSGO_LIVE_AMS_IDENTITY_ACCOUNT_SELECTOR, _PASSWORD_SELECTOR, _SUBMIT_SELECTOR and, if a consent
 * page follows, _CONSENT_SELECTOR. The defaults fit a form with account name and password, on one
 * page or on two.
 */

export const variable = (name: string) => process.env[name]?.trim() || undefined;

export const AUTHORITY = variable('RSGO_LIVE_AMS_IDENTITY_AUTHORITY');
export const USERNAME = variable('RSGO_LIVE_AMS_IDENTITY_USERNAME');
export const PASSWORD = variable('RSGO_LIVE_AMS_IDENTITY_PASSWORD');

const ACCOUNT_SELECTOR =
  variable('RSGO_LIVE_AMS_IDENTITY_ACCOUNT_SELECTOR') ??
  'form input:not([type="password"]):not([type="hidden"]):not([type="checkbox"])';
const PASSWORD_SELECTOR = variable('RSGO_LIVE_AMS_IDENTITY_PASSWORD_SELECTOR') ?? 'input[type="password"]';
const SUBMIT_SELECTOR = variable('RSGO_LIVE_AMS_IDENTITY_SUBMIT_SELECTOR') ?? 'form button[type="submit"]';
const CONSENT_SELECTOR = variable('RSGO_LIVE_AMS_IDENTITY_CONSENT_SELECTOR');

export const atReadyStackGo = (page: Page) => page.url().startsWith(`${RSGO}/`);

/**
 * Starts a sign-in with `start` and signs the test user in on the provider's page. The page of
 * the provider must load first; a session there may send the browser back by itself, then there
 * is nothing to fill in.
 */
export async function signInAtProvider(page: Page, start: () => Promise<unknown>) {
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
