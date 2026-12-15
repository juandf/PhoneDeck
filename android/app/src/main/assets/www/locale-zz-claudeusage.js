// PhoneBox interface translations for the Claude usage widget and the usage section of the session details. See
// docs/DEVELOPMENT.md for the locale checks. Merged deeply into the other packs, like the other locale-zz files.
function pbClaudeUsageMerge(prev, extra) {
  const next = { ...prev };
  for (const [lang, pack] of Object.entries(extra)) {
    const old = next[lang] || {};
    next[lang] = {
      ...old,
      ...(pack.strings && { strings: { ...old.strings, ...pack.strings } }),
      ...(pack.catalog && { catalog: { ...old.catalog, ...pack.catalog } }),
      ...(pack.panel && { panel: { ...old.panel, ...pack.panel } })
    };
  }
  return next;
}
window.PhoneBoxLocaleData = Object.assign(pbClaudeUsageMerge(window.PhoneBoxLocaleData || {}, {
  "es": {
    "catalog": {
      "Claude usage": "Consumo de Claude",
      "Tokens of each running Claude Code session and its sub-agents, and what fills each context window (system prompt, memory, messages, each tool's results). Tap a session for the full breakdown.": "Tokens de cada sesión de Claude Code en marcha y de sus subagentes, y qué ocupa cada ventana de contexto (prompt del sistema, memoria, mensajes, resultados de cada herramienta). Toca una sesión para ver el desglose completo.",
      "Show what fills each context": "Mostrar qué ocupa cada contexto",
      "Automatic (bars when short)": "Automático (barras si es bajo)",
      "Rings": "Anillos",
      "Progress bars": "Barras de progreso"
    },
    "panel": {
      "Claude usage": "Consumo de Claude",
      "System prompt and tools (incl. MCP)": "Prompt del sistema y herramientas (incl. MCP)",
      "Memory files (CLAUDE.md)": "Archivos de memoria (CLAUDE.md)",
      "System reminders and attachments": "Recordatorios y adjuntos del sistema",
      "Compaction summary": "Resumen de compactación",
      "Your messages": "Tus mensajes",
      "Claude's replies": "Respuestas de Claude",
      "Thinking": "Razonamiento",
      "Tool calls": "Llamadas a herramientas",
      "Images": "Imágenes",
      "Free space": "Espacio libre",
      "Results: {tool}": "Resultados: {tool}",
      "Other tool results": "Otros resultados de herramientas",
      "No API call yet": "Aún sin llamadas a la API",
      "{used} of {max} ({pct}%)": "{used} de {max} ({pct}%)",
      "Total tokens": "Tokens totales",
      "{main} session · {agents} agents": "{main} sesión · {agents} agentes",
      "Output": "Salida",
      "Cache read": "Caché leída",
      "Cache write": "Caché escrita",
      "{n} calls": "{n} llamadas",
      "Context": "Contexto",
      "Compacted {n}× in this session. ": "Compactada {n}× en esta sesión. ",
      "The total is what the last call sent; the split is estimated from the text in the transcript.": "El total es lo que envió la última llamada; el reparto se estima a partir del texto del transcript.",
      "Sub-agents": "Subagentes",
      "{n} running": "{n} en marcha",
      "This session has not started any sub-agent.": "Esta sesión no ha lanzado ningún subagente.",
      "{n} tools": "{n} herramientas",
      "context {n}": "contexto {n}",
      "running": "en marcha",
      "No usage data for this session yet.": "Aún no hay datos de consumo de esta sesión.",
      "Could not read the usage.": "No se pudo leer el consumo.",
      "Close": "Cerrar",
      "{n} sessions · {tokens}": "{n} sesiones · {tokens}",
      "No Claude Code session is running.": "No hay ninguna sesión de Claude Code en marcha.",
      "{n}% of the total": "{n}% del total",
      "{n} agents running": "{n} agentes en marcha",
      "agents {n}": "agentes {n}",
      "ctx {n}%": "ctx {n}%",
      "{n} agents": "{n} agentes",
      "{n} Claude Code sessions": "{n} sesiones de Claude Code",
      "+{n} more": "+{n} más"
    }
  }
}));
