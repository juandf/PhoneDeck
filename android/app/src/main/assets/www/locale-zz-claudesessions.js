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
  },
  "de": {
    "strings": {
      "s.claude.sessionActions": "Laufende Claude-Code-Sitzungen vom Telefon aus steuern: eine Nachricht senden, das Terminal nach vorne holen, unterbrechen, den Berechtigungsmodus wechseln oder die Sitzung beenden. Eine Nachricht ist eine Anweisung, die Claude Code am Ende seines Zugs ausführt; die anderen Steuerungen drücken Tasten im Terminal der Sitzung (macOS fragt einmal, ob PhoneDeck Terminal oder iTerm2 steuern darf)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Die Sitzungssteuerung ist aus. Schalte sie unter Einstellungen › Claude Code › Laufende Sitzungen vom Telefon steuern ein.",
      "The session is no longer running": "Die Sitzung läuft nicht mehr",
      "The computer could not do it. Is the session's terminal still open?": "Der Computer konnte es nicht tun. Ist das Terminal der Sitzung noch offen?",
      "Stop session": "Sitzung beenden",
      "Tap again to stop": "Zum Beenden erneut tippen",
      "Session stopped": "Sitzung beendet",
      "Bring to front": "Nach vorne holen",
      "Interrupt": "Unterbrechen",
      "Interrupted": "Unterbrochen",
      "Switch mode": "Modus wechseln",
      "Mode switched": "Modus gewechselt",
      "Message for Claude": "Nachricht an Claude",
      "Send": "Senden",
      "Sent to Claude": "An Claude gesendet",
      "Queued: Claude gets it when it finishes its turn": "In der Warteschlange: Claude erhält sie am Ende seines Zugs",
      "Controls": "Steuerung",
      "Waiting for the end of the turn ({n})": "Wartet auf das Ende des Zugs ({n})"
    }
  },
  "fr": {
    "strings": {
      "s.claude.sessionActions": "Contrôler depuis le téléphone les sessions Claude Code en cours : envoyer un message, mettre le terminal au premier plan, interrompre, changer le mode d’autorisation ou arrêter la session. Un message est une instruction que Claude Code exécute à la fin de son tour ; les autres commandes appuient sur des touches dans le terminal de la session (macOS demande une fois d’autoriser PhoneDeck à contrôler Terminal ou iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Les commandes de session sont désactivées. Activez-les dans Réglages › Claude Code › Contrôler les sessions en cours depuis le téléphone.",
      "The session is no longer running": "La session n’est plus en cours",
      "The computer could not do it. Is the session's terminal still open?": "L’ordinateur n’a pas pu le faire. Le terminal de la session est-il toujours ouvert ?",
      "Stop session": "Arrêter la session",
      "Tap again to stop": "Touchez encore pour arrêter",
      "Session stopped": "Session arrêtée",
      "Bring to front": "Mettre au premier plan",
      "Interrupt": "Interrompre",
      "Interrupted": "Interrompue",
      "Switch mode": "Changer de mode",
      "Mode switched": "Mode changé",
      "Message for Claude": "Message pour Claude",
      "Send": "Envoyer",
      "Sent to Claude": "Envoyé à Claude",
      "Queued: Claude gets it when it finishes its turn": "En attente : Claude le reçoit à la fin de son tour",
      "Controls": "Commandes",
      "Waiting for the end of the turn ({n})": "En attente de la fin du tour ({n})"
    }
  },
  "it": {
    "strings": {
      "s.claude.sessionActions": "Controlla dal telefono le sessioni di Claude Code in corso: invia un messaggio, porta in primo piano il terminale, interrompi, cambia la modalità dei permessi o ferma la sessione. Un messaggio è un’istruzione che Claude Code esegue alla fine del suo turno; gli altri controlli premono tasti nel terminale della sessione (macOS chiede una volta di consentire a PhoneDeck di controllare Terminale o iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "I controlli della sessione sono disattivati. Attivali in Impostazioni › Claude Code › Controlla dal telefono le sessioni in corso.",
      "The session is no longer running": "La sessione non è più in corso",
      "The computer could not do it. Is the session's terminal still open?": "Il computer non è riuscito a farlo. Il terminale della sessione è ancora aperto?",
      "Stop session": "Ferma sessione",
      "Tap again to stop": "Tocca di nuovo per fermare",
      "Session stopped": "Sessione fermata",
      "Bring to front": "Porta in primo piano",
      "Interrupt": "Interrompi",
      "Interrupted": "Interrotta",
      "Switch mode": "Cambia modalità",
      "Mode switched": "Modalità cambiata",
      "Message for Claude": "Messaggio per Claude",
      "Send": "Invia",
      "Sent to Claude": "Inviato a Claude",
      "Queued: Claude gets it when it finishes its turn": "In coda: Claude lo riceve alla fine del suo turno",
      "Controls": "Controlli",
      "Waiting for the end of the turn ({n})": "In attesa della fine del turno ({n})"
    }
  },
  "pt": {
    "strings": {
      "s.claude.sessionActions": "Controlar a partir do telemóvel as sessões do Claude Code em curso: enviar uma mensagem, trazer o terminal para a frente, interromper, mudar o modo de permissões ou parar a sessão. Uma mensagem é uma instrução que o Claude Code executa no fim do seu turno; os outros controlos premem teclas no terminal da sessão (o macOS pede uma vez autorização para o PhoneDeck controlar o Terminal ou o iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Os controlos da sessão estão desligados. Ligue-os em Definições › Claude Code › Controlar as sessões em curso a partir do telemóvel.",
      "The session is no longer running": "A sessão já não está em curso",
      "The computer could not do it. Is the session's terminal still open?": "O computador não conseguiu fazê-lo. O terminal da sessão ainda está aberto?",
      "Stop session": "Parar sessão",
      "Tap again to stop": "Toque de novo para parar",
      "Session stopped": "Sessão parada",
      "Bring to front": "Trazer para a frente",
      "Interrupt": "Interromper",
      "Interrupted": "Interrompida",
      "Switch mode": "Mudar de modo",
      "Mode switched": "Modo mudado",
      "Message for Claude": "Mensagem para o Claude",
      "Send": "Enviar",
      "Sent to Claude": "Enviada ao Claude",
      "Queued: Claude gets it when it finishes its turn": "Em fila: o Claude recebe-a no fim do seu turno",
      "Controls": "Controlos",
      "Waiting for the end of the turn ({n})": "À espera do fim do turno ({n})"
    }
  },
  "pt-BR": {
    "strings": {
      "s.claude.sessionActions": "Controlar pelo celular as sessões do Claude Code em andamento: enviar uma mensagem, trazer o terminal para a frente, interromper, trocar o modo de permissões ou parar a sessão. Uma mensagem é uma instrução que o Claude Code executa no fim do turno; os outros controles pressionam teclas no terminal da sessão (o macOS pede uma vez permissão para o PhoneDeck controlar o Terminal ou o iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Os controles da sessão estão desligados. Ative-os em Configurações › Claude Code › Controlar pelo celular as sessões em andamento.",
      "The session is no longer running": "A sessão não está mais em andamento",
      "The computer could not do it. Is the session's terminal still open?": "O computador não conseguiu fazer isso. O terminal da sessão ainda está aberto?",
      "Stop session": "Parar sessão",
      "Tap again to stop": "Toque de novo para parar",
      "Session stopped": "Sessão parada",
      "Bring to front": "Trazer para a frente",
      "Interrupt": "Interromper",
      "Interrupted": "Interrompida",
      "Switch mode": "Trocar modo",
      "Mode switched": "Modo trocado",
      "Message for Claude": "Mensagem para o Claude",
      "Send": "Enviar",
      "Sent to Claude": "Enviada ao Claude",
      "Queued: Claude gets it when it finishes its turn": "Na fila: o Claude recebe quando terminar o turno",
      "Controls": "Controles",
      "Waiting for the end of the turn ({n})": "Aguardando o fim do turno ({n})"
    }
  },
  "ro": {
    "strings": {
      "s.claude.sessionActions": "Controlează de pe telefon sesiunile Claude Code în desfășurare: trimite un mesaj, adu terminalul în față, întrerupe, schimbă modul de permisiuni sau oprește sesiunea. Un mesaj este o instrucțiune pe care Claude Code o execută la sfârșitul rândului său; celelalte comenzi apasă taste în terminalul sesiunii (macOS cere o dată permisiunea ca PhoneDeck să controleze Terminal sau iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Comenzile sesiunii sunt dezactivate. Activează-le în Setări › Claude Code › Controlează de pe telefon sesiunile în desfășurare.",
      "The session is no longer running": "Sesiunea nu mai rulează",
      "The computer could not do it. Is the session's terminal still open?": "Computerul nu a putut face asta. Terminalul sesiunii mai este deschis?",
      "Stop session": "Oprește sesiunea",
      "Tap again to stop": "Atinge din nou pentru a opri",
      "Session stopped": "Sesiune oprită",
      "Bring to front": "Adu în față",
      "Interrupt": "Întrerupe",
      "Interrupted": "Întreruptă",
      "Switch mode": "Schimbă modul",
      "Mode switched": "Mod schimbat",
      "Message for Claude": "Mesaj pentru Claude",
      "Send": "Trimite",
      "Sent to Claude": "Trimis către Claude",
      "Queued: Claude gets it when it finishes its turn": "În coadă: Claude îl primește la sfârșitul rândului său",
      "Controls": "Comenzi",
      "Waiting for the end of the turn ({n})": "Se așteaptă sfârșitul rândului ({n})"
    }
  },
  "nl": {
    "strings": {
      "s.claude.sessionActions": "Lopende Claude Code-sessies vanaf de telefoon bedienen: een bericht sturen, de terminal naar voren halen, onderbreken, de machtigingsmodus wisselen of de sessie stoppen. Een bericht is een instructie die Claude Code aan het einde van zijn beurt uitvoert; de andere bedieningen drukken toetsen in de terminal van de sessie (macOS vraagt één keer of PhoneDeck Terminal of iTerm2 mag bedienen)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Sessiebediening staat uit. Zet die aan in Instellingen › Claude Code › Lopende sessies vanaf de telefoon bedienen.",
      "The session is no longer running": "De sessie loopt niet meer",
      "The computer could not do it. Is the session's terminal still open?": "De computer kon het niet doen. Is de terminal van de sessie nog open?",
      "Stop session": "Sessie stoppen",
      "Tap again to stop": "Tik nogmaals om te stoppen",
      "Session stopped": "Sessie gestopt",
      "Bring to front": "Naar voren halen",
      "Interrupt": "Onderbreken",
      "Interrupted": "Onderbroken",
      "Switch mode": "Modus wisselen",
      "Mode switched": "Modus gewisseld",
      "Message for Claude": "Bericht voor Claude",
      "Send": "Versturen",
      "Sent to Claude": "Naar Claude gestuurd",
      "Queued: Claude gets it when it finishes its turn": "In de wachtrij: Claude krijgt het aan het einde van zijn beurt",
      "Controls": "Bediening",
      "Waiting for the end of the turn ({n})": "Wacht op het einde van de beurt ({n})"
    }
  },
  "pl": {
    "strings": {
      "s.claude.sessionActions": "Steruj z telefonu działającymi sesjami Claude Code: wyślij wiadomość, przenieś terminal na wierzch, przerwij, zmień tryb uprawnień lub zatrzymaj sesję. Wiadomość to polecenie, które Claude Code wykona na koniec swojej tury; pozostałe przyciski naciskają klawisze w terminalu sesji (macOS raz zapyta o zgodę, by PhoneDeck sterował Terminalem lub iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Sterowanie sesją jest wyłączone. Włącz je w Ustawienia › Claude Code › Steruj z telefonu działającymi sesjami.",
      "The session is no longer running": "Sesja już nie działa",
      "The computer could not do it. Is the session's terminal still open?": "Komputer nie mógł tego zrobić. Czy terminal sesji jest nadal otwarty?",
      "Stop session": "Zatrzymaj sesję",
      "Tap again to stop": "Dotknij ponownie, aby zatrzymać",
      "Session stopped": "Sesja zatrzymana",
      "Bring to front": "Przenieś na wierzch",
      "Interrupt": "Przerwij",
      "Interrupted": "Przerwano",
      "Switch mode": "Zmień tryb",
      "Mode switched": "Tryb zmieniony",
      "Message for Claude": "Wiadomość dla Claude",
      "Send": "Wyślij",
      "Sent to Claude": "Wysłano do Claude",
      "Queued: Claude gets it when it finishes its turn": "W kolejce: Claude dostanie ją na koniec swojej tury",
      "Controls": "Sterowanie",
      "Waiting for the end of the turn ({n})": "Czeka na koniec tury ({n})"
    }
  },
  "ru": {
    "strings": {
      "s.claude.sessionActions": "Управлять запущенными сессиями Claude Code с телефона: отправить сообщение, вывести терминал на передний план, прервать, переключить режим разрешений или остановить сессию. Сообщение — это инструкция, которую Claude Code выполнит в конце своего хода; остальные кнопки нажимают клавиши в терминале сессии (macOS один раз спросит разрешение для PhoneDeck управлять Terminal или iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Управление сессиями выключено. Включите его в Настройки › Claude Code › Управлять запущенными сессиями с телефона.",
      "The session is no longer running": "Сессия больше не запущена",
      "The computer could not do it. Is the session's terminal still open?": "Компьютер не смог это сделать. Терминал сессии всё ещё открыт?",
      "Stop session": "Остановить сессию",
      "Tap again to stop": "Нажмите ещё раз, чтобы остановить",
      "Session stopped": "Сессия остановлена",
      "Bring to front": "На передний план",
      "Interrupt": "Прервать",
      "Interrupted": "Прервано",
      "Switch mode": "Сменить режим",
      "Mode switched": "Режим изменён",
      "Message for Claude": "Сообщение для Claude",
      "Send": "Отправить",
      "Sent to Claude": "Отправлено Claude",
      "Queued: Claude gets it when it finishes its turn": "В очереди: Claude получит его в конце своего хода",
      "Controls": "Управление",
      "Waiting for the end of the turn ({n})": "Ожидание конца хода ({n})"
    }
  },
  "uk": {
    "strings": {
      "s.claude.sessionActions": "Керувати запущеними сесіями Claude Code з телефона: надіслати повідомлення, вивести термінал на передній план, перервати, змінити режим дозволів або зупинити сесію. Повідомлення — це інструкція, яку Claude Code виконає наприкінці свого ходу; інші кнопки натискають клавіші в терміналі сесії (macOS один раз попросить дозволу для PhoneDeck керувати Terminal або iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Керування сесіями вимкнено. Увімкніть його в Налаштування › Claude Code › Керувати запущеними сесіями з телефона.",
      "The session is no longer running": "Сесія більше не запущена",
      "The computer could not do it. Is the session's terminal still open?": "Комп’ютер не зміг це зробити. Термінал сесії досі відкритий?",
      "Stop session": "Зупинити сесію",
      "Tap again to stop": "Торкніться ще раз, щоб зупинити",
      "Session stopped": "Сесію зупинено",
      "Bring to front": "На передній план",
      "Interrupt": "Перервати",
      "Interrupted": "Перервано",
      "Switch mode": "Змінити режим",
      "Mode switched": "Режим змінено",
      "Message for Claude": "Повідомлення для Claude",
      "Send": "Надіслати",
      "Sent to Claude": "Надіслано Claude",
      "Queued: Claude gets it when it finishes its turn": "У черзі: Claude отримає його наприкінці свого ходу",
      "Controls": "Керування",
      "Waiting for the end of the turn ({n})": "Очікування кінця ходу ({n})"
    }
  },
  "cs": {
    "strings": {
      "s.claude.sessionActions": "Ovládat z telefonu běžící relace Claude Code: poslat zprávu, přenést terminál do popředí, přerušit, přepnout režim oprávnění nebo relaci ukončit. Zpráva je pokyn, který Claude Code provede na konci svého tahu; ostatní ovládací prvky mačkají klávesy v terminálu relace (macOS se jednou zeptá, zda smí PhoneDeck ovládat Terminál nebo iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Ovládání relací je vypnuté. Zapněte ho v Nastavení › Claude Code › Ovládat z telefonu běžící relace.",
      "The session is no longer running": "Relace už neběží",
      "The computer could not do it. Is the session's terminal still open?": "Počítač to nedokázal. Je terminál relace stále otevřený?",
      "Stop session": "Ukončit relaci",
      "Tap again to stop": "Klepněte znovu pro ukončení",
      "Session stopped": "Relace ukončena",
      "Bring to front": "Do popředí",
      "Interrupt": "Přerušit",
      "Interrupted": "Přerušeno",
      "Switch mode": "Přepnout režim",
      "Mode switched": "Režim přepnut",
      "Message for Claude": "Zpráva pro Claude",
      "Send": "Odeslat",
      "Sent to Claude": "Odesláno Claude",
      "Queued: Claude gets it when it finishes its turn": "Ve frontě: Claude ji dostane na konci svého tahu",
      "Controls": "Ovládání",
      "Waiting for the end of the turn ({n})": "Čeká se na konec tahu ({n})"
    }
  },
  "el": {
    "strings": {
      "s.claude.sessionActions": "Έλεγχος από το τηλέφωνο των ενεργών συνεδριών Claude Code: αποστολή μηνύματος, μεταφορά του τερματικού μπροστά, διακοπή, αλλαγή λειτουργίας αδειών ή τερματισμός της συνεδρίας. Ένα μήνυμα είναι οδηγία που εκτελεί το Claude Code στο τέλος του γύρου του· τα άλλα χειριστήρια πατούν πλήκτρα στο τερματικό της συνεδρίας (το macOS ζητά μία φορά άδεια ώστε το PhoneDeck να ελέγχει το Terminal ή το iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Τα χειριστήρια συνεδρίας είναι ανενεργά. Ενεργοποιήστε τα στις Ρυθμίσεις › Claude Code › Έλεγχος ενεργών συνεδριών από το τηλέφωνο.",
      "The session is no longer running": "Η συνεδρία δεν εκτελείται πια",
      "The computer could not do it. Is the session's terminal still open?": "Ο υπολογιστής δεν μπόρεσε να το κάνει. Είναι ακόμα ανοιχτό το τερματικό της συνεδρίας;",
      "Stop session": "Τερματισμός συνεδρίας",
      "Tap again to stop": "Πατήστε ξανά για τερματισμό",
      "Session stopped": "Η συνεδρία τερματίστηκε",
      "Bring to front": "Μεταφορά μπροστά",
      "Interrupt": "Διακοπή",
      "Interrupted": "Διακόπηκε",
      "Switch mode": "Αλλαγή λειτουργίας",
      "Mode switched": "Η λειτουργία άλλαξε",
      "Message for Claude": "Μήνυμα για το Claude",
      "Send": "Αποστολή",
      "Sent to Claude": "Στάλθηκε στο Claude",
      "Queued: Claude gets it when it finishes its turn": "Σε αναμονή: το Claude θα το λάβει στο τέλος του γύρου του",
      "Controls": "Χειριστήρια",
      "Waiting for the end of the turn ({n})": "Αναμονή για το τέλος του γύρου ({n})"
    }
  },
  "tr": {
    "strings": {
      "s.claude.sessionActions": "Çalışan Claude Code oturumlarını telefondan yönet: mesaj gönder, terminali öne getir, kes, izin modunu değiştir veya oturumu durdur. Mesaj, Claude Code'un sırasının sonunda uyguladığı bir talimattır; diğer kontroller oturumun terminalinde tuşlara basar (macOS, PhoneDeck'in Terminal veya iTerm2'yi kontrol etmesi için bir kez izin ister)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Oturum kontrolleri kapalı. Ayarlar › Claude Code › Çalışan oturumları telefondan yönet bölümünden aç.",
      "The session is no longer running": "Oturum artık çalışmıyor",
      "The computer could not do it. Is the session's terminal still open?": "Bilgisayar bunu yapamadı. Oturumun terminali hâlâ açık mı?",
      "Stop session": "Oturumu durdur",
      "Tap again to stop": "Durdurmak için tekrar dokun",
      "Session stopped": "Oturum durduruldu",
      "Bring to front": "Öne getir",
      "Interrupt": "Kes",
      "Interrupted": "Kesildi",
      "Switch mode": "Modu değiştir",
      "Mode switched": "Mod değiştirildi",
      "Message for Claude": "Claude'a mesaj",
      "Send": "Gönder",
      "Sent to Claude": "Claude'a gönderildi",
      "Queued: Claude gets it when it finishes its turn": "Sırada: Claude sırasını bitirince alır",
      "Controls": "Kontroller",
      "Waiting for the end of the turn ({n})": "Sıranın bitmesi bekleniyor ({n})"
    }
  },
  "vi": {
    "strings": {
      "s.claude.sessionActions": "Điều khiển các phiên Claude Code đang chạy từ điện thoại: gửi tin nhắn, đưa terminal lên trước, ngắt, đổi chế độ quyền hoặc dừng phiên. Tin nhắn là chỉ dẫn mà Claude Code thực hiện khi kết thúc lượt; các nút khác nhấn phím trong terminal của phiên (macOS sẽ hỏi một lần để cho phép PhoneDeck điều khiển Terminal hoặc iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Điều khiển phiên đang tắt. Hãy bật trong Cài đặt › Claude Code › Điều khiển các phiên đang chạy từ điện thoại.",
      "The session is no longer running": "Phiên không còn chạy nữa",
      "The computer could not do it. Is the session's terminal still open?": "Máy tính không thể làm việc đó. Terminal của phiên còn mở không?",
      "Stop session": "Dừng phiên",
      "Tap again to stop": "Chạm lần nữa để dừng",
      "Session stopped": "Đã dừng phiên",
      "Bring to front": "Đưa lên trước",
      "Interrupt": "Ngắt",
      "Interrupted": "Đã ngắt",
      "Switch mode": "Đổi chế độ",
      "Mode switched": "Đã đổi chế độ",
      "Message for Claude": "Tin nhắn cho Claude",
      "Send": "Gửi",
      "Sent to Claude": "Đã gửi cho Claude",
      "Queued: Claude gets it when it finishes its turn": "Đang chờ: Claude sẽ nhận khi kết thúc lượt",
      "Controls": "Điều khiển",
      "Waiting for the end of the turn ({n})": "Đang chờ hết lượt ({n})"
    }
  },
  "zh": {
    "strings": {
      "s.claude.sessionActions": "从手机控制正在运行的 Claude Code 会话：发送消息、将终端置于前台、中断、切换权限模式或停止会话。消息是 Claude Code 在本轮结束时执行的指令；其他控件会在会话的终端中按键（macOS 会询问一次是否允许 PhoneDeck 控制“终端”或 iTerm2）。"
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "会话控制已关闭。请在 设置 › Claude Code › 从手机控制正在运行的会话 中开启。",
      "The session is no longer running": "会话已不再运行",
      "The computer could not do it. Is the session's terminal still open?": "电脑无法执行此操作。会话的终端还开着吗？",
      "Stop session": "停止会话",
      "Tap again to stop": "再点一次以停止",
      "Session stopped": "会话已停止",
      "Bring to front": "置于前台",
      "Interrupt": "中断",
      "Interrupted": "已中断",
      "Switch mode": "切换模式",
      "Mode switched": "模式已切换",
      "Message for Claude": "发给 Claude 的消息",
      "Send": "发送",
      "Sent to Claude": "已发送给 Claude",
      "Queued: Claude gets it when it finishes its turn": "已排队：Claude 会在本轮结束时收到",
      "Controls": "控制",
      "Waiting for the end of the turn ({n})": "等待本轮结束（{n}）"
    }
  },
  "zh-Hant": {
    "strings": {
      "s.claude.sessionActions": "從手機控制正在執行的 Claude Code 工作階段：傳送訊息、將終端機移到前景、中斷、切換權限模式或停止工作階段。訊息是 Claude Code 在本輪結束時執行的指示；其他控制項會在工作階段的終端機中按鍵（macOS 會詢問一次是否允許 PhoneDeck 控制「終端機」或 iTerm2）。"
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "工作階段控制已關閉。請在 設定 › Claude Code › 從手機控制正在執行的工作階段 中開啟。",
      "The session is no longer running": "工作階段已不再執行",
      "The computer could not do it. Is the session's terminal still open?": "電腦無法執行此操作。工作階段的終端機還開著嗎？",
      "Stop session": "停止工作階段",
      "Tap again to stop": "再點一次以停止",
      "Session stopped": "工作階段已停止",
      "Bring to front": "移到前景",
      "Interrupt": "中斷",
      "Interrupted": "已中斷",
      "Switch mode": "切換模式",
      "Mode switched": "模式已切換",
      "Message for Claude": "給 Claude 的訊息",
      "Send": "傳送",
      "Sent to Claude": "已傳送給 Claude",
      "Queued: Claude gets it when it finishes its turn": "已排入佇列：Claude 會在本輪結束時收到",
      "Controls": "控制",
      "Waiting for the end of the turn ({n})": "等待本輪結束（{n}）"
    }
  },
  "ja": {
    "strings": {
      "s.claude.sessionActions": "実行中の Claude Code セッションをスマホから操作します：メッセージの送信、ターミナルを前面に表示、中断、権限モードの切り替え、セッションの停止。メッセージは Claude Code がターンの終わりに実行する指示です。その他の操作はセッションのターミナルでキーを押します（macOS では PhoneDeck がターミナルまたは iTerm2 を操作する許可を一度だけ求められます）。"
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "セッション操作はオフです。設定 › Claude Code › 実行中のセッションをスマホから操作 でオンにしてください。",
      "The session is no longer running": "セッションはもう実行されていません",
      "The computer could not do it. Is the session's terminal still open?": "コンピューターで実行できませんでした。セッションのターミナルはまだ開いていますか？",
      "Stop session": "セッションを停止",
      "Tap again to stop": "もう一度タップして停止",
      "Session stopped": "セッションを停止しました",
      "Bring to front": "前面に表示",
      "Interrupt": "中断",
      "Interrupted": "中断しました",
      "Switch mode": "モード切替",
      "Mode switched": "モードを切り替えました",
      "Message for Claude": "Claude へのメッセージ",
      "Send": "送信",
      "Sent to Claude": "Claude に送信しました",
      "Queued: Claude gets it when it finishes its turn": "キュー済み：ターンが終わると Claude が受け取ります",
      "Controls": "操作",
      "Waiting for the end of the turn ({n})": "ターンの終わりを待機中（{n}）"
    }
  },
  "ko": {
    "strings": {
      "s.claude.sessionActions": "실행 중인 Claude Code 세션을 휴대폰에서 제어합니다: 메시지 보내기, 터미널을 앞으로 가져오기, 중단, 권한 모드 전환 또는 세션 중지. 메시지는 Claude Code가 턴이 끝날 때 실행하는 지시입니다. 다른 컨트롤은 세션의 터미널에서 키를 누릅니다(macOS는 PhoneDeck이 터미널 또는 iTerm2를 제어하도록 한 번 허용을 요청합니다)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "세션 컨트롤이 꺼져 있습니다. 설정 › Claude Code › 실행 중인 세션을 휴대폰에서 제어에서 켜세요.",
      "The session is no longer running": "세션이 더 이상 실행되고 있지 않습니다",
      "The computer could not do it. Is the session's terminal still open?": "컴퓨터가 이 작업을 할 수 없었습니다. 세션의 터미널이 아직 열려 있나요?",
      "Stop session": "세션 중지",
      "Tap again to stop": "중지하려면 다시 탭하세요",
      "Session stopped": "세션이 중지됨",
      "Bring to front": "앞으로 가져오기",
      "Interrupt": "중단",
      "Interrupted": "중단됨",
      "Switch mode": "모드 전환",
      "Mode switched": "모드가 전환됨",
      "Message for Claude": "Claude에게 보낼 메시지",
      "Send": "보내기",
      "Sent to Claude": "Claude에게 보냄",
      "Queued: Claude gets it when it finishes its turn": "대기 중: 턴이 끝나면 Claude가 받습니다",
      "Controls": "컨트롤",
      "Waiting for the end of the turn ({n})": "턴이 끝나기를 기다리는 중 ({n})"
    }
  },
  "id": {
    "strings": {
      "s.claude.sessionActions": "Kendalikan sesi Claude Code yang sedang berjalan dari ponsel: kirim pesan, bawa terminal ke depan, interupsi, ganti mode izin, atau hentikan sesi. Pesan adalah instruksi yang dijalankan Claude Code di akhir gilirannya; kontrol lain menekan tombol di terminal sesi (macOS meminta izin sekali agar PhoneDeck dapat mengontrol Terminal atau iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "Kontrol sesi nonaktif. Aktifkan di Pengaturan › Claude Code › Kendalikan sesi yang berjalan dari ponsel.",
      "The session is no longer running": "Sesi tidak lagi berjalan",
      "The computer could not do it. Is the session's terminal still open?": "Komputer tidak dapat melakukannya. Apakah terminal sesi masih terbuka?",
      "Stop session": "Hentikan sesi",
      "Tap again to stop": "Ketuk lagi untuk menghentikan",
      "Session stopped": "Sesi dihentikan",
      "Bring to front": "Bawa ke depan",
      "Interrupt": "Interupsi",
      "Interrupted": "Diinterupsi",
      "Switch mode": "Ganti mode",
      "Mode switched": "Mode diganti",
      "Message for Claude": "Pesan untuk Claude",
      "Send": "Kirim",
      "Sent to Claude": "Terkirim ke Claude",
      "Queued: Claude gets it when it finishes its turn": "Dalam antrean: Claude menerimanya saat gilirannya selesai",
      "Controls": "Kontrol",
      "Waiting for the end of the turn ({n})": "Menunggu akhir giliran ({n})"
    }
  },
  "th": {
    "strings": {
      "s.claude.sessionActions": "ควบคุมเซสชัน Claude Code ที่กำลังทำงานจากโทรศัพท์: ส่งข้อความ นำเทอร์มินัลขึ้นมาด้านหน้า ขัดจังหวะ สลับโหมดสิทธิ์ หรือหยุดเซสชัน ข้อความคือคำสั่งที่ Claude Code จะทำเมื่อจบรอบ ส่วนปุ่มอื่นจะกดแป้นในเทอร์มินัลของเซสชัน (macOS จะขออนุญาตหนึ่งครั้งให้ PhoneDeck ควบคุม Terminal หรือ iTerm2)"
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "การควบคุมเซสชันปิดอยู่ เปิดได้ที่ การตั้งค่า › Claude Code › ควบคุมเซสชันที่กำลังทำงานจากโทรศัพท์",
      "The session is no longer running": "เซสชันไม่ได้ทำงานอยู่แล้ว",
      "The computer could not do it. Is the session's terminal still open?": "คอมพิวเตอร์ทำไม่ได้ เทอร์มินัลของเซสชันยังเปิดอยู่หรือไม่?",
      "Stop session": "หยุดเซสชัน",
      "Tap again to stop": "แตะอีกครั้งเพื่อหยุด",
      "Session stopped": "หยุดเซสชันแล้ว",
      "Bring to front": "นำขึ้นด้านหน้า",
      "Interrupt": "ขัดจังหวะ",
      "Interrupted": "ขัดจังหวะแล้ว",
      "Switch mode": "สลับโหมด",
      "Mode switched": "สลับโหมดแล้ว",
      "Message for Claude": "ข้อความถึง Claude",
      "Send": "ส่ง",
      "Sent to Claude": "ส่งถึง Claude แล้ว",
      "Queued: Claude gets it when it finishes its turn": "อยู่ในคิว: Claude จะได้รับเมื่อจบรอบ",
      "Controls": "การควบคุม",
      "Waiting for the end of the turn ({n})": "รอจบรอบ ({n})"
    }
  },
  "hi": {
    "strings": {
      "s.claude.sessionActions": "फ़ोन से चल रहे Claude Code सत्रों को नियंत्रित करें: संदेश भेजें, टर्मिनल को सामने लाएँ, बाधित करें, अनुमति मोड बदलें या सत्र रोकें। संदेश एक निर्देश है जिसे Claude Code अपनी बारी के अंत में पूरा करता है; बाकी नियंत्रण सत्र के टर्मिनल में कुंजियाँ दबाते हैं (macOS एक बार PhoneDeck को Terminal या iTerm2 नियंत्रित करने की अनुमति माँगता है)।"
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "सत्र नियंत्रण बंद हैं। इन्हें सेटिंग्स › Claude Code › फ़ोन से चल रहे सत्रों को नियंत्रित करें में चालू करें।",
      "The session is no longer running": "सत्र अब नहीं चल रहा है",
      "The computer could not do it. Is the session's terminal still open?": "कंप्यूटर यह नहीं कर सका। क्या सत्र का टर्मिनल अभी भी खुला है?",
      "Stop session": "सत्र रोकें",
      "Tap again to stop": "रोकने के लिए फिर से टैप करें",
      "Session stopped": "सत्र रोका गया",
      "Bring to front": "सामने लाएँ",
      "Interrupt": "बाधित करें",
      "Interrupted": "बाधित किया गया",
      "Switch mode": "मोड बदलें",
      "Mode switched": "मोड बदला गया",
      "Message for Claude": "Claude के लिए संदेश",
      "Send": "भेजें",
      "Sent to Claude": "Claude को भेजा गया",
      "Queued: Claude gets it when it finishes its turn": "कतार में: बारी खत्म होने पर Claude को मिलेगा",
      "Controls": "नियंत्रण",
      "Waiting for the end of the turn ({n})": "बारी के अंत की प्रतीक्षा ({n})"
    }
  },
  "ar": {
    "strings": {
      "s.claude.sessionActions": "التحكم من الهاتف في جلسات Claude Code الجارية: إرسال رسالة، وإحضار الطرفية إلى الأمام، والمقاطعة، وتبديل وضع الأذونات، أو إيقاف الجلسة. الرسالة تعليمات ينفذها Claude Code في نهاية دوره؛ أما عناصر التحكم الأخرى فتضغط مفاتيح في طرفية الجلسة (يطلب macOS مرة واحدة السماح لـ PhoneDeck بالتحكم في Terminal أو iTerm2)."
    },
    "panel": {
      "Session controls are off. Turn them on in Settings › Claude Code › Control running sessions from the phone.": "عناصر التحكم في الجلسة متوقفة. شغّلها من الإعدادات › Claude Code › التحكم من الهاتف في الجلسات الجارية.",
      "The session is no longer running": "الجلسة لم تعد قيد التشغيل",
      "The computer could not do it. Is the session's terminal still open?": "تعذّر على الكمبيوتر تنفيذ ذلك. هل ما زالت طرفية الجلسة مفتوحة؟",
      "Stop session": "إيقاف الجلسة",
      "Tap again to stop": "انقر مرة أخرى للإيقاف",
      "Session stopped": "تم إيقاف الجلسة",
      "Bring to front": "إحضار إلى الأمام",
      "Interrupt": "مقاطعة",
      "Interrupted": "تمت المقاطعة",
      "Switch mode": "تبديل الوضع",
      "Mode switched": "تم تبديل الوضع",
      "Message for Claude": "رسالة إلى Claude",
      "Send": "إرسال",
      "Sent to Claude": "أُرسلت إلى Claude",
      "Queued: Claude gets it when it finishes its turn": "في قائمة الانتظار: سيتلقاها Claude عند انتهاء دوره",
      "Controls": "عناصر التحكم",
      "Waiting for the end of the turn ({n})": "بانتظار نهاية الدور ({n})"
    }
  }
}));
