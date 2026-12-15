// The Jira tasks widget and the Pomodoro's task in focus, against the web demo's /api/jira (two made-up sites).
const { test, expect } = require('@playwright/test');

async function show(page, { language = 'en', jiraOptions = {}, pomodoro = {}, h = 6 } = {}) {
  // the demo answers the API inside the page (a fetch mock), so the status changes are recorded there
  await page.addInitScript(() => {
    window.__jiraPosts = [];
    let inner = window.fetch;
    Object.defineProperty(window, 'fetch', {
      configurable: true,
      get: () => {
        const fallback = inner;
        return (input, init) => {
          const url = typeof input === 'string' ? input : input.url;
          if (init?.method === 'POST' && url.includes('/api/jira/transition')) window.__jiraPosts.push(url.slice(url.indexOf('?')));
          return fallback(input, init);
        };
      },
      set: (v) => { inner = v; },
    });
  });
  const posts = { get: () => page.evaluate(() => window.__jiraPosts) };
  await page.goto('/panel/');
  await page.evaluate(({ language, jiraOptions, pomodoro, h }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [], display: { language },
      pages: [{ id: 'one', title: 'One', widgets: [
        { id: 'j', type: 'jira', x: 0, y: 0, w: 7, h, options: jiraOptions },
        { id: 'p', type: 'pomodoro', x: 7, y: 0, w: 5, h: 6, options: pomodoro },
      ] }],
    }));
  }, { language, jiraOptions, pomodoro, h });
  await page.reload();
  await expect(page.locator('body')).not.toHaveClass(/\bnight\b/);
  return { jira: page.locator('.w-jira'), pomo: page.locator('.w-pomodoro'), posts };
}

test('the widget lists both sites in order, and a tap puts the issue on the Pomodoro', async ({ page }) => {
  const errors = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  const { jira, pomo } = await show(page);
  await expect(jira.locator('.st-count')).toHaveText('4 open');
  await expect(jira.locator('.jr-row b')).toHaveText(['ARM-212', 'AFF-87', 'AFF-91', 'ARM-230']);
  await expect(jira.locator('.jr-row').first().locator('.sl-text')).toContainText('Armi');
  await expect(pomo.locator('.pomo-task')).toBeHidden();

  await jira.locator('.jr-row', { hasText: 'AFF-87' }).click();
  await expect(jira.locator('.jr-row.on b')).toHaveText('AFF-87');
  await expect(pomo.locator('.pomo-task')).toBeVisible();
  await expect(pomo.locator('.pomo-task-text')).toHaveText('AFF-87 Login page fails on Safari 17');
  // a second tap on the same issue lets it go
  await jira.locator('.jr-row', { hasText: 'AFF-87' }).click();
  await expect(pomo.locator('.pomo-task')).toBeHidden();
  expect(errors).toEqual([]);
});

test('starting a focus step moves a task to do to in progress, once', async ({ page }) => {
  const { jira, pomo, posts } = await show(page);
  await jira.locator('.jr-row', { hasText: 'AFF-87' }).click();
  await pomo.locator('.pomo-btns .pb.main').click();
  await expect.poll(posts.get).toEqual(['?site=affinity&key=AFF-87&to=progress']);
  await expect(jira.locator('.jr-row.jr-progress b')).toContainText(['AFF-87']);
  // pause and start again: already in progress, nothing more is sent
  await pomo.locator('.pomo-btns .pb.main').click();
  await pomo.locator('.pomo-btns .pb.main').click();
  await page.waitForTimeout(300);
  expect(await posts.get()).toHaveLength(1);
});

test('done takes two taps, moves the issue to done and clears the task', async ({ page }) => {
  const { jira, pomo, posts } = await show(page, { language: 'es' });
  await jira.locator('.jr-row', { hasText: 'ARM-230' }).click();
  const done = pomo.locator('.pomo-task-btn').first();
  await done.click();
  await expect(done).toHaveText('¿Hecha?');
  expect(await posts.get()).toEqual([]);
  await done.click();
  await expect.poll(posts.get).toEqual(['?site=armi&key=ARM-230&to=done']);
  await expect(pomo.locator('.pomo-task')).toBeHidden();
  await expect(jira.locator('.jr-row b')).not.toContainText(['ARM-230']);
});

test('the Pomodoro option turns the task off, and a widget can show one site only', async ({ page }) => {
  const { jira, pomo } = await show(page, { jiraOptions: { site: 'armi' }, pomodoro: { jira: false } });
  await expect(jira.locator('.jr-row b')).toHaveText(['ARM-212', 'ARM-230']);
  await jira.locator('.jr-row').first().click();
  await expect(pomo.locator('.pomo-task')).toBeHidden();
});

test('a list taller than the widget scrolls inside it', async ({ page }) => {
  const { jira } = await show(page, { h: 2 });
  const list = jira.locator('.st-list');
  await expect(list.locator('.jr-row')).toHaveCount(4);
  const box = await jira.boundingBox();
  const sizes = await list.evaluate((el) => ({ scroll: el.scrollHeight, client: el.clientHeight }));
  expect(sizes.scroll).toBeGreaterThan(sizes.client);
  expect((await list.boundingBox()).height).toBeLessThanOrEqual(box.height);
  await list.evaluate((el) => { el.scrollTop = el.scrollHeight; });
  expect(await list.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
});

test('a redraw keeps the list where it was scrolled', async ({ page }) => {
  await page.clock.install();
  const { jira } = await show(page, { h: 2 });
  const list = jira.locator('.st-list');
  await expect(list.locator('.jr-row')).toHaveCount(4);
  await list.evaluate((el) => { el.scrollTop = el.scrollHeight; });
  const at = await list.evaluate((el) => el.scrollTop);
  expect(at).toBeGreaterThan(0);
  // new data (a refresh) and the next minutes redraw it
  await jira.locator('.sl-refresh').click();
  await page.clock.runFor(150_000);
  await expect(jira.locator('.sl-refresh')).not.toHaveClass(/busy/);
  expect(await jira.locator('.st-list').evaluate((el) => el.scrollTop)).toBe(at);
});
