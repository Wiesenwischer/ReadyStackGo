import { expect, type Page } from '@playwright/test';
import { execFileSync } from 'child_process';
import * as fs from 'fs';
import * as path from 'path';
import { fileURLToPath } from 'url';

/**
 * Shared steps of the single sign-on browser tests (playwright.sso.config.ts): the container with
 * the test identity provider, started by scripts/sso-e2e.sh.
 */

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const REPO_ROOT = path.join(__dirname, '..', '..', '..', '..');

const DOCS_IMAGES = path.join(REPO_ROOT, 'src', 'ReadyStackGo.PublicWeb', 'public', 'images', 'docs');

/** The test identity provider as the test process reaches it (the browser uses http://test-idp:9090). */
export const IDP = 'http://localhost:9090';
/** Address of ReadyStackGo in the browser (scripts/sso-e2e.sh sets it when port 8080 is taken). */
export const RSGO = (process.env.E2E_BASE_URL || 'http://localhost:8080').replace(/\/+$/, '');
export const CONTAINER = process.env.RSGO_CONTAINER || 'rsgo-sso-e2e';
export const IDP_CONTAINER = process.env.RSGO_IDP_CONTAINER || 'rsgo-test-idp';

/** Stops or starts the test identity provider ("not reachable" cases, emergency access). */
export async function testIdp(action: 'stop' | 'start') {
  execFileSync('docker', [action, IDP_CONTAINER]);
  if (action === 'start') {
    await expect
      .poll(async () => {
        try {
          return (await fetch(`${IDP}/health`)).ok;
        } catch {
          return false;
        }
      }, { timeout: 30_000 })
      .toBe(true);
  }
}

/**
 * Emergency access: sets a local password with the command inside the container and returns its
 * output.
 */
export function setLocalPassword(username: string, password: string): string {
  return execFileSync('docker', ['exec', '-i', CONTAINER, 'rsgo', 'admin', 'set-password', username], {
    input: `${password}\n`,
  }).toString();
}

/**
 * `busy`: the page waits on a request on purpose (a running state), so the picture is taken
 * without waiting for the network to settle.
 */
export type ShotOptions = { docs?: string; dark?: boolean; busy?: boolean };

/**
 * Returns the screenshot function of a spec: pictures go to docs/plans/&lt;plan&gt;/bilder, with
 * `docs` also to the website and with `dark` a second time in the dark mode.
 */
export function screenshots(plan: string) {
  const directory = path.join(REPO_ROOT, 'docs', 'plans', plan, 'bilder');
  fs.mkdirSync(directory, { recursive: true });

  return async function shot(page: Page, name: string, options: ShotOptions = {}) {
    if (!options.busy) await page.waitForLoadState('networkidle');
    // Colour transitions (focus, error borders, theme) would otherwise be caught halfway.
    await page.addStyleTag({ content: '*, *::before, *::after { transition: none !important; }' });
    await page.screenshot({ path: path.join(directory, `${name}.png`), fullPage: true });
    if (options.docs) {
      await page.screenshot({ path: path.join(DOCS_IMAGES, options.docs), fullPage: false });
    }
    if (options.dark) {
      await page.emulateMedia({ colorScheme: 'dark' });
      await page.evaluate(() => {
        document.documentElement.dataset.mode = 'dark';
        document.documentElement.classList.add('dark');
      });
      await page.screenshot({ path: path.join(directory, `${name}-dunkel.png`), fullPage: true });
      await page.evaluate(() => {
        document.documentElement.dataset.mode = 'light';
        document.documentElement.classList.remove('dark');
      });
      await page.emulateMedia({ colorScheme: 'light' });
    }
  };
}

/** Calls the ReadyStackGo API with the token of the signed-in user. */
export async function api<T>(page: Page, method: string, url: string, body?: unknown): Promise<T> {
  return page.evaluate(
    async ({ method, url, body }) => {
      const token = localStorage.getItem('auth_token');
      const response = await fetch(url, {
        method,
        headers: {
          Authorization: `Bearer ${token}`,
          ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        },
        body: body !== undefined ? JSON.stringify(body) : undefined,
      });
      const text = await response.text();
      return (text ? JSON.parse(text) : undefined) as T;
    },
    { method, url, body },
  );
}

export async function signOut(page: Page) {
  // A fresh page is still on about:blank, which has no localStorage of the app.
  if (!page.url().startsWith('http')) await page.goto('/login');
  await page.evaluate(() => {
    localStorage.removeItem('auth_token');
    localStorage.removeItem('auth_user');
  });
  await page.goto('/login');
}

export async function signInWithPassword(page: Page, username: string, password: string) {
  await page.goto('/login');
  await page.getByPlaceholder('admin@example.com').fill(username);
  await page.getByPlaceholder('Enter your password').fill(password);
  await page.getByRole('button', { name: /^Sign in$/ }).click();
  await page.waitForURL((url) => !url.pathname.startsWith('/login'), { timeout: 15000 });
}

/** Picks a test user on the sign-in page of the test identity provider. */
export async function pickTestUser(page: Page, name: string) {
  await expect(page.getByRole('heading', { name: 'Sign in to the test identity provider' })).toBeVisible();
  await page.getByRole('button', { name: `Sign in as ${name}` }).click();
}
