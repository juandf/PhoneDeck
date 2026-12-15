import { D, api, h, haptic, icon, shortDur, t, tp, tpv } from '../main.js';
import { W } from '../registry.js';

// ---------------------------------------------------------------- Claude usage: tokens per session and per sub-agent,
// and what fills each session's context. The agent reads them from Claude Code's own transcripts (numbers, tool names
// and sub-agent types only) and answers /api/work/usage?id=… for one running session. The context total is what the
// last API call sent, so it is exact; how it splits between the system prompt, memory, messages and each tool's
// results is an estimate from the size of the text in the transcript.

export const fmtTokens = (n) => n == null ? '—' : n >= 1e6 ? (n / 1e6).toFixed(n >= 1e7 ? 0 : 1) + 'M' : n >= 1e3 ? (n / 1e3).toFixed(n >= 1e5 ? 0 : 1) + 'k' : String(n);
const pct = (n, of) => of > 0 ? Math.round((n / of) * 100) : 0;

const KIND_COLOR = {
  system: '#8b5cf6', memory: '#f59e0b', reminders: '#94a3b8', summary: '#14b8a6', user: '#3b82f6', assistant: '#d97757',
  thinking: '#ec4899', toolCalls: '#84cc16', images: '#f43f5e',
};
const TOOL_COLORS = ['#22c55e', '#06b6d4', '#eab308', '#f97316', '#6366f1', '#10b981'];
const KIND_LABEL = {
  system: 'System prompt and tools (incl. MCP)', memory: 'Memory files (CLAUDE.md)', reminders: 'System reminders and attachments',
  summary: 'Compaction summary', user: 'Your messages', assistant: "Claude's replies", thinking: 'Thinking',
  toolCalls: 'Tool calls', images: 'Images', free: 'Free space',
};

/** A tool's name as people read it: mcp__server__tool becomes "server › tool". */
export const toolLabel = (n) => n && n.startsWith('mcp__') ? 'MCP ' + n.slice(5).replace(/__/g, ' › ') : n;

/** The context parts with a colour and a label each, the free space last. */
export function contextParts(u) {
  let tool = 0;
  return (u.parts || []).map((p) => {
    const color = p.kind === 'free' ? 'transparent' : p.kind === 'toolResults' ? (p.name ? TOOL_COLORS[tool++ % TOOL_COLORS.length] : '#64748b') : KIND_COLOR[p.kind] || '#64748b';
    const label = p.kind === 'toolResults' ? (p.name ? tpv('Results: {tool}', { tool: toolLabel(p.name) }) : tp('Other tool results')) : tp(KIND_LABEL[p.kind] || p.kind);
    return { ...p, color, label };
  });
}

/** A bar split by what fills the context, as wide as the whole window. */
export function contextBar(u, cls = '') {
  const bar = h('div', 'cu-bar ' + cls);
  const window = u.contextWindow || 1;
  for (const p of contextParts(u)) {
    if (p.kind === 'free' || !p.tokens) continue;
    const seg = h('span', 'cu-seg');
    seg.style.width = Math.max(0.4, (p.tokens / window) * 100) + '%';
    seg.style.background = p.color;
    seg.title = `${p.label}: ${fmtTokens(p.tokens)}`;
    bar.append(seg);
  }
  return bar;
}

const contextLine = (u) => u.context == null ? tp('No API call yet')
  : tpv('{used} of {max} ({pct}%)', { used: fmtTokens(u.context), max: fmtTokens(u.contextWindow), pct: pct(u.context, u.contextWindow) });

