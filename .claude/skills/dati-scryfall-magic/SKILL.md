---
name: dati-scryfall-magic
description: Come usare Scryfall nel catalogo Magic. Usala quando il lavoro tocca ricerca delle carte, stampe, lingue, immagini, prezzi, valore della collezione o risposte Scryfall salvate per i test.
---

# Dati Scryfall

Scryfall è l'unica fonte esterna di carte, immagini e prezzi. Limiti e campi qui sotto vengono dalla documentazione letta il 30 dicembre 2026: ricontrolla la pagina collegata prima di cambiare il modulo.

## Un solo modulo

Ogni chiamata passa dal modulo Scryfall, che gestisce coda, cache ed errori. Nessun componente chiama `api.scryfall.com` da solo: i limiti valgono per tutta l'app, quindi due code separate li superano.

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
- Le chiamate dal server dichiarano `User-Agent` con nome e versione dell'app e un `Accept` ([requisiti](https://scryfall.com/docs/faqs/i-m-having-trouble-accessing-the-scryfall-api-or-i-m-blocked-17)). Non inserire l'email o altri dati personali di Emanuele.

## Quale chiamata usare

| Bisogno | Chiamata |
| --- | --- |
| Cercare per nome e vedere tutte le stampe | `/cards/search` con `unique=prints` |
| Includere le stampe non inglesi | aggiungere `include_multilingual=true` (di norma è spento) |
| Stampa da set e numero | `/cards/:set/:numero`, con `/it` per l'italiano |
| Molte carte (import, prezzi) | `POST /cards/collection`, massimo 75 per richiesta |

- La ricerca restituisce fino a 175 carte per pagina: gestisci le pagine successive.
- In `/cards/collection` le carte mancanti finiscono in `not_found` e spostano le posizioni. Abbina i risultati per ID o per set e numero, mai per ordine ([documentazione](https://scryfall.com/docs/api/cards/collection)).
- Gli identificatori con il solo `name` o con `oracle_id` restituiscono l'edizione più recente: non usarli per decidere quale stampa possiede l'utente.
- La documentazione di `/cards/collection` non parla della lingua. Per una stampa italiana usa l'ID Scryfall o `/cards/:set/:numero/it`.

## Leggere una carta

- `collector_number` è testo.
- Le finiture sono `nonfoil`, `foil`, `etched`. Nell'app `nonfoil` è "normale".
- `printed_name` è il nome stampato e può mancare: in quel caso mostra `name`, che è in inglese.
- Nelle carte a due facce `image_uris` e `colors` possono mancare sulla carta e trovarsi in ogni elemento di `card_faces`. Scrivi una sola funzione che li legge in entrambi i casi.
- `oracle_id` può mancare sulla carta (layout `reversible_card`): sta sulle facce.

Fonte: [oggetto carta](https://scryfall.com/docs/api/cards).

## Italiano

Scryfall supporta l'italiano (`it`), ma sui set vecchi la copertura è limitata. Se la stampa italiana manca, proponi quella inglese dello stesso set e numero e mantieni la lingua italiana sulla voce, avvisando l'utente.

## Prezzi

- Usa solo i valori in euro: `eur`, `eur_foil`, `eur_etched`, secondo la finitura della voce. Arrivano come testo. Per i calcoli usa centesimi interi, non numeri decimali.
- Prezzo assente significa "senza prezzo", mai zero. Non sostituire il prezzo foil con quello normale.
- Cambiano una volta al giorno: un solo aggiornamento giornaliero, a gruppi di 75.
- Mostra sempre la data del prezzo e, accanto ai totali, quante carte non hanno un prezzo.
- Non salvare lo storico per carta. Nella fase 2 si salva una riga al giorno con il totale.
- Presenta il valore come stima.

**Punto aperto:** la documentazione non dice se le stampe italiane hanno un prezzo. Lo stabilisce la prova tecnica. Se manca, le specifiche prevedono di usare il prezzo della stampa inglese e segnalarlo nell'interfaccia.

## Immagini

- Non ritagliarle, deformarle, ricolorarle o coprirle. Nome dell'artista e copyright restano visibili.
- Non aggiungere loghi o filigrane. Segnala foil e quantità fuori dall'immagine.
- Se usi `art_crop`, mostra artista e copyright nella stessa schermata.
- Carica le immagini degli elenchi solo quando servono e nel formato piccolo.

## Se Scryfall non risponde

La collezione resta consultabile, perché le stampe possedute sono salvate nel database. Mostra che la ricerca non è disponibile. Non presentare un errore di rete come "nessuna carta trovata".

## Test

Usa risposte reali salvate nel repository. Servono almeno: carta normale, carta a due facce, numero con lettere o simboli, finitura etched, stampa italiana, carta senza prezzo, risposta con `not_found`, errore 429.

## Da quali ipotesi dipende

- **I4, carte in italiano e inglese:** ricerca multilingue.
- **I5, fino a 20.000 stampe:** 267 richieste per aggiornare i prezzi, poco più di 2 minuti.
- **I6, prezzi come stima in euro:** Scryfall basta come fonte. Se servono prezzi per vendere, no.
