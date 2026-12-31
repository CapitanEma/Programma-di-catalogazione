using System.Text;
using System.Text.RegularExpressions;
using MagicCatalog.Web.Data;
using MagicCatalog.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace MagicCatalog.Web.Catalog;

/// <summary>Cerca e legge le carte nella copia locale del catalogo, senza mai contattare Scryfall.</summary>
public sealed partial class CatalogSearch(CatalogDbContext database)
{
    private const int MaxCards = 50;
    private const int SetsPerPage = 20;

    // Simboli in coda al numero che da tastiera non si scrivono: "123" deve trovare anche "123★".
    private static readonly string[] NumberSuffixes = ["", "★", "†", "Φ"];

    private IQueryable<Printing> Current => database.Printings.AsNoTracking().Where(row => row.RemovedAt == null);

    public async Task<SearchViewModel> SearchAsync(string? query, CancellationToken cancel)
    {
        // PostgreSQL rifiuta il carattere nullo.
        query = query?.Replace("\0", "").Trim() ?? "";
        if (query.Length > SearchViewModel.MaxQueryLength)
        {
            // Un'emoji occupa due posti: tagliata a metà non sarebbe più un testo valido.
            var end = SearchViewModel.MaxQueryLength;
            query = query[..(char.IsHighSurrogate(query[end - 1]) ? end - 1 : end)];
        }

        var cards = await FindCardsAsync(query, cancel);
        return new SearchViewModel(
            query,
            await FindByNumberAsync(query, cancel),
            [.. cards.Take(MaxCards)],
            cards.Count > MaxCards,
            await GetStatusAsync(cancel));
    }

    public async Task<CardViewModel?> GetCardAsync(Guid oracleId, string? set, int page, CancellationToken cancel)
    {
        var printings = await Current.Where(row => row.OracleId == oracleId).ToListAsync(cancel);
        if (printings.Count == 0)
        {
            return null;
        }

        var sets = printings.GroupBy(row => row.SetCode)
            .OrderByDescending(group => group.Max(row => row.ReleasedAt)).ThenBy(group => group.Key, StringComparer.Ordinal)
            .ToList();
        var chosen = sets.Where(group => string.IsNullOrEmpty(set) || group.Key == set).ToList();
        var pages = Math.Max(1, (chosen.Count + SetsPerPage - 1) / SetsPerPage);
        page = Math.Clamp(page, 1, pages);
        var card = await database.Cards.AsNoTracking().SingleOrDefaultAsync(row => row.OracleId == oracleId, cancel);
        return new CardViewModel(
            oracleId,
            card?.Name ?? printings[0].Name,
            card?.ItalianName,
            card?.JapaneseName,
            card?.TypeLine ?? printings[0].TypeLine,
            [.. sets.Select(group => new SetOption(group.Key, group.First().SetName))],
            chosen.Count == 1 ? chosen[0].Key : null,
            [.. chosen.Skip((page - 1) * SetsPerPage).Take(SetsPerPage).Select(group => new SetGroup(
                group.Key, group.First().SetName, group.Max(row => row.ReleasedAt), ToItems(group, ImageSize.Small)))],
            page,
            pages);
    }

    public async Task<PrintingItem?> GetPrintingAsync(Guid id, CancellationToken cancel)
    {
        // Anche una stampa sparita da Scryfall deve restare apribile: potrebbe essere posseduta.
        var printing = await database.Printings.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancel);
        if (printing is null)
        {
            return null;
        }

