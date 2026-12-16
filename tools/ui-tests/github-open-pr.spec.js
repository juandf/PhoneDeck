const { test, expect } = require('@playwright/test');

// A row of the GitHub widget opens that pull request's sheet; its "Open on GitHub" button opens the pull request on the
// phone through the Android app, which builds the address itself from the repository and number. Without the app (a
// panel in a browser) the sheet has no such button.
const PAGES = [{ id: 'gh', title: 'GitHub', icon: '', enabled: true, widgets: [{ id: 'g', type: 'github', x: 0, y: 0, w: 12, h: 8 }] }];

async function open(page, withApp) {
  if (withApp) {
    await page.addInitScript(() => {
      window.__opened = [];
      window.Android = {
        openGitHubPullRequest: (key, repo, number) => { window.__opened.push([repo, number]); return true; },
        haptic: () => {},
      };
    });
  }
  await page.goto('/panel/');
  await page.evaluate((pages) => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config') || 'null') || {};
    localStorage.setItem('pb-demo-config', JSON.stringify({ ...cfg, pages, rules: [], shortcuts: cfg.shortcuts || [] }));
  }, PAGES);
  await page.reload();
  await expect(page.locator('.gh-pr .rp').first()).toBeVisible();
}

test('tapping a review request opens its sheet, and the sheet opens it through the app', async ({ page }) => {
  await open(page, true);
  const row = page.locator('.gh-pr', { hasText: 'api#412' });
  await expect(row).toHaveClass(/\blink\b/);
  await row.click();
  const sheet = page.locator('.gh-sheet');
  await expect(sheet).toContainText('acme/api #412');
  await sheet.locator('.gh-act.open').click();
  expect(await page.evaluate(() => window.__opened)).toEqual([['acme/api', 412]]);
});

test('tapping one of my pull requests opens its sheet too', async ({ page }) => {
  await open(page, true);
  await page.locator('.gh-pr', { hasText: 'web#1281' }).click();
  await page.locator('.gh-sheet .gh-act.open').click();
  expect(await page.evaluate(() => window.__opened)).toEqual([['acme/web', 1281]]);
});

test('a pull request row can be opened from the keyboard, and Escape closes the sheet', async ({ page }) => {
  await open(page, true);
  const row = page.locator('.gh-pr', { hasText: 'api#412' });
  await expect(row).toHaveAttribute('role', 'button');
  await row.focus();
  await page.keyboard.press('Enter');
  await expect(page.locator('.gh-sheet')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.locator('.gh-sheet')).toHaveCount(0);
});

test('without the app the sheet has no Open on GitHub button', async ({ page }) => {
  await open(page, false);
  await page.locator('.gh-pr', { hasText: 'api#412' }).click();
  await expect(page.locator('.gh-sheet .gh-check')).toHaveCount(6);
  await expect(page.locator('.gh-sheet .gh-act.open')).toHaveCount(0);
});
