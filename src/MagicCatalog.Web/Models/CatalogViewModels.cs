using System.Globalization;
using MagicCatalog.Web.Catalog;

namespace MagicCatalog.Web.Models;

/// <param name="UpdatedAt">Ultimo aggiornamento riuscito; manca finché il catalogo è vuoto.</param>
/// <param name="Error">Motivo dell'errore, solo se l'ultimo tentativo non è riuscito.</param>
public sealed record CatalogStatus(DateTimeOffset? UpdatedAt, string? Error)
{
    public string? UpdatedText => UpdatedAt is { } date
        ? TimeZoneInfo.ConvertTime(date, TimeZoneInfo.Local).ToString("dd/MM/yyyy 'alle' HH:mm", CultureInfo.InvariantCulture)
        : null;
}

public sealed record SearchViewModel(
    string Query,
    IReadOnlyList<PrintingItem> Printings,
    IReadOnlyList<CardResult> Cards,
    bool HasMore,
    CatalogStatus Status)
{
    public const int MaxQueryLength = 150;
}

public sealed record CardResult(Guid OracleId, string Name, string? ItalianName, string? JapaneseName, string TypeLine);

public sealed record CardViewModel(
    Guid OracleId,
    string Name,
    string? ItalianName,
    string? JapaneseName,
    string TypeLine,
    IReadOnlyList<SetOption> Sets,
    string? ChosenSet,
    IReadOnlyList<SetGroup> Groups,
    int Page,
    int Pages);

public sealed record SetOption(string Code, string Name);

public sealed record SetGroup(string Code, string Name, DateOnly? ReleasedAt, IReadOnlyList<PrintingItem> Printings);

public sealed record PrintingItem(
    Guid Id,
    Guid OracleId,
    string Name,
    string? PrintedName,
    string TypeLine,
    string SetCode,
    string SetName,
    string CollectorNumber,
    string Language,
    DateOnly? ReleasedAt,
    string Rarity,
    IReadOnlyList<string> Finishes,
    PrintingImages? Images)
{
    public string DisplayName => PrintedName ?? Name;

    public string LanguageText => Language switch
    {
        "it" => "Italiano",
        "en" => "Inglese",
        "ja" => "Giapponese",
        _ => Language,
    };

    public string RarityText => Rarity switch
    {
        "common" => "Comune",
        "uncommon" => "Non comune",
        "rare" => "Rara",
        "mythic" => "Rara mitica",
        "special" => "Speciale",
        "bonus" => "Bonus",
        _ => Rarity,
    };

    public string FinishesText => string.Join(", ", Finishes.Select(finish => finish == "nonfoil" ? "normale" : finish));
}
