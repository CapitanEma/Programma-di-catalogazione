---
name: sviluppo-catalogo-magic
description: Metodo di lavoro per il catalogo di carte Magic di Emanuele. Usala prima di progettare, scrivere, correggere o revisionare qualsiasi parte dell'app, del database o dei test.
---

# Sviluppare il catalogo Magic

Le [specifiche tecniche](https://claude.ai/artifact/EhHe89btwLXRtVsiwKKgwy) dicono che cosa costruire. Questa skill dice come. Se si contraddicono, valgono le specifiche: segnala la differenza a Emanuele. Se non riesci ad aprire le specifiche, chiedi l'accesso e non andare a memoria.

## Prima di scrivere codice

1. Leggi nelle specifiche la funzione richiesta (F1, F2, ...) e il suo criterio di accettazione.
2. Controlla la fase. Se la funzione appartiene a una fase successiva, chiedi conferma prima di anticiparla.
3. Controlla "Scelte e ipotesi" e "Rischi e punti aperti". Se il lavoro dipende da un'ipotesi non confermata e cambiare idea dopo costerebbe molto, chiedi. Altrimenti procedi e dichiara l'ipotesi nella consegna.
4. Leggi anche `regole-collezione-magic` se tocchi copie, posizioni, import o export, e `dati-scryfall-magic` se tocchi ricerca, immagini o prezzi.

La prova tecnica viene prima della fase 1: ricerca in italiano e in giapponese, prezzi delle stampe italiane e giapponesi e un import di esempio, con carte reali.

## Tecnologie

TypeScript strict, React con Vite (PWA), Supabase (Postgres), IndexedDB per la copia locale, Vitest e Playwright. Sono le scelte proposte nelle specifiche. Non aggiungere un'alternativa a una di queste senza l'accordo di Emanuele. Per ogni altra dipendenza spiega nella consegna perché serve.

L'hosting non era ancora deciso quando questa skill è stata scritta: controlla le specifiche.

## Struttura del codice

- **Dominio:** somma delle copie, spostamenti, import e valore stanno in moduli che non importano né React né Supabase. Così si provano senza interfaccia e senza rete.
- **Scryfall:** tutte le chiamate passano da un unico modulo.
- **Database:** lo schema cambia solo con una migrazione versionata nel repository, mai a mano dal pannello di Supabase. Non modificare una migrazione già applicata: aggiungine una nuova.
- **Accesso:** ogni tabella con dati della collezione ha la Row Level Security attiva e regole che richiedono il login. Nascondere un dato nell'interfaccia non lo protegge.
- **Segreti:** nessuna chiave privata nel repository o nel codice inviato al browser. La chiave `service_role` di Supabase ignora le regole di accesso, quindi si usa solo nelle funzioni lato server.
- **Senza rete:** l'app è in sola lettura. Disattiva i comandi di modifica e spiega il motivo; non accodare modifiche da inviare dopo.

## Lingua

- Interfaccia, messaggi di errore, documenti e testi delle pull request: italiano. Le carte invece sono in italiano, inglese e giapponese.
- Nomi nel codice e nel database: inglese. È una convenzione proposta da questa skill, non dalle specifiche.
- Usa sempre gli stessi termini:

| Specifiche | Codice |
| --- | --- |
| Stampa | `printing` |
| Voce di collezione | `collectionEntry` |
| Posizione | `location` |
| Importazione | `importBatch` |
| Desiderio | `wish` |
| Finitura | `finish` |
| Condizione | `condition` |

## Test

- Ogni funzione ha almeno un test sul proprio criterio di accettazione, con il codice nel nome: `F3: spostare 2 copie su 5 ne lascia 3`.
- Logica di dominio con Vitest, percorsi principali con Playwright.
- I test usano risposte Scryfall salvate nel repository, mai il servizio reale.
- Quando correggi un errore, scrivi prima il test che lo riproduce.
- Non disattivare e non indebolire un test per farlo passare.

## Quando una funzione è finita

- [ ] Il criterio di accettazione è verificato da un test.
- [ ] Test, controllo dei tipi e lint passano.
- [ ] L'hai provata nell'app avviata, anche con schermo largo 360 pixel.
- [ ] Gli errori possibili (rete assente, Scryfall fermo, dati non validi) mostrano un messaggio in italiano.
- [ ] Per filtri ed elenchi: risposta entro 1 secondo con 20.000 voci di prova.

## Consegna

Parti da `develop` aggiornato e lavora su un ramo separato, una funzione o una correzione alla volta. Apri la pull request verso `develop`, non verso `main`, che su GitHub è il ramo predefinito: indica la base in modo esplicito. Nella consegna scrivi: che cosa può fare ora Emanuele, quale funzione copre, come l'hai verificata, quali ipotesi hai usato e che cosa resta aperto. Se un controllo non è stato eseguito o non passa, dillo.

Se durante il lavoro una scelta cambia, proponi la modifica alle specifiche nella stessa consegna.
