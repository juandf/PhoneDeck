// The session controls in a Claude Code session's details (Settings › Claude Code › Control running sessions from the
// phone): a message is queued for the end of the turn, the buttons reach the agent, and Stop needs a second tap.
const { test, expect } = require('@playwright/test');

async function open(page) {
  await page.goto('/panel/style.css');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false },
      pages: [{ id: 'test', title: 'Test', enabled: true, widgets: [{ id: 'test', type: 'sessions', x: 0, y: 0, w: 12, h: 6, options: {} }] }], shortcuts: [] }));
  });
  await page.goto('/panel/');
  await expect(page.locator('.w').first()).toBeVisible();
  await page.evaluate(async () => {
    const { D, emit } = await import('/panel/main.js');
    D.work = { sessions: [{ id: 'claude:t1', tool: 'claude', name: 'shop', project: 'shop', status: 'busy', since: Date.now() - 60_000, startedAt: Date.now() - 3600_000 }],
      github: { user: null, notifications: 0, reviewRequests: [], myPrs: [], error: null } };
    emit('work');
  });
  await page.locator('button.sess').click();
  return page.getByRole('dialog');
}

test('a message is queued for the end of the turn and can be cleared', async ({ page }) => {
  const dialog = await open(page);
  await expect(dialog.locator('.ctl-row .ctl-btn')).toHaveCount(4);
  await dialog.locator('.ctl-text').fill('Also run the tests');
  await dialog.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(dialog.locator('.ctl-queue .conv-msg')).toHaveText('Also run the tests');
  await dialog.locator('.ctl-queue').getByRole('button', { name: 'Clear' }).click();
  await expect(dialog.locator('.ctl-queue .conv-msg')).toHaveCount(0);
});

test('stop asks for a second tap before it reaches the computer', async ({ page }) => {
  const dialog = await open(page);
  const stop = dialog.getByRole('button', { name: 'Stop session' });
  await stop.click();
  await expect(dialog.getByRole('button', { name: 'Tap again to stop' })).toBeVisible();
  await dialog.getByRole('button', { name: 'Tap again to stop' }).click();
  await expect(dialog.getByRole('button', { name: 'Stop session' })).toBeVisible();
});

test('every language has the session control words', async ({ page }) => {
  await page.goto('/panel/');
  const missing = await page.evaluate(async () => {
    // the pack on its own, read into a stand-in window: the panel merges it away once loaded
    const src = await (await fetch('/panel/locale-zz-claudesessions.js')).text();
    const win = {};
    new Function('window', src)(win);
    const data = win.PhoneBoxLocaleData;
    const out = [];
    for (const [lang, pack] of Object.entries(data)) {
      if (!pack.strings || !pack.strings['s.claude.sessionActions']) out.push(lang + ': s.claude.sessionActions');
      if (lang === 'en') continue;
      for (const [w, text] of Object.entries(data.es.panel))
        if (!pack.panel || !pack.panel[w] || (w.includes('{n}') && !pack.panel[w].includes('{n}'))) out.push(lang + ': ' + w);
    }
    return Object.keys(data).length >= 24 ? out : ['only ' + Object.keys(data).length + ' languages'];
  });
  expect(missing).toEqual([]);
});
