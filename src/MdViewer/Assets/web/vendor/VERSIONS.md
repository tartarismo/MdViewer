# Librerie JavaScript incluse (offline, nessuna CDN)

| File | Pacchetto npm | Versione | Licenza |
|---|---|---|---|
| `mermaid.min.js` | `mermaid` (`dist/mermaid.min.js`) | 11.17.2 | MIT (`LICENSE-mermaid.txt`) |
| `highlight.min.js` | `@highlightjs/cdn-assets` | 11.13.0 | BSD-3-Clause (`LICENSE-highlightjs.txt`) |
| `hljs-light.min.css` | `@highlightjs/cdn-assets` `styles/github.min.css` | 11.13.0 | BSD-3-Clause |
| `hljs-dark.min.css` | `@highlightjs/cdn-assets` `styles/github-dark.min.css` | 11.13.0 | BSD-3-Clause |

Aggiornamento: `npm pack mermaid@11 @highlightjs/cdn-assets@11` in una cartella temporanea,
estrarre e copiare solo i file sopra, aggiornare questa tabella, poi `tools/smoke-export.ps1`.
