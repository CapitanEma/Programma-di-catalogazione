---
name: dati-scryfall-magic
description: Come usare i dati Scryfall nel catalogo Magic. Usala quando il lavoro tocca importazione o aggiornamento del catalogo, ricerca, stampe, lingue, immagini, prezzi o dati Scryfall di prova.
---

# Dati Scryfall

Scryfall è l'unica fonte esterna di carte, immagini e prezzi. L'app ne tiene una copia locale, aggiornata una volta al giorno. **Ricerca, inserimento e consultazione leggono il database e non chiamano mai Scryfall.**

Limiti e campi qui sotto vengono dalla documentazione letta il 30 e 31 dicembre 2026: ricontrolla la pagina collegata prima di cambiare il servizio.

## Chi parla con Scryfall

Solo un servizio sul server, e solo per due motivi: aggiornare il catalogo e scaricare un'immagine mancante. Controller, View e JavaScript non contattano Scryfall; il browser riceve anche le immagini dall'app.

- Limiti: 10 chiamate API al secondo, 2 per `/cards/search`, `/cards/named`, `/cards/random` e `/cards/collection`. I file su `*.scryfall.io` non hanno limiti ([fonte](https://scryfall.com/docs/api/rate-limits)).
- Dopo un errore 429 fermati almeno 30 secondi. Insistere può portare al blocco permanente.
- Ogni chiamata dichiara `User-Agent` con nome e versione dell'app e un `Accept` ([requisiti](https://scryfall.com/docs/faqs/i-m-having-trouble-accessing-the-scryfall-api-or-i-m-blocked-17)). Non inserire l'email o altri dati personali di Emanuele.
- Se una funzione sembra richiedere una chiamata in più, prima cerca il dato nel catalogo locale.

## Aggiornare il catalogo

Fonte: il file "All Cards" ([file completi](https://scryfall.com/docs/api/bulk-data)), che contiene tutte le carte in tutte le lingue, con i prezzi.

1. Leggi da `/bulk-data` la voce `all_cards`. L'indirizzo del file sta in `jsonl_download_uri` e cambia ogni giorno: non scriverlo nel codice. Molte guide citano ancora `download_uri`, che l'API non restituisce più.
2. Confronta `updated_at` con l'ultimo aggiornamento riuscito. Se è uguale, fermati.
3. Leggi il file **a flusso**. È JSONL compresso con gzip, una carta per riga: 219 MB da scaricare, circa 3 GB aperto, 552.458 carte al 31 dicembre 2026. In C# usa `HttpCompletionOption.ResponseHeadersRead`, `GZipStream` e una riga alla volta. Mai `ReadAsStringAsync` o una lista con tutte le carte.
4. Tieni solo `it`, `en`, `ja` e scarta le carte solo digitali (`digital`). Ne restano circa 227.000.
5. Carica in una tabella di appoggio con `COPY` di PostgreSQL, non una riga alla volta con Entity Framework.
6. A file letto per intero, aggiorna la tabella delle stampe in una sola transazione, usando l'ID Scryfall come chiave.
7. Registra data del file, inizio, fine, esito, stampe aggiunte e modificate.

Regole:

- **Se qualcosa fallisce, resta in uso il catalogo precedente.** Confronta i byte scaricati con `compressed_size`. Un file interrotto o con molte meno carte dell'ultima volta è un fallimento, non un catalogo più piccolo.
- **Una stampa posseduta non si elimina mai**, anche se sparisce da Scryfall. Il legame tra voce e stampa deve impedirlo nel database: nessuna eliminazione a cascata.
- Si aggiorna una volta al giorno, e all'avvio se l'ultimo aggiornamento ha più di 24 ore. Gira in background, non blocca l'avvio né la ricerca, e non parte due volte insieme.
- Al primo avvio il catalogo è vuoto: mostra che l'importazione è in corso, non "nessuna carta trovata".
- L'app mostra la data dell'ultimo aggiornamento riuscito.

Misure del 31 dicembre 2026, con il catalogo vero (226.846 stampe, 38.532 carte): importazione in 17 secondi con rete veloce, 360 MB di memoria al massimo, database di 137 MB dopo la prima importazione e 192 MB dopo un aggiornamento. Se modifichi l'importazione, misura di nuovo.

## Cercare nel catalogo locale

- Cerca sia in `name` (inglese) sia in `printed_name` (italiano o giapponese), senza distinguere maiuscole e accenti. Cerca anche per set e numero.
- Fai scegliere prima la carta, poi mostra tutte le sue stampe raggruppate per espansione, riconoscendole da `oracle_id` e non dal nome.
- La ricerca sull'intero catalogo risponde entro 1 secondo: servono indici adatti. Provala con il catalogo vero, non con poche righe. La ricerca legge la tabella `Cards`, una riga per carta con tutti i suoi nomi già normalizzati: risponde in meno di 0,1 secondi anche con un solo carattere giapponese, senza indici a trigrammi.
- Durante la digitazione aspetta una breve pausa e ignora le risposte di ricerche superate.

## Leggere una carta

- `collector_number` è testo.
- Le finiture sono `nonfoil`, `foil`, `etched`. Nell'app `nonfoil` è "normale".
- `printed_name` è il nome stampato e può mancare: in quel caso mostra `name`, che è in inglese. Per le carte giapponesi mostra anche `name` accanto al nome stampato, così si riconoscono e si cercano senza scrivere in giapponese.
- Nelle carte a due facce `image_uris` e `colors` possono mancare sulla carta e trovarsi in ogni elemento di `card_faces`. Scrivi una sola funzione che li legge in entrambi i casi.
- `oracle_id` può mancare sulla carta (layout `reversible_card`): sta sulle facce.

Fonte: [oggetto carta](https://scryfall.com/docs/api/cards).

## Lingue: italiano, inglese, giapponese

La collezione contiene carte in queste tre lingue. I codici Scryfall sono `it`, `en`, `ja`. Sulle carte il giapponese è stampato "JP": salva sempre `ja` ([lingue](https://scryfall.com/docs/api/languages)).

- Sui set vecchi la copertura delle lingue diverse dall'inglese è limitata. Se la stampa italiana o giapponese manca, proponi quella inglese dello stesso set e numero, mantieni la lingua reale sulla voce e avvisa l'utente.
- Se non esiste nemmeno la stampa inglese con lo stesso set e numero, non collegarne una simile: avvisa l'utente e lascia scegliere a lui.
- Con una tastiera giapponese il testo si compone in più passaggi: non avviare la ricerca finché la composizione non è finita (`compositionend`).
- Non scartare le ricerche brevi in giapponese: un nome può avere pochissimi caratteri.

Il nome stampato, sulla carta o sulle sue facce, manca solo sullo 0,7% delle stampe italiane e sullo 0,5% delle giapponesi (31 dicembre 2026). Quelle si trovano con il nome inglese o con set e numero, che devono funzionare sempre. In 199 nomi giapponesi c'è anche la pronuncia tra parentesi, per esempio 脱（だっ）出: la ricerca la ignora.

## Prezzi

I prezzi arrivano con l'aggiornamento del catalogo e si salvano sulla stampa già nell'MVP, con la loro data. Mostrare il valore stimato (F8) è invece fase 2.

- Salva e usa solo i valori in euro: `eur`, `eur_foil`, `eur_etched`, secondo la finitura della voce. Al 31 dicembre 2026 `eur_etched` è vuoto per tutte le stampe importate. Arrivano come testo. Convertili in `decimal` con `CultureInfo.InvariantCulture`, mai in `double`: con le impostazioni italiane il punto può essere letto come separatore delle migliaia.
- Prezzo assente significa "senza prezzo", mai zero. Non sostituire il prezzo foil con quello normale.
- Mostra sempre la data del prezzo e, accanto ai totali, quante carte non hanno un prezzo.
- Non salvare lo storico per carta. Nella fase 2 si salva una riga con il totale per ogni giorno in cui i prezzi vengono aggiornati.
- Presenta il valore come stima.

**Quasi nessuna stampa italiana o giapponese ha un prezzo in euro**: 1,6% e 2,5% al 31 dicembre 2026. In quel caso usa il prezzo della stampa inglese con stesso set, numero e finitura, disponibile per circa il 97%, e segnalalo nell'interfaccia come stima presa dalla stampa inglese. Il ripiego si calcola in lettura: non copiare il prezzo inglese sulla stampa italiana o giapponese, altrimenti non si distinguono più. Se manca anche quello, la carta è senza prezzo.

## Immagini

- Non ritagliarle, deformarle, ricolorarle o coprirle. Nome dell'artista e copyright restano visibili.
- Non aggiungere loghi o filigrane. Segnala foil e quantità fuori dall'immagine.
- Se usi `art_crop`, mostra artista e copyright nella stessa schermata.
- Mostra l'immagine della stampa nella lingua della voce. Se usi quella inglese come ripiego, scrivilo.
- Carica le immagini degli elenchi solo quando diventano visibili e nel formato piccolo.

Come si salvano:

- Il server scarica un'immagine la prima volta che serve, la salva sul suo disco e poi usa sempre quella. Non scaricare tutte le immagini in anticipo.
- Si riscarica solo se Scryfall ne pubblica una nuova: confronta l'indirizzo in `image_uris` con quello salvato.
- Il nome del file deriva da ID Scryfall, faccia e formato, mai da testo inviato dal browser. Il server scarica solo da indirizzi del catalogo su `*.scryfall.io`.
- Scrivi su un file temporaneo e rinominalo alla fine: un download interrotto non deve lasciare un'immagine rovinata.
- La cartella sta in un volume Docker, altrimenti si perde a ogni nuova versione dell'app.
- Se `image_status` vale `placeholder` o `missing`, mostra l'immagine della stampa inglese con stesso set e numero e segnalalo: succede per il 18% delle stampe italiane e il 13% delle giapponesi. Non salvare il segnaposto. Se manca anche l'immagine inglese o il download non riesce, mostra nome, set e numero.
- Un'immagine media pesa circa 90 KB: averle tutte richiederebbe circa 22 GB.

## Se Scryfall non risponde

Ricerca, inserimento e consultazione continuano a funzionare. Mancano solo l'aggiornamento e le immagini mai viste: riprova più tardi, senza bloccare la pagina.

## Test

I test usano un piccolo file di prova con carte reali, salvato nel repository, mai il servizio vero né il file completo. Il campione è JSONL compresso, come il file vero. Servono almeno: carta normale, carta a due facce, numero con lettere o simboli, finitura etched, stampa italiana, stampa giapponese, stampa in un'altra lingua (da scartare), stampa italiana senza prezzo con stampa inglese che ce l'ha, carta senza alcun prezzo, stampa giapponese con segnaposto, carta senza `printed_name`, carta solo digitale (da scartare).

Casi da provare: file già importato, file interrotto a metà, prezzo cambiato, stampa posseduta che sparisce dal file, errore 429, immagine non scaricabile.

## Da quali ipotesi dipende

- **I4, lingue delle carte:** italiano, inglese e giapponese, come indicato da Emanuele il 30 dicembre 2026. Aggiungere una lingua richiede una nuova importazione completa, anche se il file non è cambiato.
- **I6, prezzi come stima in euro:** Scryfall basta come fonte. Se servono prezzi per vendere, no.
