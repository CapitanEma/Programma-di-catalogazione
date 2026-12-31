namespace MagicCatalog.Web.Catalog;

/// <summary>
/// Indice per la ricerca, ricostruito a ogni aggiornamento: una riga per carta, con i nomi di tutte le sue stampe.
/// Cercare qui e non tra le stampe rende veloci anche i nomi di uno o due caratteri, frequenti in giapponese.
/// </summary>
public class Card
{
    public Guid OracleId { get; set; }
    public required string Name { get; set; }
    public string? ItalianName { get; set; }
    public string? JapaneseName { get; set; }
    public required string TypeLine { get; set; }

    /// <summary>Tutti i nomi, passati da <see cref="SearchText.Normalize"/>, ognuno tra due "a capo".</summary>
    public required string SearchNames { get; set; }
}
