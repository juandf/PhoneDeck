import { D, PREVIEW, ago, api, bridge, h, haptic, icon, rich, shortDur, t, toast } from '../main.js';
import { W } from '../registry.js';

// ---------------------------------------------------------------- GitHub
// The agent reads a summary through the computer's GitHub CLI every 3 minutes (GitHubMonitor): the pull requests that
// wait for the user's review, the user's own open ones with their CI, and the unread notifications. A tap on a pull
// request opens its sheet: the checks of its latest commit (read when the sheet opens, /api/github/pr), and, when the
// widget's "actions" option is on, Approve, Merge and Re-run failed (/api/github/pr/action). The agent refuses an
// action without that option and for a pull request its lists do not hold, whatever the phone sends. Titles, names and
// check names are user text: shown with textContent (h), so markup in them stays literal.

const CI_ICON = { SUCCESS: 'circle-check', FAILURE: 'circle-x', ERROR: 'circle-x' };
const STATE_ICON = { passed: 'circle-check', failed: 'circle-x', skipped: 'circle-dot' };
const NOTE_ICON = { PullRequest: 'git-pull-request', Issue: 'circle-dot', Release: 'flag', CheckSuite: 'settings', Discussion: 'message-square', Commit: 'git-commit' };
// GitHub's reason codes, each with its own label; a reason GitHub adds later shows nothing rather than English
const NOTE_REASON = { assign: 'assign', author: 'author', comment: 'comment', ci_activity: 'ci', invitation: 'invitation',
  manual: 'manual', mention: 'mention', team_mention: 'teamMention', review_requested: 'review', approval_requested: 'approval',
  security_alert: 'security', state_change: 'stateChange', subscribed: 'subscribed' };

const shortRepo = (repo) => repo.split('/')[1] || repo;

/** The CI mark at the start of a row: a check, a cross, a spinning ring while checks run, or a plain pull request icon. */
function ciMark(ci, draft) {
  const mark = h('span', 'ci ' + (ci || 'none'));
  if (CI_ICON[ci]) mark.append(icon(CI_ICON[ci]));
  else if (ci === 'PENDING' || ci === 'EXPECTED') mark.append(h('i', 'gh-spin'));
  else mark.append(icon(draft ? 'git-pull-request-draft' : 'git-pull-request'));
  return mark;
}

/** A short age for a row: minutes, hours or days (one unit, the same in both languages). */
function age(ms) {
  const m = Math.max(0, Math.floor((Date.now() - ms) / 60000));
  return m < 60 ? `${Math.max(1, m)} min` : m < 1440 ? `${Math.floor(m / 60)} h` : `${Math.floor(m / 1440)} d`;
}

function time(ms, cls = 'gh-ago') {
  const el = h('time', cls, age(ms));
  el.dateTime = new Date(ms).toISOString();
  return el;
}

/** The small labels at the end of a row: review verdict, conflicts, draft, and the checks that passed of all. */
function tags(p, wide) {
  const out = [];
  if (p.review === 'APPROVED') out.push(h('span', 'rv APPROVED', t('w.gh.approved')));
  else if (p.review === 'CHANGES_REQUESTED') out.push(h('span', 'rv CHANGES_REQUESTED', t('w.gh.changes')));
  if (p.mergeable === 'CONFLICTING') out.push(h('span', 'rv CONFLICT', t('w.gh.conflict')));
  if (p.draft) out.push(h('span', 'rv DRAFT', t('w.gh.draft')));
  const c = p.checks;
  if (wide && c && c.passed + c.failed + c.pending > 0) {
    const total = c.passed + c.failed + c.pending;
    const ck = h('span', 'gh-ck' + (c.failed ? ' bad' : c.pending ? ' run' : ' ok'), `${c.passed}/${total}`);
    ck.title = t('w.gh.checksOf', { passed: c.passed, total });
    out.push(ck);
  }
  return out;
}

/** One pull request row: two lines (title, then repository, author, age and size) when there is room, else one. */
function prRow(p, two, wide, onTap, me) {
  const row = h('div', 'gh-pr' + (two ? ' two' : '') + (p.draft ? ' draft' : ''));
  const rp = h('span', 'rp', `${shortRepo(p.repo)}#${p.number}`);
  const tt = h('span', 'tt', p.title);
  tt.dir = 'auto';
  if (two) {
    const meta = h('span', 'gh-meta', rp);
    if (p.author && p.author !== me) meta.append(h('span', 'gh-who', '@' + p.author)); // not on the user's own
    if (p.updated > 0) meta.append(time(p.updated));
    if (wide && (p.additions || p.deletions)) meta.append(h('span', 'gh-diff', h('b', 'add', '+' + p.additions), h('b', 'del', '−' + p.deletions)));
    row.append(ciMark(p.ci, p.draft), h('span', 'gh-main', tt, meta), h('span', 'gh-tags', tags(p, wide)));
  } else {
    row.append(ciMark(p.ci, p.draft), rp, tt, h('span', 'gh-tags', tags(p, wide)));
  }
  if (onTap) {
    row.classList.add('link');
    row.tabIndex = 0;
    row.setAttribute('role', 'button');
    row.addEventListener('click', onTap);
    row.addEventListener('keydown', (e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onTap(); } });
  }
  return row;
}