/** The whole usage of one session: totals, the context split and the sub-agents. */
export function usageView(u) {
  const box = h('div', 'cu-view');
  const main = u.main || {}, agents = u.agents || {};
  const cell = (label, value, sub) => h('div', 'session-cell', h('span', null, tp(label)), h('strong', null, value), sub ? h('small', 'cu-sub', sub) : null);
  box.append(h('div', 'session-grid cu-totals',
    cell('Total tokens', fmtTokens(u.total), (u.subAgents || []).length ? tpv('{main} session · {agents} agents', { main: fmtTokens(main.total), agents: fmtTokens(agents.total) }) : null),
    cell('Output', fmtTokens((main.output || 0) + (agents.output || 0))),
    cell('Cache read', fmtTokens((main.cacheRead || 0) + (agents.cacheRead || 0))),
    cell('Cache write', fmtTokens((main.cacheWrite || 0) + (agents.cacheWrite || 0)), tpv('{n} calls', { n: u.requests || 0 }))));

  box.append(h('div', 'conv-h', tp('Context'), h('span', 'cu-h-r', contextLine(u))));
  if (u.context != null) {
    box.append(contextBar(u, 'big'));
    const legend = h('div', 'cu-legend');
    for (const p of contextParts(u)) {
      if (!p.tokens) continue;
      legend.append(h('div', 'cu-row' + (p.kind === 'free' ? ' free' : ''),
        h('span', 'cu-dot', ''), h('span', 'cu-name', p.label), h('span', 'cu-tok', fmtTokens(p.tokens)), h('span', 'cu-pct', pct(p.tokens, u.contextWindow) + '%')));
      legend.lastChild.firstChild.style.background = p.color;
    }
    box.append(legend);
    box.append(h('p', 'session-note', (u.compactions ? tpv('Compacted {n}× in this session. ', { n: u.compactions }) : '')
      + tp('The total is what the last call sent; the split is estimated from the text in the transcript.')));
  }

  const subs = [...(u.subAgents || [])].sort((a, b) => (b.running - a.running) || ((b.tokens?.total || 0) - (a.tokens?.total || 0)));
  box.append(h('div', 'conv-h', tp('Sub-agents'), h('span', 'cu-h-r', subs.length ? tpv('{n} running', { n: subs.filter((a) => a.running).length }) : '')));
  if (!subs.length) box.append(h('p', 'session-note', tp('This session has not started any sub-agent.')));
  else {
    const max = Math.max(...subs.map((a) => a.tokens?.total || 0), 1);
    for (const a of subs) {
      const fill = h('span', 'cu-afill');
      fill.style.width = Math.max(1, ((a.tokens?.total || 0) / max) * 100) + '%';
      box.append(h('div', 'cu-agent' + (a.running ? ' on' : ''),
        h('div', 'cu-ahead', h('span', 'cu-adot'), h('span', 'cu-atype', a.type), a.description ? h('span', 'cu-adesc', a.description) : null,
          h('strong', 'cu-atok', fmtTokens(a.tokens?.total))),
        h('div', 'cu-atrack', fill),
        h('div', 'cu-ameta', [a.model, a.tools ? tpv('{n} tools', { n: a.tools }) : null, a.context != null ? tpv('context {n}', { n: fmtTokens(a.context) }) : null,
          a.running ? tp('running') : a.durationMs ? shortDur(a.durationMs) : null].filter(Boolean).join(' · '))));
    }
  }
  return box;
}

/** Keeps a section filled with one session's usage while it is on screen. Returns the function that stops it. */
export function usageSection(panel, id, every = 3000) {
  const box = h('div', 'cu-section', h('p', 'session-note', t('w.loading')));
  panel.append(box);
  let gone = false, last = '';
  const load = async () => {
    try {
      const d = await api('/work/usage?id=' + encodeURIComponent(id), 'GET', 5000);
      if (gone) return;
      const json = JSON.stringify(d);
      if (json === last) return;
      last = json;
      box.replaceChildren(d.found ? usageView(d.usage) : h('p', 'session-note', tp('No usage data for this session yet.')));
    } catch (_) {
      if (!gone && !last) box.replaceChildren(h('p', 'session-note', tp('Could not read the usage.')));
    }
  };
  load();
  const timer = setInterval(load, every);
  return () => { gone = true; clearInterval(timer); };
}

