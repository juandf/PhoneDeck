// PhoneBox interface translations for the GitHub widget's look and its pull request sheet (checks, approve, merge,
// re-run). See docs/DEVELOPMENT.md for the locale checks. Merged deeply into the other packs: a plain top-level assign
// would replace whole language entries.
function pbGhActionsMerge(prev, extra) {
  const next = { ...prev };
  for (const [lang, pack] of Object.entries(extra)) {
    const old = next[lang] || {};
    next[lang] = {
      ...old,
      ...(pack.strings && { strings: { ...old.strings, ...pack.strings } }),
      ...(pack.catalog && { catalog: { ...old.catalog, ...pack.catalog } }),
      ...(pack.panel && { panel: { ...old.panel, ...pack.panel } }),
    };
  }
  return next;
}
window.PhoneBoxLocaleData = Object.assign(pbGhActionsMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "w.gh.close": "Close",
      "w.gh.toReview": "To review",
      "w.gh.mine": "My pull requests",
      "w.gh.approved": "Approved",
      "w.gh.changes": "Changes",
      "w.gh.conflict": "Conflict",
      "w.gh.draft": "Draft",
      "w.gh.checksOf": "{passed}/{total} checks",
      "w.gh.by": "by {who}",
      "w.gh.opened": "opened {age}",
      "w.gh.files": "{n} files",
      "w.gh.file": "1 file",
      "w.gh.checks": "Checks",
      "w.gh.noChecks": "The latest commit has no checks",
      "w.gh.summary": "{passed} passed · {failed} failed · {pending} running",
      "w.gh.state.passed": "passed",
      "w.gh.state.failed": "failed",
      "w.gh.state.pending": "running",
      "w.gh.state.skipped": "skipped",
      "w.gh.ready": "Ready to merge",
      "w.gh.conflicts": "Has conflicts",
      "w.gh.checking": "Checking if it can merge",
      "w.gh.reviewApproved": "Approved",
      "w.gh.reviewChanges": "Changes requested",
      "w.gh.reviewRequired": "Review required",
      "w.gh.open": "Open on GitHub",
      "w.gh.approve": "Approve",
      "w.gh.merge": "Merge",
      "w.gh.rerun": "Re-run failed",
      "w.gh.confirm": "Tap again",
      "w.gh.didApprove": "Approved",
      "w.gh.didMerge": "Merged",
      "w.gh.didRerun": "Re-running the failed checks",
      "w.gh.failed": "GitHub did not do it: {error}",
      "w.gh.actionsOff": "To approve, merge or re-run from here, turn on “Let the phone approve…” in this widget's options.",
      "w.gh.gone": "This pull request is no longer in the widget's lists",
      "w.gh.readFailed": "Could not read this pull request from GitHub"
    }
  },
  "es": {
    "strings": {
      "w.gh.close": "Cerrar",
      "w.gh.toReview": "Por revisar",
      "w.gh.mine": "Mis PR",
      "w.gh.approved": "Aprobado",
      "w.gh.changes": "Cambios",
      "w.gh.conflict": "Conflicto",
      "w.gh.draft": "Borrador",
      "w.gh.checksOf": "{passed}/{total} checks",
      "w.gh.by": "de {who}",
      "w.gh.opened": "abierto {age}",
      "w.gh.files": "{n} archivos",
      "w.gh.file": "1 archivo",
      "w.gh.checks": "Checks",
      "w.gh.noChecks": "El último commit no tiene checks",
      "w.gh.summary": "{passed} correctos · {failed} fallidos · {pending} en curso",
      "w.gh.state.passed": "correcto",
      "w.gh.state.failed": "falló",
      "w.gh.state.pending": "en curso",
      "w.gh.state.skipped": "omitido",
      "w.gh.ready": "Lista para fusionar",
      "w.gh.conflicts": "Tiene conflictos",
      "w.gh.checking": "Comprobando si se puede fusionar",
      "w.gh.reviewApproved": "Aprobado",
      "w.gh.reviewChanges": "Cambios pedidos",
      "w.gh.reviewRequired": "Falta revisión",
      "w.gh.open": "Abrir en GitHub",
      "w.gh.approve": "Aprobar",
      "w.gh.merge": "Fusionar",
      "w.gh.rerun": "Re-ejecutar",
      "w.gh.confirm": "Toca otra vez",
      "w.gh.didApprove": "Aprobado",
      "w.gh.didMerge": "Fusionado",
      "w.gh.didRerun": "Re-ejecutando los checks fallidos",
      "w.gh.failed": "GitHub no lo hizo: {error}",
      "w.gh.actionsOff": "Para aprobar, fusionar o re-ejecutar desde aquí, activa “Permitir al teléfono aprobar…” en las opciones de este widget.",
      "w.gh.gone": "Este PR ya no está en las listas del widget",
      "w.gh.readFailed": "No se pudo leer este PR de GitHub"
    },
    "catalog": {
      "Review requests, your pull requests with CI, notifications. Tap a pull request for its checks; approve, merge or re-run from the phone if you allow it.": "Revisiones pendientes, tus PR con su CI y notificaciones. Toca un PR para ver sus checks; aprueba, fusiona o re-ejecuta desde el teléfono si lo permites.",
      "Let the phone approve, merge and re-run failed checks (as the computer's GitHub CLI account)": "Permitir al teléfono aprobar, fusionar y re-ejecutar checks fallidos (con la cuenta de GitHub CLI del ordenador)",
      "How the phone merges": "Cómo fusiona el teléfono",
      "Squash and merge": "Squash y fusionar",
      "Merge commit": "Commit de fusión",
      "Rebase and merge": "Rebase y fusionar"
    }
  }
}));
