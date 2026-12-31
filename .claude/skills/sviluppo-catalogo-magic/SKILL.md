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
4. Leggi anche `regole-collezione-magic` se tocchi copie, posizioni, import o export, e `dati-scryfall-magic` se tocchi catalogo, ricerca, immagini o prezzi.

## Prima l'MVP

La fase 1 è l'MVP e ha la precedenza su tutto. Si costruisce in quest'ordine, un passo alla volta:

1. **Base:** progetto MVC, PostgreSQL, Docker Compose, login con un solo utente.
2. **Catalogo e ricerca (F1):** importazione del catalogo Scryfall, aggiornamento giornaliero, immagini su richiesta e ricerca locale. Qui si misura anche lo spazio occupato dal database.
3. **Copie e posizioni (F2, F3, F5):** inserimento manuale, modifica, spostamento, eliminazione.
4. **Consultazione (F4):** elenco e filtri.

Nell'MVP le carte si inseriscono solo a mano. Import ed export CSV, valore stimato, completamento dei set, lista dei desideri e annullamento di un import sono fase 2; la fotocamera è fase 3. Non preparare tabelle, schermate o codice per le fasi successive mentre lavori all'MVP.

Fuori dal progetto: uso senza collegamento al server (niente copie locali né service worker) e backup del database, che Emanuele gestisce con script propri. Non aggiungerli.

## Tecnologie

| Parte | Scelta | Stato |
| --- | --- | --- |
| Framework | ASP.NET Core MVC su .NET 10, C# | MVC e ASP.NET Core scelti da Emanuele |
| Interfaccia | View Razor con Bootstrap 5, JavaScript essenziale in moduli | Bootstrap scelto da Emanuele |
| Database | PostgreSQL 18 | PostgreSQL scelto da Emanuele |
| Accesso ai dati | Entity Framework Core con Npgsql | Proposta |
| Login | ASP.NET Core Identity | Proposta |
| Avvio | Docker Compose, con app e database | Proposta |
| Test | xUnit e Playwright | Proposta |

Non sostituire una di queste scelte e non aggiungere un framework JavaScript senza l'accordo di Emanuele. Per ogni altra dipendenza spiega nella consegna perché serve. I costi di mantenimento devono restare il più possibile vicini a zero: non introdurre servizi a pagamento.

## Dove gira

App e database girano su un server in rete locale. Dall'esterno ci si collega con una VPN, che si configura fuori dall'app: il codice non deve conoscerla. Il sistema operativo del server non è indicato, quindi non usare percorsi o comandi validi per un solo sistema. Indirizzi, porte e credenziali arrivano dalla configurazione.

- Nell'MVP l'app usa HTTP. Non forzare il reindirizzamento a HTTPS e non impostare i cookie come solo HTTPS, altrimenti il login non funziona. HTTPS si potrà aggiungere sul server.
- I dati di PostgreSQL, le immagini salvate e le chiavi di Data Protection di ASP.NET Core stanno in volumi Docker. Senza quello delle chiavi, ricreare il container disconnette l'utente.
- La porta di PostgreSQL non va aperta a tutta la rete se non serve.

## Struttura del codice

- **Model:** le regole di dominio (somma delle copie, spostamenti e, dalla fase 2, import e valore) stanno in un progetto C# separato, che non dipende da ASP.NET Core né da Entity Framework. Così si provano senza interfaccia e senza database.
- **Controller:** ricevono la richiesta, chiamano i servizi e scelgono la View. Niente regole di dominio e niente query.
- **View:** ricevono un ViewModel già pronto e non accedono al database. Non passare alle View le entità di Entity Framework.
- **Scryfall:** solo un servizio sul server contatta Scryfall, per aggiornare il catalogo e scaricare le immagini mancanti. Ricerche e pagine usano il database.
- **Database:** lo schema cambia solo con migrazioni di Entity Framework versionate nel repository, mai a mano. Non modificare una migrazione già unita a `develop`: aggiungine una nuova. Rileggi il codice generato: rinominare una proprietà può diventare un'eliminazione con perdita di dati.
- **File dell'interfaccia:** Bootstrap, stili e script sono serviti dall'app, non da siti esterni.
- **JavaScript:** solo per ricerca, scelta della stampa e filtri. Le regole di dominio restano in C#: non riscriverle nel browser.

