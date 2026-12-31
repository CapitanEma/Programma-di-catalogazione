namespace MagicCatalog.Web.Catalog;

/// <summary>
/// Una carta pubblicata: set, numero e lingua. È una copia dei dati Scryfall e non si modifica a mano.
/// Le colonne sono elencate anche in <see cref="CatalogImporter"/>, che le carica con COPY.
/// </summary>
public class Printing
{
    /// <summary>ID Scryfall.</summary>
    public Guid Id { get; set; }

    /// <summary>Uguale per tutte le stampe della stessa carta.</summary>
    public Guid OracleId { get; set; }

    /// <summary>Nome inglese.</summary>
    public required string Name { get; set; }

    /// <summary>Nome scritto sulla carta, se Scryfall lo indica e non è quello inglese.</summary>
    public string? PrintedName { get; set; }

    public required string SetCode { get; set; }
    public required string SetName { get; set; }

    /// <summary>È un testo: può contenere lettere e simboli.</summary>
    public required string CollectorNumber { get; set; }

    /// <summary>"it", "en" o "ja".</summary>
    public required string Language { get; set; }

    public DateOnly? ReleasedAt { get; set; }
    public required string Rarity { get; set; }

    /// <summary>Lettere dei colori nell'ordine WUBRG, vuoto se incolore.</summary>
    public required string Colors { get; set; }

    public required string TypeLine { get; set; }

    /// <summary>"nonfoil", "foil", "etched".</summary>
    public required string[] Finishes { get; set; }

    public required string ImageStatus { get; set; }

    /// <summary>Indirizzi Scryfall delle immagini piccole, uno per faccia.</summary>
    public required string[] SmallImages { get; set; }

    /// <summary>Indirizzi Scryfall delle immagini medie, uno per faccia.</summary>
    public required string[] NormalImages { get; set; }

    public decimal? PriceEur { get; set; }
    public decimal? PriceEurFoil { get; set; }
    public decimal? PriceEurEtched { get; set; }

    /// <summary>Data dei prezzi; manca se la stampa non ne ha.</summary>
    public DateTimeOffset? PricesDate { get; set; }

    /// <summary>
    /// Quando la stampa è sparita da Scryfall. La riga resta, perché potrebbe essere posseduta,
    /// ma non compare più nelle ricerche.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; set; }
}
