namespace MagicCatalog.Web.Catalog;

public enum UpdateOutcome
{
    Running,
    Succeeded,
    Failed,
}

/// <summary>Un aggiornamento del catalogo da Scryfall.</summary>
public class CatalogUpdate
{
    public int Id { get; set; }

    /// <summary>Data del file Scryfall; manca se non si è riusciti a leggerla.</summary>
    public DateTimeOffset? FileDate { get; set; }

    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public UpdateOutcome Outcome { get; set; }
    public string? Error { get; set; }

    /// <summary>Stampe valide lette dal file.</summary>
    public int Total { get; set; }

    public int Added { get; set; }
    public int Changed { get; set; }

    /// <summary>Stampe sparite dal file, conservate ma escluse dalle ricerche.</summary>
    public int Removed { get; set; }
}
