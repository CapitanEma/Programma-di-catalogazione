---
name: regole-collezione-magic
description: Regole sui dati del catalogo Magic. Usala quando il lavoro tocca copie possedute, quantità, finiture, condizioni, posizioni, spostamenti, import o export CSV, annullamenti o le relative tabelle.
---

# Regole della collezione

Riferimento: "Modello dei dati" e "Formato CSV" nelle [specifiche](https://claude.ai/artifact/EhHe89btwLXRtVsiwKKgwy). Il metodo di lavoro è in `sviluppo-catalogo-magic`.

## Stampa e voce sono cose diverse

La **stampa** descrive una carta pubblicata (set, numero, lingua, immagini, prezzi). È una copia dei dati Scryfall e non si modifica a mano. La **voce di collezione** descrive le copie possedute. Si salvano solo le stampe possedute o desiderate, non tutto il catalogo di Magic.

## Quando due copie sono la stessa voce

Solo se coincidono **tutti** questi campi: stampa, finitura, condizione, lingua, posizione, note, prezzo di acquisto, data di acquisto.

- Se coincidono, si somma la quantità. Se uno è diverso, è un'altra voce.
- Due campi vuoti coincidono. In Postgres un vincolo di unicità normale considera diversi due `NULL`: usa `NULLS NOT DISTINCT` (con Npgsql, `AreNullsDistinct(false)` sull'indice), altrimenti nascono doppioni.
- La regola vale ovunque: aggiunta, modifica, spostamento, import. Scrivila in un solo punto.
- Il vincolo deve esistere anche nel database.
- Le note fanno parte del confronto, ma un indice PostgreSQL rifiuta valori troppo lunghi: fissa una lunghezza massima e avvisa l'utente quando la supera.
- Tratta note vuote e note assenti come lo stesso valore.

## Valori ammessi

| Campo | Regola |
| --- | --- |
| Quantità | Intero, almeno 1. A zero la voce si elimina |
| Finitura | normale, foil, etched; deve esistere per quella stampa |
| Condizione | MT, NM, EX, GD, LP, PL, PO; iniziale NM |
| Lingua | `it`, `en`, `ja`; si salva sulla voce, anche se la stampa ne ha una |
| Posizione | Obbligatoria; se manca, "Da sistemare" |
| Numero di collezione | Testo, mai numero: può contenere lettere e simboli |

Se la stampa italiana o giapponese manca su Scryfall, collega la stampa inglese con lo stesso set e numero e lascia la lingua reale (`it` o `ja`) sulla voce. Le altre lingue non sono previste: se un import ne contiene una, mostra la riga nell'anteprima e lascia decidere l'utente.

## Posizioni

- Il nome è unico. I tipi sono raccoglitore, scatola, mazzo, altro.
- "Da sistemare" esiste sempre e non si può eliminare.
- Una posizione con carte si elimina solo dopo aver scelto dove spostarle.

## Operazioni tutto o niente

Import e spostamenti riescono per intero o non cambiano nulla. Esegui l'intera operazione in una sola transazione del database. Con Entity Framework, un solo `SaveChanges` è già una transazione; se l'operazione ne richiede più di uno, aprine una esplicita.

Esempio di spostamento: 2 copie su 5 dal raccoglitore alla scatola. Il raccoglitore resta a 3. Se nella scatola c'è già la stessa voce, la sua quantità cresce di 2; altrimenti nasce una voce da 2. Il totale prima e dopo è uguale.

## Import CSV

1. Leggi il file senza salvare nulla.
2. Riconosci le colonne di ManaBox. La sua guida elenca nome, codice o nome del set, quantità, foil, numero, lingua, condizione, prezzo e valuta di acquisto, ID Scryfall. Alcune intestazioni hanno varianti (`Card number` o `Collector number`). La guida non elenca i valori ammessi: verificali su un'esportazione reale di Emanuele prima di fissarli nel codice.
3. Identifica ogni riga in quest'ordine: ID Scryfall, poi set e numero, poi nome e set.
4. Se la lingua della riga non coincide con quella della stampa trovata, cerca la stampa nella lingua della riga; se manca, applica il ripiego sull'inglese e segnalalo nell'anteprima.
5. Mostra l'anteprima: righe riconosciute, righe con più stampe possibili, righe non riconosciute.
6. Per le righe ambigue sceglie l'utente. Non scegliere una stampa al suo posto.
7. Salva solo dopo la conferma. Se l'utente chiude l'anteprima, non cambia nulla.

Nessuna riga si perde in silenzio: riconosciute + ambigue + non riconosciute = righe del file. Per ogni riga non riconosciuta mostra numero di riga e motivo. Un valore sconosciuto (condizione, lingua, finitura) è un problema da mostrare, non da sostituire con il valore iniziale.

Corrispondenza delle condizioni ManaBox, da confermare sul file reale: mint MT, near_mint NM, excellent EX, good GD, light_played LP, played PL, poor PO.

Leggi il file come UTF-8 e controlla che i nomi giapponesi restino leggibili. Se la codifica è diversa, avvisa: non salvare nomi illeggibili.

## Annullare un import (fase 2)

Non fa parte dell'MVP, e nemmeno la tabella delle importazioni. Nell'MVP la protezione è l'anteprima: scrivi lì, prima della conferma, quante copie verranno aggiunte.

Quando si realizzerà: togli solo le quantità aggiunte da quell'import, non le copie che c'erano già.

**Punto aperto:** le specifiche non dicono che cosa fare se, dopo l'import, quelle copie sono state spostate, modificate o eliminate. Chiedi a Emanuele prima di realizzarlo. Non toccare mai altre voci per far tornare i conti.

## Export CSV (fase 2)

Il file esportato, reimportato in un catalogo vuoto, deve ricreare la stessa collezione. Le colonne di ManaBox non bastano: servono anche nome e tipo della posizione, note, data di acquisto e la finitura etched. Aggiungi colonne proprie e falle riconoscere all'import.

L'export contiene tutta la collezione, non solo le voci filtrate. Non sostituisce il backup del database, che Emanuele gestisce con script propri.

## Numeri e date nei CSV

Vale già per l'import dell'MVP. Prezzi e date nel file hanno un formato fisso, indipendente dalla lingua del computer: in C# usa `CultureInfo.InvariantCulture` sia in lettura sia in scrittura. Con le impostazioni italiane `1.50` può essere letto come 150.

## Casi da provare sempre

- La stessa voce aggiunta due volte, con note e dati di acquisto vuoti.
- Spostamento parziale, totale e verso una posizione che ha già la stessa voce.
- Modifica che rende una voce uguale a un'altra: si fondono.
- Import interrotto da un errore a metà: nessun cambiamento.
- Import con la stessa carta su due righe.
- Import con virgole, virgolette, accenti, caratteri giapponesi e a capo nei campi; dalla fase 2 anche export e reimport.
- La stessa carta in italiano, inglese e giapponese: tre voci distinte, anche quando due usano la stessa stampa inglese come ripiego.

## Da quali ipotesi dipende

- **I3, un solo utente:** nessun campo proprietario condiviso né ruoli.
- **I4, lingue delle carte:** italiano, inglese e giapponese, come indicato da Emanuele il 30 dicembre 2026.
- **I5, fino a 20.000 stampe:** dimensione dei dati di prova.

Se una di queste cambia nelle specifiche, aggiorna questa skill.
