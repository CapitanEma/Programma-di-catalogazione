---
name: regole-collezione-magic
description: Regole sui dati del catalogo Magic. Usala quando il lavoro tocca inserimento delle carte, copie possedute, quantità, finiture, condizioni, posizioni, spostamenti, import o export CSV, annullamenti o le relative tabelle.
---

# Regole della collezione

Riferimento: "Come si aggiunge una carta" e "Modello dei dati" nelle [specifiche](https://claude.ai/artifact/EhHe89btwLXRtVsiwKKgwy). Il metodo di lavoro è in `sviluppo-catalogo-magic`.

## Stampa e voce sono cose diverse

La **stampa** descrive una carta pubblicata (set, numero, lingua, immagini, prezzi). Viene dalla copia locale del catalogo Scryfall, in italiano, inglese e giapponese, e non si modifica a mano. La **voce di collezione** descrive le copie possedute. L'aggiornamento del catalogo non tocca mai le voci, e una stampa posseduta non si elimina mai.

## Quando due copie sono la stessa voce

Solo se coincidono **tutti** questi campi: stampa, finitura, condizione, lingua, posizione, note, prezzo di acquisto, data di acquisto.

- Se coincidono, si somma la quantità. Se uno è diverso, è un'altra voce.
- Due campi vuoti coincidono. In Postgres un vincolo di unicità normale considera diversi due `NULL`: usa `NULLS NOT DISTINCT` (con Npgsql, `AreNullsDistinct(false)` sull'indice), altrimenti nascono doppioni.
- La regola vale ovunque: aggiunta, modifica, spostamento e, in futuro, import. Scrivila in un solo punto.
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

Se la stampa italiana o giapponese manca su Scryfall, collega la stampa inglese con lo stesso set e numero e lascia la lingua reale (`it` o `ja`) sulla voce. Le altre lingue non sono previste.

## Posizioni

- Il nome è unico. I tipi sono raccoglitore, scatola, mazzo, altro.
- "Da sistemare" esiste sempre e non si può eliminare.
- Una posizione con carte si elimina solo dopo aver scelto dove spostarle.

## Operazioni tutto o niente

Aggiunte e spostamenti riescono per intero o non cambiano nulla. Esegui l'intera operazione in una sola transazione del database. Con Entity Framework, un solo `SaveChanges` è già una transazione; se l'operazione ne richiede più di uno, aprine una esplicita.

Esempio di spostamento: 2 copie su 5 dal raccoglitore alla scatola. Il raccoglitore resta a 3. Se nella scatola c'è già la stessa voce, la sua quantità cresce di 2; altrimenti nasce una voce da 2. Il totale prima e dopo è uguale.

## Aggiungere una carta (F2)

È l'unico modo di inserire carte nell'MVP:

1. L'utente cerca la carta per nome, oppure per set e numero.
2. Sceglie l'espansione tra quelle in cui la carta è uscita.
3. Sceglie l'illustrazione tra le stampe di quell'espansione, mostrate con immagine e numero. Se la stampa è una sola, è già selezionata.
4. Indica il numero di copie e salva.

Per salvare basta il numero di copie. Gli altri campi sono già compilati e si possono cambiare: condizione NM, lingua della stampa scelta, posizione "Da sistemare", finitura normale. Questi valori iniziali sono una proposta delle specifiche.

- Se la stampa non esiste in finitura normale, proponi una finitura che esiste: un valore iniziale non valido bloccherebbe il salvataggio.
- La stessa stampa può comparire in più lingue: mostra la lingua, non presentarle come illustrazioni diverse.
- Se l'utente cambia la lingua, collega la stampa in quella lingua; se manca, applica il ripiego sull'inglese descritto sopra.
- Il browser invia l'ID Scryfall e i campi della voce, non i dati della carta: quelli li legge il server dal catalogo locale. Se l'ID non esiste nel catalogo, rifiuta il salvataggio.
- Un doppio clic su "Salva" non deve aggiungere le copie due volte.
- Dopo il salvataggio conferma che cosa è stato aggiunto e torna alla ricerca, pronta per la carta successiva.

## CSV (fase 2)

Import (F6), export (F7) e annullamento di un import non fanno parte dell'MVP: niente codice, tabelle o schermate dedicate.

**Punto aperto:** la struttura del file la definisce Emanuele. Non sceglierne una e non dare per scontato il formato di un'altra app. Prima di sviluppare F6 leggi le specifiche e, se manca ancora, chiedila.

Quando si svilupperanno, valgono già questi criteri delle specifiche:

- Le righe non riconosciute sono elencate, nessuna si perde in silenzio, e nulla si salva prima della conferma.
- Il file esportato, reimportato in un catalogo vuoto, ricrea la stessa collezione.

**Altro punto aperto:** le specifiche non dicono che cosa succede se si annulla un import dopo aver spostato, modificato o eliminato quelle copie. Chiedi a Emanuele prima di realizzarlo.

## Casi da provare sempre

- La stessa voce aggiunta due volte, con note e dati di acquisto vuoti: una sola voce, quantità sommata.
- Aggiunta indicando solo il numero di copie.
- Carta con una sola stampa nell'espansione e carta con più illustrazioni.
- Stampa che esiste solo foil.
- Quantità zero, negativa o non numerica: rifiutata con un messaggio.
- Spostamento parziale, totale e verso una posizione che ha già la stessa voce.
- Modifica che rende una voce uguale a un'altra: si fondono.
- Errore a metà di un'aggiunta o di uno spostamento: nessun cambiamento.
- La stessa carta in italiano, inglese e giapponese: tre voci distinte, anche quando due usano la stessa stampa inglese come ripiego.

## Da quali ipotesi dipende

- **I3, un solo utente:** nessun campo proprietario condiviso né ruoli.
- **I4, lingue delle carte:** italiano, inglese e giapponese, come indicato da Emanuele il 30 dicembre 2026.
- **I5, fino a 20.000 stampe:** dimensione dei dati di prova.

Se una di queste cambia nelle specifiche, aggiorna questa skill.
