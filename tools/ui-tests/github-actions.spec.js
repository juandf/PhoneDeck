const { test, expect } = require('@playwright/test');

// The GitHub widget's pull request sheet: the checks of the latest commit, failed first, and, only with the widget's
// "actions" option on, Re-run failed, Approve (not on the user's own pull requests) and Merge, each run by a second tap.
// The demo answers like the agent: 403 while no widget allows actions.
const PAGES = (options) => [{ id: 'gh', title: 'GitHub', icon: '', enabled: true,
  widgets: [{ id: 'g', type: 'github', x: 0, y: 0, w: 12, h: 8, options }] }];

async function open(page, options, row) {
  await page.setViewportSize({ width: 1000, height: 800 }); // room for every row
  await page.goto('/panel/');
  await page.evaluate((pages) => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config') || 'null') || {};
    localStorage.setItem('pb-demo-config', JSON.stringify({ ...cfg, pages, rules: [], shortcuts: cfg.shortcuts || [] }));
  }, PAGES(options));
  await page.reload();
  await page.locator('.gh-pr', { hasText: row }).first().click();
  await expect(page.locator('.gh-sheet .gh-checks')).toBeVisible();
  return page.locator('.gh-sheet');
}

test('rows show the checks that passed and the review verdict in the panel language', async ({ page }) => {
  await page.setViewportSize({ width: 1000, height: 800 });
  await page.goto('/panel/');
  await page.evaluate((pages) => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config') || 'null') || {};
    localStorage.setItem('pb-demo-config', JSON.stringify({ ...cfg, display: { ...(cfg.display || {}), language: 'es' }, pages, rules: [], shortcuts: cfg.shortcuts || [] }));
  }, PAGES({}));
  await page.reload();
  const row = page.locator('.gh-pr', { hasText: 'cli#53' });
  await expect(row.locator('.gh-ck')).toHaveText('3/5');
  await expect(row.locator('.rv.CHANGES_REQUESTED')).toHaveText('Cambios');
  await expect(page.locator('.gh-pr', { hasText: 'infra#77' }).locator('.rv.CONFLICT')).toHaveText('Conflicto');
});

test('the sheet lists the failed checks first, without actions while the option is off', async ({ page }) => {
  const sheet = await open(page, {}, 'cli#53');
  await expect(sheet.locator('.gh-check').first()).toHaveClass(/failed/);
  await expect(sheet.locator('.gh-check.failed')).toHaveCount(2);
  await expect(sheet.locator('.gh-checks-sum')).toContainText('3 passed');
  await expect(sheet.locator('.gh-act')).toHaveCount(0);
  await expect(sheet.locator('.session-note')).toContainText('Let the phone approve');
});

test('a review request offers re-run, approve and merge; the second tap runs it', async ({ page }) => {
  const sheet = await open(page, { actions: true }, 'api#412');
  await expect(sheet.locator('.gh-act.approve')).toBeVisible();
  await expect(sheet.locator('.gh-act.rerun')).toHaveCount(0); // nothing failed
  await sheet.locator('.gh-act.approve').click();
  await expect(sheet.locator('.gh-act.approve')).toHaveClass(/armed/);
  await expect(page.locator('#toast')).not.toContainText('Approved');
  await sheet.locator('.gh-act.approve').click();
  await expect(page.locator('#toast')).toContainText('Approved');
});

test('my own pull request has no approve, and re-runs its failed checks', async ({ page }) => {
  const sheet = await open(page, { actions: true }, 'cli#53');
  await expect(sheet.locator('.gh-act.approve')).toHaveCount(0);
  await sheet.locator('.gh-act.rerun').click();
  await sheet.locator('.gh-act.rerun').click();
  await expect(page.locator('#toast')).toContainText('Re-running');
});

test('a merge closes the sheet; a conflicting pull request cannot be merged', async ({ page }) => {
  let sheet = await open(page, { actions: true }, 'infra#77');
  await expect(sheet.locator('.gh-pill.bad')).toContainText('Has conflicts');
  await expect(sheet.locator('.gh-act.merge')).toBeDisabled();
  await page.keyboard.press('Escape');
  await page.locator('.gh-pr', { hasText: 'api#409' }).click();
  sheet = page.locator('.gh-sheet');
  await sheet.locator('.gh-act.merge').click();
  await sheet.locator('.gh-act.merge').click();
  await expect(page.locator('.gh-sheet')).toHaveCount(0);
  await expect(page.locator('#toast')).toContainText('Merged');
});
