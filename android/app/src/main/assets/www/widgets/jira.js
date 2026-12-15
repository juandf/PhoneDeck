import { api, h, haptic, shortDur, store, t, toast } from '../main.js';
import { W } from '../registry.js';
import { every } from './helpers.js';

// ---------------------------------------------------------------- Jira tasks
// The agent reads the user's open issues on each Jira Cloud site set up in Settings › Jira and keeps the last list; the
// widget reads it from /api/jira. A tap on an issue makes it the task in focus, which the Pomodoro widget shows; the
// Pomodoro moves it to in progress when a focus step starts on it, and offers to mark it done when the step ends. Status
// changes go through the agent (/api/jira/transition), only for issues in its list. Summaries are user text: shown with
// textContent (h), so markup in them stays literal.

const FOCUS_KEY = 'jira-focus';
const EVENT = 'phonebox-jira-focus';
const CHANGED = 'phonebox-jira-changed'; // a status changed: the lists read the agent's again

/** The task in focus: { site, key, summary, siteName, color, category } or null. */
export function jiraFocus() {
  const f = store.get(FOCUS_KEY, null);
  return f && typeof f === 'object' && typeof f.key === 'string' && typeof f.site === 'string' ? f : null;
}

export function setJiraFocus(f) {
  store.set(FOCUS_KEY, f || null);
  window.dispatchEvent(new CustomEvent(EVENT, { detail: f || null }));
}

/** Calls back on every change of the task in focus (any widget); returns the function that stops it. */
export function onJiraFocus(fn) {
  const handler = () => fn(jiraFocus());
  window.addEventListener(EVENT, handler);
  return () => window.removeEventListener(EVENT, handler);
}

/**
 * Moves an issue to "progress" or "done" through the agent. Resolves with the issue as Jira has it now, or null when it
 * could not (a toast says why).
 */
export async function jiraTransition(f, to) {
  try {
    const q = `site=${encodeURIComponent(f.site)}&key=${encodeURIComponent(f.key)}&to=${to}`;
    const r = await api('/jira/transition?' + q, 'POST', 25000);
    const issue = r?.issue || null;
    window.dispatchEvent(new CustomEvent(CHANGED));
    const cur = jiraFocus();
    if (issue && cur && cur.site === f.site && cur.key === f.key) setJiraFocus({ ...cur, category: issue.category, status: issue.status });
    return issue;
  } catch (e) {
    toast(e?.status === 404 ? t('w.jira.gone') : t('w.jira.moveFailed'), 'err', '🎯 ' + f.key, 4);
    return null;
  }
}

const ago = (ms) => (Date.now() - ms < 60_000 ? t('time.justNow') : t('time.ago', { dur: shortDur(Date.now() - ms) }));
const CAT = { indeterminate: 'progress', new: 'todo', done: 'done' };

