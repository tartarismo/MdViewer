---
title: Questo front-matter non deve comparire
author: test
---

# Documento di prova MdViewer

Documento per verificare il rendering: **grassetto**, *corsivo*, ~~barrato~~, `codice inline`, ==evidenziato==,
H~2~O, x^2^, emoji :rocket: :white_check_mark:, tasto <kbd>Ctrl</kbd>+<kbd>F</kbd>.

Vai alla [sezione diagrammi](#diagrammi-mermaid), apri [un altro documento](altro.md),
[una sezione dell'altro documento](altro.md#seconda-sezione),
[una nota in una cartella con accenti](Cartella%20con%20àccenti/nota.md)
o il sito [Mermaid](https://mermaid.js.org). Link automatico: https://www.example.com

## Testo e liste

> Citazione: il viewer è in sola lettura, come un lettore PDF.

1. Primo punto
2. Secondo punto
   - sotto-punto A
   - sotto-punto B
3. Terzo punto

### Task list

- [x] Rendering Markdown
- [x] Diagrammi Mermaid
- [ ] Questa casella non si può spuntare

### Nota a piè di pagina

Questa frase ha una nota[^1].

[^1]: Testo della nota a piè di pagina.

## Tabelle

| Funzione | Stato | Note |
|:---|:---:|---:|
| Anteprima | ✅ | sola lettura |
| Mermaid | ✅ | offline |
| Indice | ✅ | pannello laterale |
| Ricerca | ✅ | Ctrl+F |

## Codice

```csharp
public static string Saluta(string nome)
{
    // Commento
    return $"Ciao {nome}!";
}
```

```sql
SELECT TOP 10 c.Codice, c.RagioneSociale
FROM Clienti c
WHERE c.Attivo = 1
ORDER BY c.RagioneSociale;
```

```json
{ "nome": "MdViewer", "versione": "1.0.0", "readonly": true }
```

## Diagrammi Mermaid

### Flowchart

```mermaid
flowchart LR
    A[Doppio clic su file .md] --> B{MdViewer predefinito?}
    B -- Sì --> C[Anteprima con Mermaid]
    B -- No --> D[Apri con... → Usa sempre]
    D --> C
    C --> E[Stampa / PDF]
```

### Sequence

```mermaid
sequenceDiagram
    participant U as Utente
    participant H as Host WPF
    participant W as WebView2
    U->>H: apre file.md
    H->>H: Markdig → HTML
    H->>W: PostWebMessage(render)
    W->>W: highlight + mermaid.run()
    W-->>H: rendered
    Note over U,W: Nessuna modifica possibile
```

### Gantt

```mermaid
gantt
    title Piano
    dateFormat YYYY-MM-DD
    section Sviluppo
    Viewer      :done,    a1, 2026-12-01, 7d
    Installer   :active,  a2, after a1, 5d
    section Rilascio
    Distribuzione :       a3, after a2, 3d
```

### Diagramma con errore di sintassi

Il riquadro sotto deve mostrare un errore, senza bloccare il resto della pagina.

```mermaid
flowchart TD
    A --> B -->
    questo non è valido ((
```

## Immagini

Immagine relativa:

![Icona](img/icona.png)

## HTML grezzo

<details>
<summary>Clic per espandere</summary>

Contenuto dentro `<details>`.<br>Con un a capo HTML.

</details>

<p align="center">Paragrafo HTML centrato.</p>

<script>document.body.innerHTML = 'SCRIPT ESEGUITO: NON DEVE SUCCEDERE';</script>

<img src="x" onerror="document.body.innerHTML='ONERROR ESEGUITO: NON DEVE SUCCEDERE'">

<a href="javascript:alert('xss')">link javascript (non deve fare nulla)</a>

## Sezione finale

Ultima sezione, per verificare l'indice e lo scroll.

---

Fine del documento.