function noteRow(n) {
  const row = h('div', 'gh-pr note', h('span', 'ci none', icon(NOTE_ICON[n.type] || 'bell')),
    h('span', 'rp', shortRepo(n.repo) + (n.number > 0 ? '#' + n.number : '')), h('span', 'tt', n.title));
  const tagsEl = h('span', 'gh-tags');
  if (NOTE_REASON[n.reason]) tagsEl.append(h('span', 'rv note', t('w.gh.reason.' + NOTE_REASON[n.reason])));
  if (n.updated > 0) tagsEl.append(time(n.updated)); // when it last changed; nothing without a valid time
  row.append(tagsEl);
  if (n.type === 'PullRequest' && n.number > 0 && bridge?.openGitHubPullRequest && !PREVIEW) {
    row.classList.add('link');
    row.addEventListener('click', () => { haptic(); bridge.openGitHubPullRequest(n.repo, n.number); });
  }
  return row;
}

// ---------------------------------------------------------------- the pull request sheet
const durText = (c) => (c.started > 0 && c.finished > c.started ? shortDur(c.finished - c.started)
  : c.started > 0 && c.state === 'pending' ? shortDur(Math.max(0, Date.now() - c.started)) : '');

function openSheet(p, o) {
  haptic();
  const actions = o?.actions === true;
  const backdrop = h('div', 'session-backdrop gh-backdrop');
  const panel = h('div', 'session-panel gh-sheet');
  panel.setAttribute('role', 'dialog');
  panel.setAttribute('aria-modal', 'true');
  const close = h('button', 'session-close', icon('x'));
  close.setAttribute('aria-label', t('w.gh.close'));
  let alive = true, timer = 0;
  const onKey = (e) => { if (e.key === 'Escape') dismiss(); };
  const dismiss = () => { alive = false; clearTimeout(timer); backdrop.remove(); document.removeEventListener('keydown', onKey); };
  close.addEventListener('click', dismiss);
  backdrop.addEventListener('click', (e) => { if (e.target === backdrop) dismiss(); });
  const headLabel = h('span', 'gh-sheet-repo', icon('github'), `${p.repo} #${p.number}`);
  const title = h('h2', null, p.title);
  title.dir = 'auto';
  const body = h('div', 'gh-sheet-body', h('div', 'empty', t('w.loading')));
  panel.append(h('div', 'session-panel-head', headLabel, close), title, body);
  backdrop.append(panel);
  document.body.append(backdrop);
  close.focus();
  document.addEventListener('keydown', onKey);

  const q = `repo=${encodeURIComponent(p.repo)}&number=${p.number}`;
  const load = async () => {
    let d;
    try { d = await api('/github/pr?' + q, 'GET', 25000); } catch (e) {
      if (alive) body.replaceChildren(h('div', 'gh-sheet-err', t(e?.status === 404 ? 'w.gh.gone' : 'w.gh.readFailed')), buttons(null));
      return;
    }
    if (alive) render(d);
  };

  // Two taps for anything that changes GitHub: the first arms the button, the second within 4 s runs it.
  const act = (btn, what, label) => {
    btn.addEventListener('click', async () => {
      if (btn.disabled) return;
      haptic();
      if (!btn.classList.contains('armed')) {
        btn.classList.add('armed');
        btn.lastChild.textContent = t('w.gh.confirm');
        clearTimeout(btn._disarm);
        btn._disarm = setTimeout(() => { btn.classList.remove('armed'); btn.lastChild.textContent = label; }, 4000);
        return;
      }
      clearTimeout(btn._disarm);
      btn.classList.remove('armed');
      btn.classList.add('busy');
      btn.disabled = true;
      try {
        await api(`/github/pr/action?${q}&do=${what}`, 'POST', 45000);
        toast(t(what === 'approve' ? 'w.gh.didApprove' : what === 'merge' ? 'w.gh.didMerge' : 'w.gh.didRerun'), 'ok', `${shortRepo(p.repo)}#${p.number}`, 3);
        if (what === 'merge') { dismiss(); return; }
        timer = setTimeout(load, what === 'rerun' ? 2500 : 600);
      } catch (e) {
        const msg = e?.status === 403 ? t('w.gh.actionsOff') : e?.status === 404 ? t('w.gh.gone') : t('w.gh.failed', { error: e?.body?.error || e?.message || '' });
        toast(msg, 'err', `${shortRepo(p.repo)}#${p.number}`, 5);
      }
      btn.classList.remove('busy');
      btn.disabled = false;
      btn.lastChild.textContent = label;
    });
  };

  const button = (cls, ico, label) => {
    const b = h('button', 'gh-act ' + cls, icon(ico), h('span', null, label));
    b.type = 'button';
    return b;
  };

  const buttons = (d) => {
    const row = h('div', 'gh-actions');
    if (bridge?.openGitHubPullRequest && !PREVIEW) {
      const open = button('open', 'external-link', t('w.gh.open'));
      open.addEventListener('click', () => { haptic(); bridge.openGitHubPullRequest(p.repo, p.number); });
      row.append(open);
    }
    if (!d) return row;
    if (!actions) return [row.childElementCount ? row : null, h('p', 'session-note', t('w.gh.actionsOff'))];
    if (d.checks.some((c) => c.state === 'failed' && c.runId)) {
      const b = button('rerun', 'rotate-ccw', t('w.gh.rerun'));
      act(b, 'rerun', t('w.gh.rerun'));
      row.append(b);
    }
    if (!d.mine) {
      const b = button('approve', 'check', t('w.gh.approve'));
      act(b, 'approve', t('w.gh.approve'));
      row.append(b);
    }
    const merge = button('merge', 'git-merge', t('w.gh.merge'));
    merge.disabled = d.draft || d.mergeable === 'CONFLICTING';
    act(merge, 'merge', t('w.gh.merge'));
    row.append(merge);
    return row;
  };

  const render = (d) => {
    title.textContent = d.title;
    const facts = h('div', 'gh-facts');
    const chip = (cls, ...kids) => facts.append(h('span', 'gh-chip ' + cls, ...kids));
    if (d.author) chip('who', t('w.gh.by', { who: '@' + d.author }));
    if (d.created > 0) chip('age', t('w.gh.opened', { age: ago(d.created) }));
    if (d.head && d.base) chip('branch', icon('git-branch'), h('span', null, `${d.head} → ${d.base}`));
    chip('diff', h('b', 'add', '+' + d.additions), h('b', 'del', '−' + d.deletions), h('span', null, d.files === 1 ? t('w.gh.file') : t('w.gh.files', { n: d.files })));
    const status = h('div', 'gh-status');
    const pill = (cls, ico, text) => status.append(h('span', 'gh-pill ' + cls, icon(ico), h('span', null, text)));
    if (d.draft) pill('draft', 'git-pull-request-draft', t('w.gh.draft'));
    if (d.review === 'APPROVED') pill('ok', 'check', t('w.gh.reviewApproved'));
    else if (d.review === 'CHANGES_REQUESTED') pill('bad', 'circle-x', t('w.gh.reviewChanges'));
    else if (d.review === 'REVIEW_REQUIRED') pill('wait', 'eye', t('w.gh.reviewRequired'));
    if (d.mergeable === 'MERGEABLE') pill('ok', 'git-merge', t('w.gh.ready'));
    else if (d.mergeable === 'CONFLICTING') pill('bad', 'warn', t('w.gh.conflicts'));
    else if (d.mergeable === 'UNKNOWN') pill('wait', 'clock', t('w.gh.checking'));

    const counts = { passed: 0, failed: 0, pending: 0 };
    for (const c of d.checks) if (c.state in counts) counts[c.state]++;
    const total = counts.passed + counts.failed + counts.pending;
    const head = h('div', 'gh-checks-head', h('span', 'conv-h', t('w.gh.checks')),
      total ? h('span', 'gh-checks-sum', t('w.gh.summary', counts)) : null);
    const bar = h('div', 'gh-bar');
    if (total) for (const k of ['passed', 'pending', 'failed']) if (counts[k]) { const seg = h('i', k); seg.style.flex = String(counts[k]); bar.append(seg); }
    const list = h('div', 'gh-checks', d.checks.length ? d.checks.map((c) => {
      const mark = h('span', 'gh-cs ' + c.state, c.state === 'pending' ? h('i', 'gh-spin') : icon(STATE_ICON[c.state] || 'circle-dot'));
      mark.setAttribute('role', 'img');
      mark.setAttribute('aria-label', t('w.gh.state.' + c.state));
      const name = h('span', 'gh-cn', c.name);
      name.dir = 'auto';
      return h('div', 'gh-check ' + c.state, mark, h('span', 'gh-cinfo', name, c.workflow ? h('small', null, c.workflow) : null),
        h('span', 'gh-cd', durText(c)));
    }) : h('div', 'empty', t('w.gh.noChecks')));
    const scrolled = body.querySelector('.gh-checks')?.scrollTop || 0;
    body.replaceChildren(facts, status, head, total ? bar : null, list, ...[buttons(d)].flat());
    if (scrolled) body.querySelector('.gh-checks').scrollTop = scrolled;
    // running checks: read again while the sheet is open
    clearTimeout(timer);
    if (counts.pending) timer = setTimeout(load, 15000);
  };
  load();
}