## Accesso e sicurezza

- Il login è richiesto per tutta l'app in modo predefinito; si apre solo ciò che serve per accedere. Non affidarti al ricordarti `[Authorize]` su ogni controller.
- La registrazione di nuovi utenti è disattivata e l'app non è esposta su internet: si raggiunge solo dalla rete locale e tramite VPN.
- Ogni richiesta che modifica dati usa POST e il token antifalsificazione, anche quando parte da JavaScript.
- I testi che arrivano da fuori (Scryfall, note, in futuro i CSV) non passano da `Html.Raw`.
- Nessuna password o chiave nel repository, nemmeno in `appsettings.json` o nel file di Docker Compose. Aggiungi un file di esempio senza valori veri.

## Lingua

- Interfaccia, messaggi di errore, documenti e testi delle pull request: italiano. Le carte invece sono in italiano, inglese e giapponese.
- Nomi nel codice e nel database: inglese. È una convenzione proposta da questa skill, non dalle specifiche.
- Usa sempre gli stessi termini:

| Specifiche | Codice |
| --- | --- |
| Stampa | `Printing` |
| Voce di collezione | `CollectionEntry` |
| Posizione | `Location` |
| Finitura | `Finish` |
| Condizione | `Condition` |

## Test

- Ogni funzione ha almeno un test sul proprio criterio di accettazione, con il codice nel nome: `F3: spostare 2 copie su 5 ne lascia 3`.
- Logica di dominio con xUnit, percorsi principali con Playwright.
- Vincoli, transazioni e query si provano su PostgreSQL vero, non sul database in memoria di Entity Framework, che non applica le stesse regole.
- I test usano un piccolo campione di dati Scryfall salvato nel repository, mai il servizio reale.
- Quando correggi un errore, scrivi prima il test che lo riproduce.
- Non disattivare e non indebolire un test per farlo passare.

## Quando una funzione è finita

- [ ] Il criterio di accettazione è verificato da un test.
- [ ] La compilazione non dà avvisi nuovi e tutti i test passano.
- [ ] Le migrazioni si applicano sia a un database vuoto sia a quello della versione precedente.
- [ ] L'hai provata nell'app avviata, anche con schermo largo 360 pixel.
- [ ] Gli errori possibili (server o database non raggiungibile, Scryfall fermo, dati non validi) mostrano un messaggio in italiano.
- [ ] La ricerca sull'intero catalogo e i filtri su 20.000 voci di prova rispondono entro 1 secondo.

## Consegna

Parti da `develop` aggiornato e lavora su un ramo separato, una funzione o una correzione alla volta. Apri la pull request verso `develop`, non verso `main`, che su GitHub è il ramo predefinito: indica la base in modo esplicito. Nella consegna scrivi: che cosa può fare ora Emanuele, quale funzione copre, come l'hai verificata, quali ipotesi hai usato e che cosa resta aperto. Se un controllo non è stato eseguito o non passa, dillo.

Ogni pull request si unisce solo dopo l'approvazione dell'agente revisore e quella di Emanuele, entrambe sull'ultimo commit: le regole sono in `revisione-pull-request`. Non revisionare il tuo lavoro, non pubblicare approvazioni a nome dell'agente revisore e non unire di tua iniziativa. Se la revisione chiede modifiche, correggi sullo stesso ramo oppure rispondi spiegando perché il problema non c'è.

Se durante il lavoro una scelta cambia, proponi la modifica alle specifiche nella stessa consegna.
