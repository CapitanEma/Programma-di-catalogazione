# Catalogo Magic

App web per catalogare una collezione personale di carte di Magic: The Gathering. Si usa da computer e da telefono, nella rete locale o tramite VPN.

Per ora si possono cercare le carte e vederne le stampe in italiano, inglese e giapponese. Copie, posizioni ed elenco della collezione arrivano nei passi successivi dell'MVP.

## Avviare l'app

Serve [Docker](https://docs.docker.com/get-started/get-docker/) con Docker Compose. I comandi sono uguali su Windows, macOS e Linux.

1. Copia `.env.example` in un nuovo file `.env` e compila password del database, nome utente e password di accesso.
2. Avvia:

   ```
   docker compose up -d --build
   ```

3. Apri `http://localhost:8080`, oppure `http://<indirizzo del server>:8080` da un altro dispositivo della rete.

Al primo avvio l'app scarica il catalogo di Scryfall (circa 220 MB) e lo importa: servono alcuni minuti, secondo la connessione e il server. Poi lo aggiorna da sola una volta al giorno. Il server deve quindi poter raggiungere internet; se Scryfall non risponde si continua a usare il catalogo già importato.

Lo stesso comando aggiorna l'app dopo aver scaricato una nuova versione: le modifiche al database si applicano da sole all'avvio.

| Per | Comando |
| --- | --- |
| Vedere i messaggi dell'app, per esempio se non parte | `docker compose logs app` |
| Fermare tutto, conservando i dati | `docker compose down` |

**Attenzione:** `docker compose down -v` elimina anche i volumi, quindi tutti i dati.

### Cambiare nome utente o password

Modifica `LOGIN_USERNAME` o `LOGIN_PASSWORD` in `.env` e ripeti `docker compose up -d`. Vale anche se hai dimenticato la password. I dispositivi già collegati devono accedere di nuovo.

`DB_PASSWORD` invece conta solo al primo avvio: per cambiarla dopo bisogna modificarla anche dentro PostgreSQL.

### Spazio su disco

Il database con il catalogo occupa circa 200 MB. Le immagini si scaricano solo quando vengono viste e restano nel volume `images`: 10.000 immagini medie occupano circa 0,9 GB.

### Sicurezza

L'app usa HTTP e non va esposta su internet: raggiungila solo dalla rete locale o tramite VPN.

## Sviluppare

Servono .NET SDK 10 e Docker. Prima di iniziare leggi le skill in `.claude/skills/`.

```
docker run -d --name magic-dev -e POSTGRES_USER=magic_catalog -e POSTGRES_PASSWORD=<password> -p 127.0.0.1:5432:5432 postgres:18
dotnet user-secrets set "Database:Password" "<password>" --project src/MagicCatalog.Web
dotnet user-secrets set "Login:Username" "<nome utente>" --project src/MagicCatalog.Web
dotnet user-secrets set "Login:Password" "<almeno 12 caratteri>" --project src/MagicCatalog.Web
dotnet run --project src/MagicCatalog.Web
```

All'avvio l'app importa il catalogo vero. Per evitarlo aggiungi `--Catalog:AutoUpdate=false` all'ultimo comando.

### Test

```
dotnet test
```

I test avviano da soli un PostgreSQL 18 temporaneo, quindi Docker deve essere attivo. Quelli nel browser usano Chromium: la prima volta, dopo la compilazione, installalo con `pwsh tests/MagicCatalog.Tests/bin/Debug/net10.0/playwright.ps1 install chromium`, oppure indica un Chromium già presente nella variabile `CHROMIUM_PATH`.

I test non contattano Scryfall: usano le poche carte vere salvate in `tests/MagicCatalog.Tests/Data`.

### Modificare il database

```
dotnet tool restore
dotnet ef migrations add <NomeMigrazione> --project src/MagicCatalog.Web --output-dir Data/Migrations
```
