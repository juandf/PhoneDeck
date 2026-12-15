// PhoneBox interface translations for the Claude Code session controls (send a message, bring to front, interrupt,
// switch mode, stop). See docs/DEVELOPMENT.md for the locale checks. Merged deeply into the other packs: a plain
// top-level assign would replace whole language entries.
function pbClaudeSessionsMerge(prev, extra) {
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
window.PhoneBoxLocaleData = Object.assign(pbClaudeSessionsMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "s.claude.sessionActions": "Control running Claude Code sessions from the phone: send a message, bring the terminal to the front, interrupt, switch the permission mode or stop the session. A message is an instruction Claude Code acts on at the end of its turn; the other controls press keys in the session's terminal (macOS asks once to let PhoneDeck control Terminal or iTerm2)."
    }
  },
  "es": {
    "strings": {
      "s.claude.sessionActions": "Controlar desde el teléfono las sesiones de Claude Code en marcha: enviar un mensaje, traer la terminal al frente, interrumpir, cambiar el modo de permisos o detener la sesión. Un mensaje es una instrucción que Claude Code ejecuta al terminar su turno; los demás controles pulsan teclas en la terminal de la sesión (macOS pide una vez permiso para que PhoneDeck controle Terminal o iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Los controles de sesión están desactivados. Actívalos en Ajustes › Claude Code › Controlar desde el teléfono las sesiones en marcha.",
      "The session is no longer running": "La sesión ya no está en marcha",
      "The computer could not do it. Is the session's terminal still open?": "El ordenador no pudo hacerlo. ¿Sigue abierta la terminal de la sesión?",
      "Stop session": "Detener sesión",
      "Tap again to stop": "Toca otra vez para detener",
      "Session stopped": "Sesión detenida",
      "Bring to front": "Traer al frente",
      "Interrupt": "Interrumpir",
      "Interrupted": "Interrumpida",
      "Switch mode": "Cambiar modo",
      "Mode switched": "Modo cambiado",
      "Message for Claude": "Mensaje para Claude",
      "Send": "Enviar",
      "Sent to Claude": "Enviado a Claude",
      "Queued: Claude gets it when it finishes its turn": "En cola: Claude lo recibe al terminar su turno",
      "Controls": "Controles",
      "Waiting for the end of the turn ({n})": "Esperando el final del turno ({n})"
    }
  }
}));