        var sameNumber = await Current
            .Where(row => row.SetCode == printing.SetCode && row.CollectorNumber == printing.CollectorNumber)
            .ToListAsync(cancel);
        return ToItem(printing, ImageSize.Normal, sameNumber);
    }

    public async Task<CatalogStatus> GetStatusAsync(CancellationToken cancel)
    {
        var updates = database.CatalogUpdates.AsNoTracking().OrderByDescending(row => row.Id);
        return new CatalogStatus(
            await updates.Where(row => row.Outcome == UpdateOutcome.Succeeded)
                .Select(row => row.FinishedAt).FirstOrDefaultAsync(cancel),
            await updates.FirstOrDefaultAsync(cancel) is { Outcome: UpdateOutcome.Failed } failed ? failed.Error : null);
    }

    private async Task<List<CardResult>> FindCardsAsync(string query, CancellationToken cancel)
    {
        var text = SearchText.Normalize(query);
        if (text.Length == 0)
        {
            return [];
        }

        var cards = database.Cards.AsQueryable();
        foreach (var word in text.Split(' ').Distinct())
        {
            cards = cards.Where(card => card.SearchNames.Contains(word));
        }

        // Prima il nome identico, poi quelli che iniziano così, poi quelli in cui inizia una parola, poi gli altri.
        string exact = $"\n{text}\n", start = $"\n{text}", wordStart = $" {text}";
        return await cards
            .OrderBy(card => card.SearchNames.Contains(exact) ? 0
                : card.SearchNames.Contains(start) ? 1
                : card.SearchNames.Contains(wordStart) ? 2 : 3)
            .ThenBy(card => card.Name.Length).ThenBy(card => card.Name).ThenBy(card => card.OracleId)
            .Take(MaxCards + 1)
            .Select(card => new CardResult(card.OracleId, card.Name, card.ItalianName, card.JapaneseName, card.TypeLine))
            .ToListAsync(cancel);
    }

    /// <summary>Riconosce "mh2 123" e "123 mh2", anche come sono stampati sulla carta: "0123" e "123/303".</summary>
    private async Task<IReadOnlyList<PrintingItem>> FindByNumberAsync(string query, CancellationToken cancel)
    {
        var parts = query.Normalize(NormalizationForm.FormKC).ToLowerInvariant()
            .Split([' ', '#'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            return [];
        }

        var (setA, numbersA) = (parts[0], ReadNumber(parts[1]));
        var (setB, numbersB) = (parts[1], ReadNumber(parts[0]));
        var found = await Current
            .Where(row => (row.SetCode == setA && numbersA.Contains(row.CollectorNumber.ToLower()))
                || (row.SetCode == setB && numbersB.Contains(row.CollectorNumber.ToLower())))
            .ToListAsync(cancel);
        return ToItems(found, ImageSize.Small);
    }

    private static string[] ReadNumber(string text)
    {
        var number = SetSize().Replace(text, "");
        var trimmed = number.TrimStart('0');
        return [.. new[] { number, trimmed }.Where(value => value.Length > 0).Distinct()
            .SelectMany(value => NumberSuffixes.Select(suffix => value + suffix.ToLowerInvariant()))];
    }

    private static IReadOnlyList<PrintingItem> ToItems(IEnumerable<Printing> printings, ImageSize size) =>
    [
        .. printings.GroupBy(row => (row.SetCode, row.CollectorNumber))
            .OrderBy(group => group.Key.SetCode, StringComparer.Ordinal)
            .ThenBy(group => LeadingNumber(group.Key.CollectorNumber))
            .ThenBy(group => group.Key.CollectorNumber, StringComparer.Ordinal)
            .SelectMany(group => group.OrderBy(row => row.Language switch { "it" => 0, "en" => 1, _ => 2 })
                .Select(row => ToItem(row, size, group))),
    ];

    private static PrintingItem ToItem(Printing row, ImageSize size, IEnumerable<Printing> sameNumber) => new(
        row.Id, row.OracleId, row.Name, row.PrintedName, row.TypeLine, row.SetCode, row.SetName, row.CollectorNumber,
        row.Language, row.ReleasedAt, row.Rarity, row.Finishes, PrintingImages.Choose(row, size, sameNumber));

    private static int LeadingNumber(string text) =>
        int.TryParse(LeadingDigits().Match(text).Value, out var number) ? number : int.MaxValue;

    [GeneratedRegex(@"^\d+")]
    private static partial Regex LeadingDigits();

    [GeneratedRegex(@"(?<=.)/.*$")]
    private static partial Regex SetSize();
}
