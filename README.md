# MdViewer

Lettore Markdown per Windows **in sola lettura**, come un lettore PDF: apri un `.md` e vedi solo l'anteprima,
diagrammi **Mermaid** compresi. Nessun editor.

## Lingua / Language

Dal menu **⋮ → Lingua** puoi scegliere **Sistema**, **Italiano** o **English**. La scelta viene salvata e si applica subito. Con Sistema, MdViewer segue la lingua di visualizzazione di Windows e usa l’inglese se la lingua non è supportata. Il testo dei documenti resta invariato.

Choose **⋮ → Language → System, Italiano or English**. Your choice takes effect immediately and is saved. System uses Italian on Italian Windows installations and English otherwise. Both installers include both interface languages.

## Funzioni

- Anteprima stile GitHub: tabelle, task list, note a piè di pagina, emoji, HTML semplice, evidenziazione del codice.
- Diagrammi Mermaid offline. Se un diagramma contiene un errore, al suo posto compare il messaggio d'errore e il resto del documento si vede normalmente.
- Indice laterale con la sezione corrente evidenziata.
- Ricerca con Ctrl+F: evidenzia tutte le occorrenze, Invio/F3 per la successiva, Maiusc+Invio/Maiusc+F3 per la precedente, Esc per chiudere.
- Stampa con Ctrl+P ed esportazione PDF con Ctrl+Maiusc+S. La stampa è sempre in tema chiaro.
- Ricarica automatica quando il file cambia su disco, mantenendo la posizione di scroll.
- Link:
  - `#ancora`: scorre alla sezione.
  - `.md` relativo: apre il file nella stessa finestra. Per tornare indietro: Alt+← o il tasto "indietro" del mouse.
  - http(s): si apre nel browser predefinito.
- Immagini relative, anche in cartelle superiori (`../img/x.png`).
- Tema chiaro, scuro o di sistema; zoom (Ctrl +/−/0, Ctrl+rotella).
- Drag & drop di un file sulla finestra.

| Tasto | Azione |
|---|---|
| Ctrl+O | Apri |
| Ctrl+F | Cerca |
| F3 / Maiusc+F3 | Occorrenza successiva / precedente |
| Ctrl +/−/0 | Zoom |
| Ctrl+P | Stampa |
| Ctrl+Maiusc+S | Esporta PDF |
| Ctrl+Maiusc+T | Mostra/nascondi indice |
| F5 | Ricarica |
| Alt+← | Indietro |
| Ctrl+W | Chiudi |

## Installazione

1. Esegui `MdViewer-<versione>-it-IT.msi`. Non servono diritti di amministratore: l'app viene installata in `%LocalAppData%\Programs\MdViewer`.
2. Per renderla l'app predefinita: tasto destro su un file `.md` → **Apri con** → **Scegli un'altra app** → *MdViewer* → **Usa sempre**.
   In alternativa usa il pulsante "Imposta come predefinita" nel banner dell'app, che apre Impostazioni → App predefinite.

> Da Windows 10 nessun installer può impostarsi da solo come app predefinita, perché Windows protegge la scelta dell'utente.
> L'MSI registra MdViewer in "Apri con" e in "App predefinite"; la scelta finale la fa l'utente, una volta sola.

Disinstallazione: Impostazioni → App → MdViewer. Vengono rimossi i file, le chiavi di registro (HKCU) e le
preferenze con la cache in `%LocalAppData%\MdViewer`.

Requisito: **Microsoft Edge WebView2 Runtime**, già presente in Windows 10/11 aggiornati. Il runtime .NET è incluso nell'exe.

## Riga di comando

```text
MdViewer.exe "C:\percorso\file.md"                         apre il file
MdViewer.exe --export-pdf "in.md" "out.pdf"                esporta in PDF senza finestra
```

Codici di uscita di `--export-pdf`:

| Codice | Significato |
|---|---|
| 0 | ok |
| 1 | stampa fallita |
| 2 | argomenti mancanti |
| 3 | errore |
| 4 | timeout |
| 5 | WebView2 assente |
| 6 | crash del renderer |
| 7 | file non trovato |

Diagnostica: con la variabile d'ambiente `MDVIEWER_LOG=<file>`, la console e gli errori della pagina vengono scritti su quel file.

## Sviluppo

- **Struttura**:
  - `src/MdViewer`: app WPF (.NET 10) + WebView2.
  - `Rendering/MarkdownRenderer.cs`: Markdig, che trasforma i blocchi ```` ```mermaid ```` in `<pre class="mermaid">`.
  - `Web/AppAssetServer.cs`: serve gli asset incorporati su `https://app.mdviewer/` e i file del documento su `https://doc-N.mdviewer/`, mappato sulla radice del volume.
  - `Assets/web/`: `viewer.html`, `viewer.css`, `viewer.js` e `vendor/` (vedi `vendor/VERSIONS.md`).
  - `installer/`: MSI per-utente con WiX **v5** (licenza MS-RL). Non aggiornare a WiX v6+ senza aver valutato l'EULA OSMF.
- **Sicurezza**: l'HTML nel Markdown è ammesso, ma la CSP blocca script inline ed event handler. Mermaid gira con `securityLevel: strict`. La navigazione è consentita solo verso la pagina interna. DevTools sono disattivati in Release.

```powershell
pwsh ./build.ps1 -Version 1.1.0          # test + publish single-file + MSI it-IT ed en-US in artifacts\
pwsh tools/make-samples.ps1              # campioni generati (file > 2 MB, BOM)
pwsh tools/smoke-export.ps1 -OutDir C:\temp\pdf   # export PDF dei campioni + errori console
pwsh tools/make-icon.ps1                 # rigenera app.ico
```

## Licenza

MdViewer è distribuito con licenza [MIT](LICENSE).

Le librerie incluse in `src/MdViewer/Assets/web/vendor/` mantengono le proprie licenze: Mermaid (MIT) e highlight.js (BSD-3-Clause). I testi sono nella stessa cartella; le versioni sono in `vendor/VERSIONS.md`.
