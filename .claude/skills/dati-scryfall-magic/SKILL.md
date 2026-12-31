---
name: dati-scryfall-magic
description: Come usare Scryfall nel catalogo Magic. Usala quando il lavoro tocca ricerca delle carte, stampe, lingue, immagini, prezzi, valore della collezione o risposte Scryfall salvate per i test.
---

# Dati Scryfall

Scryfall è l'unica fonte esterna di carte, immagini e prezzi. Limiti e campi qui sotto vengono dalla documentazione letta il 30 dicembre 2026: ricontrolla la pagina collegata prima di cambiare il servizio.

## Un solo servizio

Ogni chiamata passa dal servizio Scryfall sul server, che gestisce coda, cache ed errori. Controller, View e JavaScript non chiamano mai `api.scryfall.com`: il browser scarica solo le immagini.

I limiti valgono per tutta l'app, quindi la coda è una sola, condivisa da tutte le funzioni: ricerca, inserimento e, dalla fase 2, import e prezzi. In ASP.NET Core registrala come singleton: un client HTTP tipizzato viene ricreato a ogni uso e, da solo, non ricorda le chiamate precedenti.

## Limiti

| Chiamate | Massimo |
| --- | --- |
| `/cards/search`, `/cards/named`, `/cards/random`, `/cards/collection` | 2 al secondo |
| Altre chiamate API | 10 al secondo |
| File su `*.scryfall.io` (immagini) | nessun limite |

Fonte: [limiti di Scryfall](https://scryfall.com/docs/api/rate-limits).

- Dopo un errore 429 ferma tutta la coda per almeno 30 secondi. Insistere può portare al blocco permanente.
- Conserva i dati scaricati per almeno 24 ore.
- Durante la digitazione aspetta una breve pausa prima di cercare e ignora le risposte di ricerche superate.
- Tutte le chiamate dichiarano `User-Agent` con nome e versione dell'app e un `Accept` ([requisiti](https://scryfall.com/docs/faqs/i-m-having-trouble-accessing-the-scryfall-api-or-i-m-blocked-17)). Non inserire l'email o altri dati personali di Emanuele.

## Quale chiamata usare

| Bisogno | Chiamata |
| --- | --- |
| Cercare per nome e vedere tutte le stampe | `/cards/search` con `unique=prints` |
| Includere le stampe non inglesi | aggiungere `include_multilingual=true` (di norma è spento) |
| Stampa da set e numero | `/cards/:set/:numero`, con `/it` per l'italiano e `/ja` per il giapponese |
| Molte carte (dalla fase 2: import, prezzi) | `POST /cards/collection`, massimo 75 per richiesta |

- Per l'inserimento servono tutte le stampe della carta scelta, raggruppate per espansione. La ricerca restituisce fino a 175 carte per pagina: leggi anche le pagine successive, altrimenti alle carte ristampate molte volte mancano delle espansioni.
- Un nome cercato può corrispondere a carte diverse. Fai scegliere prima la carta, poi mostra solo le sue stampe, riconoscendole da `oracle_id`.
- In `/cards/collection` le carte mancanti finiscono in `not_found` e spostano le posizioni. Abbina i risultati per ID o per set e numero, mai per ordine ([documentazione](https://scryfall.com/docs/api/cards/collection)).
- Gli identificatori con il solo `name` o con `oracle_id` restituiscono l'edizione più recente: non usarli per decidere quale stampa possiede l'utente.
- La documentazione di `/cards/collection` non parla della lingua. Per una stampa italiana o giapponese usa l'ID Scryfall oppure `/cards/:set/:numero/it` o `/ja`. Controlla sempre che `lang` nella risposta sia la lingua richiesta.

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

**Punto aperto:** la documentazione letta non dice se la ricerca trova una carta dal nome stampato in italiano o in giapponese. Va verificato nel passo 2 dell'MVP per entrambe le lingue. La ricerca per set e numero deve funzionare sempre.

## Prezzi

Il valore stimato (F8) è fase 2. Nell'MVP si verifica solo, con carte reali, quali stampe hanno un prezzo: niente aggiornamento programmato e niente totali. Quando si realizza F8:

- Usa solo i valori in euro: `eur`, `eur_foil`, `eur_etched`, secondo la finitura della voce. Arrivano come testo. Convertili in `decimal` con `CultureInfo.InvariantCulture`, mai in `double`: con le impostazioni italiane il punto può essere letto come separatore delle migliaia.
- Prezzo assente significa "senza prezzo", mai zero. Non sostituire il prezzo foil con quello normale.
- Cambiano una volta al giorno: aggiornali all'avvio se hanno più di 24 ore, poi una volta al giorno, a gruppi di 75. L'aggiornamento gira in background e non blocca l'avvio dell'app.
- Mostra sempre la data del prezzo e, accanto ai totali, quante carte non hanno un prezzo.
- Non salvare lo storico per carta. Nella fase 2 si salva una riga con il totale per ogni giorno in cui i prezzi vengono aggiornati.
- Presenta il valore come stima.

**Punto aperto:** la documentazione non dice se le stampe italiane e giapponesi hanno un prezzo. Lo stabilisce il passo 2 dell'MVP, lingua per lingua. Se manca, le specifiche prevedono di usare il prezzo della stampa inglese e segnalarlo nell'interfaccia: una carta giapponese può valere molto di più o di meno di quella inglese.

## Immagini

- Non ritagliarle, deformarle, ricolorarle o coprirle. Nome dell'artista e copyright restano visibili.
- Non aggiungere loghi o filigrane. Segnala foil e quantità fuori dall'immagine.
- Se usi `art_crop`, mostra artista e copyright nella stessa schermata.
- Mostra l'immagine della stampa nella lingua della voce. Se usi quella inglese come ripiego, scrivilo.
- `image_status` può valere `missing` o `placeholder`: in quel caso mostra nome, set e numero, non un riquadro vuoto.
- Carica le immagini degli elenchi solo quando servono e nel formato piccolo.

## Se Scryfall non risponde

La collezione resta consultabile, perché le stampe possedute sono salvate nel database. Mostra che la ricerca non è disponibile. Non presentare un errore di rete come "nessuna carta trovata".

## Test

Usa risposte reali salvate nel repository. Servono almeno: carta normale, carta a due facce, numero con lettere o simboli, finitura etched, stampa italiana, stampa giapponese, stampa che manca nella lingua richiesta, carta senza prezzo, risposta con `not_found`, errore 429.

## Da quali ipotesi dipende

- **I4, lingue delle carte:** italiano, inglese e giapponese, come indicato da Emanuele il 30 dicembre 2026.
- **I5, fino a 20.000 stampe:** 267 richieste per aggiornare i prezzi, poco più di 2 minuti.
- **I6, prezzi come stima in euro:** Scryfall basta come fonte. Se servono prezzi per vendere, no.
