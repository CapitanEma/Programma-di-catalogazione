using MagicCatalog.Web.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace MagicCatalog.Web.Catalog;

/// <summary>
/// Aggiorna la copia locale del catalogo Scryfall. Il file si carica in tabelle di appoggio e solo alla fine,
/// se è completo, una sola transazione aggiorna il catalogo: se qualcosa fallisce resta quello precedente.
/// </summary>
public sealed class CatalogImporter(
    CatalogDbContext database,
    ScryfallClient scryfall,
    IConfiguration configuration,
    TimeProvider time,
    ILogger<CatalogImporter> logger)
{
    private static readonly string[] Languages = ["it", "en", "ja"];

    // Stesso ordine in WritePrintingAsync.
    private static readonly string[] PrintingColumns =
    [
        "Id", "OracleId", "Name", "PrintedName", "SetCode", "SetName", "CollectorNumber", "Language", "ReleasedAt",
        "Rarity", "Colors", "TypeLine", "Finishes", "ImageStatus", "SmallImages", "NormalImages",
        "PriceEur", "PriceEurFoil", "PriceEurEtched", "PricesDate",
    ];

    // Stesso ordine in WriteCardsAsync.
    private static readonly string[] CardColumns =
        ["OracleId", "Name", "ItalianName", "JapaneseName", "TypeLine", "SearchNames"];

    /// <summary>Restituisce l'aggiornamento registrato, oppure null se il file è già quello in uso.</summary>
    public async Task<CatalogUpdate?> RunAsync(CancellationToken cancel)
    {
        // Resta "in corso" solo un aggiornamento interrotto dalla chiusura dell'app: ne parte sempre uno alla volta.
        await database.CatalogUpdates.Where(update => update.Outcome == UpdateOutcome.Running)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Outcome, UpdateOutcome.Failed)
                .SetProperty(row => row.Error, "L'app è stata chiusa durante l'aggiornamento."), cancel);
        var previous = await database.CatalogUpdates.AsNoTracking()
            .Where(update => update.Outcome == UpdateOutcome.Succeeded)
            .OrderByDescending(update => update.Id).FirstOrDefaultAsync(cancel);

        var current = new CatalogUpdate { StartedAt = time.GetUtcNow(), Outcome = UpdateOutcome.Running };
        database.CatalogUpdates.Add(current);
        await database.SaveChangesAsync(cancel);
        try
        {
            var file = await scryfall.GetAllCardsFileAsync(cancel);
            if (file.UpdatedAt == previous?.FileDate)
            {
                database.CatalogUpdates.Remove(current);
                await database.SaveChangesAsync(cancel);
                return null;
            }

            current.FileDate = file.UpdatedAt;
            await ImportAsync(file, current, previous?.Total ?? 0, cancel);
            current.Outcome = UpdateOutcome.Succeeded;
            logger.LogInformation(
                "Catalogo aggiornato: {Total} stampe, {Added} nuove, {Changed} modificate, {Removed} sparite.",
                current.Total, current.Added, current.Changed, current.Removed);
        }
        catch (Exception error) when (!cancel.IsCancellationRequested)
        {
            current.Outcome = UpdateOutcome.Failed;
            current.Error = error is ScryfallException ? error.Message : "Errore imprevisto: i dettagli sono nei messaggi dell'app.";
            logger.LogError(error, "Aggiornamento del catalogo non riuscito: resta in uso quello precedente.");
        }

        current.FinishedAt = time.GetUtcNow();
        await database.SaveChangesAsync(cancel);
        return current;
    }

    private async Task ImportAsync(BulkFile file, CatalogUpdate current, int previousTotal, CancellationToken cancel)
    {
        // Una connessione fuori dal gruppo condiviso: chiudendola spariscono anche le tabelle di appoggio.
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(
            DatabaseSettings.BuildConnectionString(configuration)) { Pooling = false, CommandTimeout = 600 }.ConnectionString);
        await connection.OpenAsync(cancel);
        await ExecuteAsync(connection, """
            CREATE TEMP TABLE new_printings (LIKE "Printings");
            CREATE TEMP TABLE new_cards (LIKE "Cards");
            """, cancel);

        var cards = new Dictionary<Guid, CardNames>();
        var skipped = 0;
        await using (var writer = await connection.BeginBinaryImportAsync(
            $"COPY new_printings ({List(PrintingColumns)}) FROM STDIN (FORMAT BINARY)", cancel))
        {
            await foreach (var source in scryfall.ReadCardsAsync(file, cancel))
            {
                if (source.Digital || !Languages.Contains(source.Lang))
                {
                    continue;
                }

                if (source.ToPrinting(file.UpdatedAt) is not { } printing)
                {
                    skipped++;
                    continue;
                }

                await WritePrintingAsync(writer, printing, cancel);
                if (!cards.TryGetValue(printing.OracleId, out var names))
                {
                    cards[printing.OracleId] = names = new CardNames(printing);
                }

                names.Add(printing, source.SearchableNames());
                current.Total++;
            }

            await writer.CompleteAsync(cancel);
        }

        if (skipped > 0)
        {
            logger.LogWarning("{Skipped} carte del file non hanno i dati necessari e sono state saltate.", skipped);
        }

        if (current.Total == 0 || current.Total < previousTotal * 0.9)
        {
            throw new ScryfallException("Il file del catalogo contiene molte meno carte del previsto.");
        }

        await WriteCardsAsync(connection, cards, cancel);
        await MergeAsync(connection, file, current, cancel);
    }

    private static async Task MergeAsync(
        NpgsqlConnection connection, BulkFile file, CatalogUpdate current, CancellationToken cancel)
    {
        await ExecuteAsync(connection, "ANALYZE new_printings; ANALYZE new_cards;", cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        // La data dei prezzi cambia ogni giorno: da sola non conta come modifica.
        var compared = PrintingColumns.Except(["Id", "PricesDate"]).Append("RemovedAt").ToArray();
        await using (var count = new NpgsqlCommand($"""
            SELECT count(*) FILTER (WHERE old."Id" IS NULL),
                   count(*) FILTER (WHERE old."Id" IS NOT NULL
                       AND ({List(compared, "old.")}) IS DISTINCT FROM ({List(compared, "new.")}))
            FROM new_printings new LEFT JOIN "Printings" old ON old."Id" = new."Id"
            """, connection, transaction))
        await using (var reader = await count.ExecuteReaderAsync(cancel))
        {
            await reader.ReadAsync(cancel);
            current.Added = (int)reader.GetInt64(0);
            current.Changed = (int)reader.GetInt64(1);
        }

        await ExecuteAsync(connection, Upsert("Printings", "new_printings", [.. PrintingColumns, "RemovedAt"]), cancel);
        await using (var remove = new NpgsqlCommand("""
            UPDATE "Printings" old SET "RemovedAt" = $1
            WHERE old."RemovedAt" IS NULL AND NOT EXISTS (SELECT FROM new_printings new WHERE new."Id" = old."Id")
            """, connection, transaction) { Parameters = { new() { Value = file.UpdatedAt } } })
        {
            current.Removed = await remove.ExecuteNonQueryAsync(cancel);
        }

        await ExecuteAsync(connection, Upsert("Cards", "new_cards", CardColumns) + """
            ;
            DELETE FROM "Cards" old WHERE NOT EXISTS (SELECT FROM new_cards new WHERE new."OracleId" = old."OracleId");
            """, cancel);
        await transaction.CommitAsync(cancel);
        await ExecuteAsync(connection, """ANALYZE "Printings"; ANALYZE "Cards";""", cancel);
    }

    /// <summary>Aggiunge le righe nuove e riscrive solo quelle cambiate. La prima colonna è la chiave.</summary>
    private static string Upsert(string table, string source, string[] columns) => $"""
        INSERT INTO "{table}" AS old ({List(columns)}) SELECT {List(columns)} FROM {source}
        ON CONFLICT ("{columns[0]}") DO UPDATE SET ({List(columns[1..])}) = ROW({List(columns[1..], "excluded.")})
        WHERE ({List(columns[1..], "old.")}) IS DISTINCT FROM ({List(columns[1..], "excluded.")})
        """;

    private static string List(string[] columns, string prefix = "") =>
        string.Join(", ", columns.Select(column => $"{prefix}\"{column}\""));

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancel)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancel);
    }

    private static async Task WritePrintingAsync(NpgsqlBinaryImporter writer, Printing row, CancellationToken cancel)
    {
        await writer.StartRowAsync(cancel);
        await writer.WriteAsync(row.Id, NpgsqlDbType.Uuid, cancel);
        await writer.WriteAsync(row.OracleId, NpgsqlDbType.Uuid, cancel);
        await writer.WriteAsync(row.Name, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.PrintedName, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.SetCode, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.SetName, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.CollectorNumber, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.Language, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.ReleasedAt, NpgsqlDbType.Date, cancel);
        await writer.WriteAsync(row.Rarity, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.Colors, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.TypeLine, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.Finishes, NpgsqlDbType.Array | NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.ImageStatus, NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.SmallImages, NpgsqlDbType.Array | NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.NormalImages, NpgsqlDbType.Array | NpgsqlDbType.Text, cancel);
        await writer.WriteAsync(row.PriceEur, NpgsqlDbType.Numeric, cancel);
        await writer.WriteAsync(row.PriceEurFoil, NpgsqlDbType.Numeric, cancel);
        await writer.WriteAsync(row.PriceEurEtched, NpgsqlDbType.Numeric, cancel);
        await writer.WriteAsync(row.PricesDate, NpgsqlDbType.TimestampTz, cancel);
    }

    private static async Task WriteCardsAsync(
        NpgsqlConnection connection, Dictionary<Guid, CardNames> cards, CancellationToken cancel)
    {
        await using var writer = await connection.BeginBinaryImportAsync(
            $"COPY new_cards ({List(CardColumns)}) FROM STDIN (FORMAT BINARY)", cancel);
        foreach (var card in cards.Values.Select(names => names.ToCard()))
        {
            await writer.StartRowAsync(cancel);
            await writer.WriteAsync(card.OracleId, NpgsqlDbType.Uuid, cancel);
            await writer.WriteAsync(card.Name, NpgsqlDbType.Text, cancel);
            await writer.WriteAsync(card.ItalianName, NpgsqlDbType.Text, cancel);
            await writer.WriteAsync(card.JapaneseName, NpgsqlDbType.Text, cancel);
            await writer.WriteAsync(card.TypeLine, NpgsqlDbType.Text, cancel);
            await writer.WriteAsync(card.SearchNames, NpgsqlDbType.Text, cancel);
        }

        await writer.CompleteAsync(cancel);
    }

    /// <summary>Raccoglie i nomi di tutte le stampe di una carta mentre si legge il file.</summary>
    private sealed class CardNames(Printing first)
    {
        // Ordinati: l'ordine nel file può cambiare e non deve sembrare una modifica.
        private readonly SortedSet<string> _names = new(StringComparer.Ordinal);
        private Printing? _italian;
        private Printing? _japanese;

        public void Add(Printing printing, IEnumerable<string> names)
        {
            _names.UnionWith(names.Select(SearchText.Normalize).Where(name => name.Length > 0));
            if (printing.PrintedName is null)
            {
                return;
            }

            if (printing.Language == "it")
            {
                _italian = MostRecent(_italian, printing);
            }
            else if (printing.Language == "ja")
            {
                _japanese = MostRecent(_japanese, printing);
            }
        }

        public Card ToCard() => new()
        {
            OracleId = first.OracleId,
            Name = first.Name,
            ItalianName = _italian?.PrintedName,
            JapaneseName = _japanese?.PrintedName,
            TypeLine = first.TypeLine,
            SearchNames = $"\n{string.Join("\n", _names)}\n",
        };

        // Le traduzioni cambiano negli anni: si mostra l'ultima. A pari data decide l'ID, per avere sempre lo stesso nome.
        private static Printing MostRecent(Printing? current, Printing candidate) =>
            current is null || (candidate.ReleasedAt, candidate.Id).CompareTo((current.ReleasedAt, current.Id)) > 0
                ? candidate
                : current;
    }
}
