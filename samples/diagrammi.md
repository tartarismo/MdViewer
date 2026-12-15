# Diagrammi (verifica temi)

```mermaid
flowchart LR
    A[Apri .md] --> B{Predefinito?}
    B -- Sì --> C[Anteprima]
    B -- No --> D[Apri con…]
    D --> C
```

```mermaid
sequenceDiagram
    Utente->>MdViewer: doppio clic
    MdViewer-->>Utente: anteprima
    Note right of MdViewer: sola lettura
```

```mermaid
pie title Formati
    "Markdown" : 70
    "Testo" : 20
    "Altro" : 10
```
