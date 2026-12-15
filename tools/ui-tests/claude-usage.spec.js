const { test, expect } = require('@playwright/test');

// The Claude usage widget lists each running Claude Code session with its tokens and a bar of what fills its context;
// a tap opens the full breakdown (the context split, each sub-agent). The session details of a Claude Code session show
// the same breakdown above the conversation.

async function load(page, widgets, size = { width: 1280, height: 800 }) {
  await page.setViewportSize(size);
  await page.goto('/panel/style.css');
  await page.evaluate((ws) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [], display: { idleReturnSec: 0 },
      pages: [{ id: 'u', title: 'Usage', widgets: ws }] }));
  }, widgets);
  await page.goto('/panel/');
}

test('the widget shows one card per Claude Code session, the busiest first, and opens its breakdown', async ({ page }) => {
  await load(page, [{ id: 'cu', type: 'claudeusage', x: 0, y: 0, w: 12, h: 6 }]);
  const cards = page.locator('.cu-card');
  await expect(cards).toHaveCount(5);
  await expect(cards.first().locator('.cu-title')).toHaveText('api-gateway');
  await expect(cards.first().locator('.cu-seg').first()).toBeVisible();
  await expect(cards.first()).toContainText('2 agents running');
  if (process.env.SHOTS) await page.screenshot({ path: process.env.SHOTS + '/widget.png' });
  await cards.first().click();
  const panel = page.locator('.session-panel');
  await expect(panel.locator('.cu-row')).toContainText(['System prompt and tools (incl. MCP)']);
  await expect(panel.locator('.cu-row', { hasText: 'Results: MCP github › get_pull_request' })).toHaveCount(1);
  await expect(panel.locator('.cu-row.free')).toContainText('Free space');
  await expect(panel.locator('.cu-agent')).toHaveCount(3);
  await expect(panel.locator('.cu-agent.on')).toHaveCount(2);
  await expect(panel.locator('.cu-agent').first()).toContainText('general-purpose');
  if (process.env.SHOTS) await page.screenshot({ path: process.env.SHOTS + '/detail.png', fullPage: true });
});

test('the session details of a Claude Code session show its usage above the conversation', async ({ page }) => {
  await load(page, [{ id: 's', type: 'sessions', x: 0, y: 0, w: 12, h: 6, options: { layout: 'list' } }]);
  const row = page.locator('.sess', { hasText: 'blog-engine' });
  await expect(row).toContainText('ctx 81%');
  await row.click();
  const panel = page.locator('.session-panel');
  await expect(panel.locator('.cu-row', { hasText: 'Compaction summary' })).toHaveCount(1);
  await expect(panel).toContainText('Compacted 2× in this session.');
  await expect(panel.locator('.cu-agent')).toHaveCount(1);
  await expect(panel.locator('.conv-h', { hasText: 'Recent steps' })).toHaveCount(1);
});

test('the quota card for Claude lists the running Claude Code sessions with their tokens', async ({ page }) => {
  await load(page, [{ id: 'q', type: 'quotas', x: 0, y: 0, w: 12, h: 6, options: { providers: ['claude'] } }], { width: 1280, height: 600 });
  const rows = page.locator('.q-claude-sessions .q-sess');
  await expect(rows).toHaveCount(4);
  await expect(rows.first()).toContainText('api-gateway');
  if (process.env.SHOTS) await page.screenshot({ path: process.env.SHOTS + '/quotas.png' });
  await rows.first().click();
  await expect(page.locator('.session-panel .cu-agent')).toHaveCount(3);
});

test('a short quota widget switches to bars, with the Claude Code sessions beside the limits', async ({ page }) => {
  await load(page, [{ id: 'q', type: 'quotas', x: 0, y: 0, w: 12, h: 2, options: { providers: ['claude'] } }], { width: 1280, height: 600 });
  await expect(page.locator('.q-bars')).toHaveCount(1);
  await expect(page.locator('.qb-row')).toHaveCount(3);
  await expect(page.locator('.qb-sessions .q-sess').first()).toContainText('api-gateway');
  await expect(page.locator('.q-dial')).toHaveCount(0);
  if (process.env.SHOTS) await page.locator('.w-quotas').screenshot({ path: process.env.SHOTS + '/quotas-bars.png' });
});

test('layout: rings keeps the rings in a short widget', async ({ page }) => {
  await load(page, [{ id: 'q', type: 'quotas', x: 0, y: 0, w: 12, h: 3, options: { providers: ['claude'], layout: 'rings' } }], { width: 1280, height: 600 });
  await expect(page.locator('.q-dial')).toHaveCount(3);
  await expect(page.locator('.q-bars')).toHaveCount(0);
});