// ---------------------------------------------------------------- the widget
const ROW1 = 30; // a one-line row and the gap under it, px
const ROW2 = 46; // a two-line row and its gap
const HEAD = 44; // the widget's padding and its header line
const SEC = 25; // a section's heading

W.github = {
  needs: ['work'],
  create(box, { o }) {
    box.style.setProperty('--c', '#c9d1d9');
    const user = h('span', 'gh-user'), bell = h('span', 'gh-bell');
    const err = h('div', 'gh-err', t('w.loading'));
    const sec = (label) => { const count = h('b'); return [h('div', 'gh-sec', h('span', null, label), count), count]; };
    const [noteSec, nc] = sec(t('w.gh.notifications'));
    const [revSec, rc] = sec(t('w.gh.toReview'));
    const [mineSec, mc] = sec(t('w.gh.mine'));
    const notes = h('div', 'gh-list'), rev = h('div', 'gh-list'), mine = h('div', 'gh-list');
    noteSec.style.display = notes.style.display = 'none'; // until an update has notification rows to show
    box.append(h('div', 'w-head gh-head', h('span', 'gh-logo', icon('github')), h('span', 's-label', 'GitHub'), user, bell),
      noteSec, notes, revSec, rev, mineSec, mine, err);
    const tap = (p) => (PREVIEW ? null : () => openSheet(p, o));
    return {
      update() {
        const g = D.work?.github;
        if (!g) return;
        const H = box.clientHeight;
        const wide = box.clientWidth >= 340;
        const reviews = g.reviewRequests || [], prs = g.myPrs || [];
        // two-line rows while both lists still get their rows (four, or every pull request when there are fewer)
        const want = Math.max(2, Math.min(4, reviews.length + prs.length));
        const two = Math.floor((H - HEAD - 2 * SEC) / ROW2) >= want;
        const ROW = two ? ROW2 : ROW1;
        // the list is the widget's own option (off by default); the agent sends no titles while no widget asks for them
        const items = o?.notifications === true ? g.notificationItems || [] : [];
        // notifications (one line each) get up to half the room, and only room the two pull request lists (one row
        // each at least) leave over: a short widget shows no notification rows rather than clipping its pull requests
        const room = H - HEAD - 3 * SEC;
        const spare = Math.floor((room - 2 * ROW) / ROW1);
        const nNotes = items.length ? Math.max(0, Math.min(items.length, Math.floor(room / 2 / ROW1), spare)) : 0;
        noteSec.style.display = notes.style.display = nNotes ? '' : 'none';
        const rows = Math.max(2, Math.floor((nNotes ? room - nNotes * ROW1 : H - HEAD - 2 * SEC) / ROW));
        nc.textContent = g.notifications >= 50 ? '50+' : g.notifications;
        notes.replaceChildren(...items.slice(0, nNotes).map(noteRow));
        user.textContent = g.user ? '@' + g.user : '';
        bell.replaceChildren(rich(`🔔 ${g.notifications >= 50 ? '50+' : g.notifications}`));
        bell.classList.toggle('on', g.notifications > 0);
        rc.textContent = reviews.length;
        mc.textContent = prs.length;
        rc.classList.toggle('hot', reviews.length > 0);
        mc.classList.toggle('bad', prs.some((p) => p.ci === 'FAILURE' || p.ci === 'ERROR'));
        const nRev = Math.min(reviews.length || 1, Math.max(1, prs.length ? Math.floor(rows / 2) : rows - 1), rows - 1);
        rev.replaceChildren(...(reviews.length ? reviews.slice(0, nRev).map((p) => prRow(p, two, wide, tap(p), g.user))
          : [h('div', 'gh-pr gh-none' + (two ? ' two' : ''), t('w.noReviews'))]));
        mine.replaceChildren(...(prs.length ? prs.slice(0, Math.max(1, rows - nRev)).map((p) => prRow(p, two, wide, tap(p), g.user))
          : [h('div', 'gh-pr gh-none' + (two ? ' two' : ''), t('w.noPrs'))]));
        err.textContent = g.error ? 'GitHub: ' + g.error : '';
      },
    };
  },
};