W.jira = {
  needs: ['tick'],
  create(box, { o }) {
    let data = null, failed = false, lastKey = '', reading = null, busy = false, run = 0;
    const only = String(o.site || '').trim().toLowerCase();
    const load = () => {
      reading = reading || api('/jira', 'GET', 5000).then((r) => { data = r; failed = false; return true; }, () => { failed = true; return false; })
        .finally(() => { reading = null; });
      return reading;
    };
    const refresh = async () => {
      if (busy) return;
      haptic();
      const tap = ++run;
      busy = true;
      render();
      setTimeout(() => { if (tap === run) { busy = false; render(); } }, 30000);
      try {
        const r = await api('/jira/refresh', 'POST', 5000);
        if (r?.accepted) {
          for (let i = 0; i < 12 && tap === run && busy; i++) {
            await new Promise((ok) => setTimeout(ok, 2000));
            if (await load() && data?.snapshot?.checked !== r.checked) break;
          }
        }
      } catch (_) {}
      if (tap === run) { busy = false; render(); }
    };
    const button = h('button', 'sl-refresh', h('span', null, '↻'));
    button.type = 'button';
    button.addEventListener('click', refresh);
    const pick = (issue, site) => {
      haptic();
      const cur = jiraFocus();
      if (cur && cur.site === issue.site && cur.key === issue.key) { setJiraFocus(null); return; }
      setJiraFocus({ site: issue.site, key: issue.key, summary: issue.summary, siteName: site?.name || issue.site,
        color: site?.color || '', category: issue.category, status: issue.status });
    };
    const render = () => {
      const focus = jiraFocus();
      // the minute matters only to the "last update" line, shown after a failed read
      const key = JSON.stringify([data, failed, failed ? Math.floor(Date.now() / 60000) : 0, busy, focus?.site, focus?.key]);
      if (key === lastKey) return;
      lastKey = key;
      button.setAttribute('aria-label', t('w.jira.refresh'));
      button.disabled = busy;
      button.classList.toggle('busy', busy);
      const title = h('div', 'w-title', t('w.jira.title'));
      if (!data) { box.replaceChildren(h('div', 'empty', t(failed ? 'w.unavailable' : 'w.loading'))); return; }
      if (!data.enabled) { box.replaceChildren(title, h('div', 'empty', t('w.jira.turnOn'))); return; }
      const s = data.snapshot || {};
      const sites = (s.sites || []).filter((x) => !only || x.name.toLowerCase() === only || x.id.toLowerCase() === only);
      if (!sites.length) { box.replaceChildren(title, h('div', 'empty', t('w.jira.noSites'))); return; }
      const byId = new Map(sites.map((x) => [x.id, x]));
      // an issue just moved to done stays in the agent's list until its next search: not shown
      const issues = (s.issues || []).filter((i) => byId.has(i.site) && i.category !== 'done');
      const errors = sites.filter((x) => x.error).map((x) => h('div', 'st-error', `${x.name}: ${x.error}`));
      const loaded = sites.some((x) => x.updated);
      const rows = issues.map((i) => {
        const site = byId.get(i.site);
        const on = focus && focus.site === i.site && focus.key === i.key;
        const dot = h('span', 'jr-dot');
        dot.style.background = site.color;
        const line = h('span', 'sl-line', h('b', null, i.key), h('span', 'jr-sum', i.summary));
        line.dir = 'auto';
        const sub = h('small', 'sl-text', [sites.length > 1 ? site.name : null, i.status, i.priority].filter(Boolean).join(' · '));
        const row = h('button', 'sl-row jr-row' + (on ? ' on' : '') + ' jr-' + (CAT[i.category] || 'other'), dot, h('span', 'sl-info', line, sub),
          h('small', 'sl-time', on ? '🍅' : ''));
        row.type = 'button';
        row.setAttribute('aria-pressed', on ? 'true' : 'false');
        row.addEventListener('click', () => pick(i, site));
        return row;
      });
      const updated = Math.max(0, ...sites.map((x) => x.updated || 0));
      // a redraw keeps where the list was scrolled to
      const scrolled = box.querySelector('.st-list')?.scrollTop || 0;
      box.replaceChildren(...[
        h('div', 'st-head', title, button, h('span', 'st-count', t('w.jira.count', { count: issues.length }))),
        failed && updated ? h('div', 'st-error', t('w.jira.stale', { age: ago(updated) })) : null,
        ...errors,
        rows.length ? h('div', 'st-list', ...rows) : h('div', 'empty', loaded ? t('w.jira.none') : t('panel.connecting')),
      ].filter(Boolean));
      const list = box.querySelector('.st-list');
      if (list && scrolled) list.scrollTop = scrolled;
    };
    const stopFocus = onJiraFocus(() => render());
    const reload = () => { load().then(render); };
    window.addEventListener(CHANGED, reload);
    const stop = () => { stopFocus(); window.removeEventListener(CHANGED, reload); };
    const tick = every(30000, async () => { await load(); render(); });
    return {
      update: () => { tick(); render(); },
      destroy: () => { run++; stop(); },
    };
  },
};
