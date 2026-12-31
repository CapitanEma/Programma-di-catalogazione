# Catalogo Magic

App web per catalogare una collezione personale di carte di Magic: The Gathering. Si usa da computer e da telefono, nella rete locale o tramite VPN.

Per ora contiene la base: login con un solo utente e database. Ricerca delle carte, copie e posizioni arrivano nei passi successivi dell'MVP.

## Avviare l'app

Serve [Docker](https://docs.docker.com/get-started/get-docker/) con Docker Compose. I comandi sono uguali su Windows, macOS e Linux.

1. Copia `.env.example` in un nuovo file `.env` e compila password del database, nome utente e password di accesso.
2. Avvia:

   ```
   docker compose up -d --build
   ```

3. Apri `http://localhost:8080`, oppure `http://<indirizzo del server>:8080` da un altro dispositivo della rete.

Lo stesso comando aggiorna l'app dopo aver scaricato una nuova versione: le modifiche al database si applicano da sole all'avvio.

| Per | Comando |
| --- | --- |
| Vedere i messaggi dell'app, per esempio se non parte | `docker compose logs app` |
| Fermare tutto, conservando i dati | `docker compose down` |

**Attenzione:** `docker compose down -v` elimina anche i volumi, quindi tutti i dati.

### Cambiare nome utente o password

Modifica `LOGIN_USERNAME` o `LOGIN_PASSWORD` in `.env` e ripeti `docker compose up -d`. Vale anche se hai dimenticato la password. I dispositivi già collegati devono accedere di nuovo.

`DB_PASSWORD` invece conta solo al primo avvio: per cambiarla dopo bisogna modificarla anche dentro PostgreSQL.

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

### Test

```
dotnet test
```

I test avviano da soli un PostgreSQL 18 temporaneo, quindi Docker deve essere attivo. Quelli nel browser usano Chromium: la prima volta, dopo la compilazione, installalo con `pwsh tests/MagicCatalog.Tests/bin/Debug/net10.0/playwright.ps1 install chromium`, oppure indica un Chromium già presente nella variabile `CHROMIUM_PATH`.

### Modificare il database

```
dotnet tool restore
dotnet ef migrations add <NomeMigrazione> --project src/MagicCatalog.Web --output-dir Data/Migrations
```