/** A dialog with one session's usage. */
export function openUsage(s) {
  haptic();
  const backdrop = h('div', 'session-backdrop');
  const panel = h('div', 'session-panel');
  panel.setAttribute('role', 'dialog');
  panel.setAttribute('aria-modal', 'true');
  const close = h('button', 'session-close', icon('x'));
  close.setAttribute('aria-label', tp('Close'));
  panel.append(h('div', 'session-panel-head', h('span', null, '✳ ' + tp('Claude usage')), close), h('h2', null, s.title || s.project || s.name));
  const stop = usageSection(panel, s.id);
  const onKey = (e) => { if (e.key === 'Escape') dismiss(); };
  const dismiss = () => { stop(); backdrop.remove(); document.removeEventListener('keydown', onKey); };
  close.addEventListener('click', dismiss);
  backdrop.addEventListener('click', (e) => { if (e.target === backdrop) dismiss(); });
  backdrop.append(panel);
  document.body.append(backdrop);
  document.addEventListener('keydown', onKey);
}

// The widget: one card per running Claude Code session, the busiest first, with its context bar and its sub-agents.
W.claudeusage = {
  needs: ['work', 'tick'],
  create(box, { o }) {
    box.style.setProperty('--c', '#d97757');
    const sum = h('span', 'w-sum');
    const list = h('div', 'cu-list', h('div', 'empty', t('sess.waitingData')));
    box.append(h('div', 'w-head', h('span', 's-label', tp('Claude usage')), sum), list);
    const usage = new Map(); // session id -> last usage answer
    let asked = 0;
    const refresh = async (ids) => {
      asked = Date.now();
      await Promise.all(ids.map(async (id) => {
        try { const d = await api('/work/usage?id=' + encodeURIComponent(id), 'GET', 5000); if (d.found) usage.set(id, d.usage); } catch (_) {}
      }));
      for (const id of [...usage.keys()]) if (!ids.includes(id)) usage.delete(id);
      draw();
    };
    const sessions = () => (D.work?.sessions || []).filter((s) => s.tool === 'claude');
    const draw = () => {
      const list0 = sessions();
      if (!D.work) return;
      const total = list0.reduce((n, s) => n + (s.totalTokens || 0), 0);
      sum.textContent = list0.length ? tpv('{n} sessions · {tokens}', { n: list0.length, tokens: fmtTokens(total) }) : '';
      if (!list0.length) { list.replaceChildren(h('div', 'empty', tp('No Claude Code session is running.'))); return; }
      const sorted = [...list0].sort((a, b) => (b.totalTokens || 0) - (a.totalTokens || 0));
      list.replaceChildren(...sorted.map((s) => {
        const u = usage.get(s.id);
        const share = total > 0 ? Math.round(((s.totalTokens || 0) / total) * 100) : 0;
        const card = h('button', 'cu-card ' + s.status,
          h('div', 'cu-chead', h('span', 'st'), h('span', 'cu-title', s.title || s.project || s.name), h('strong', 'cu-ctok', fmtTokens(s.totalTokens))),
          h('div', 'cu-cmeta', [s.model, list0.length > 1 ? tpv('{n}% of the total', { n: share }) : null,
            s.runningSubAgents ? tpv('{n} agents running', { n: s.runningSubAgents }) : s.subAgentTokens ? tpv('agents {n}', { n: fmtTokens(s.subAgentTokens) }) : null].filter(Boolean).join(' · ')),
          u ? contextBar(u) : h('div', 'cu-bar'),
          h('div', 'cu-cfoot', h('span', null, tp('Context')), h('span', null, u ? contextLine(u) : s.lastInputTokens != null ? `${fmtTokens(s.lastInputTokens)} / ${fmtTokens(s.contextWindow)}` : '—')));
        if (u && o.legend !== false) {
          const top = contextParts(u).filter((p) => p.kind !== 'free' && p.tokens).sort((a, b) => b.tokens - a.tokens).slice(0, 4);
          card.append(h('div', 'cu-chips', top.map((p) => { const c = h('span', 'cu-chip', h('i', null), h('b', null, fmtTokens(p.tokens)), h('span', null, p.label)); c.firstChild.style.background = p.color; return c; })));
        }
        card.type = 'button';
        card.addEventListener('click', () => openUsage(s));
        return card;
      }));
    };
    return {
      update(kind) {
        if (kind === 'tick') {
          if (Date.now() - asked > 5000) refresh(sessions().slice(0, 8).map((s) => s.id));
          return;
        }
        draw();
      },
    };
  },
};
