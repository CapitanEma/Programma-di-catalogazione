using System.Globalization;

namespace MagicCatalog.Web.Catalog;

/// <summary>
/// Carta come la scrive Scryfall, con i soli campi usati dal catalogo.
/// Molti campi stanno sulla carta oppure sulle sue facce: si leggono solo dai metodi qui sotto.
/// </summary>
public sealed class ScryfallCard
{
    private const string ColorOrder = "WUBRG";

    public Guid Id { get; set; }
    public Guid? OracleId { get; set; }
    public string? Name { get; set; }
    public string? PrintedName { get; set; }
    public string? FlavorName { get; set; }
    public string? Lang { get; set; }
    public bool Digital { get; set; }
    public string? Set { get; set; }
    public string? SetName { get; set; }
    public string? CollectorNumber { get; set; }
    public DateOnly? ReleasedAt { get; set; }
    public string? Rarity { get; set; }
    public string[]? Colors { get; set; }
    public string? TypeLine { get; set; }
    public string[]? Finishes { get; set; }
    public string? ImageStatus { get; set; }
    public ImageAddresses? ImageUris { get; set; }
    public PriceList? Prices { get; set; }
    public Face[]? CardFaces { get; set; }

    /// <summary>Stampa del catalogo, oppure null se mancano i dati che la identificano.</summary>
    public Printing? ToPrinting(DateTimeOffset fileDate)
    {
        var faces = CardFaces ?? [];
        var oracleId = OracleId ?? faces.FirstOrDefault()?.OracleId;
        if (Id == Guid.Empty || oracleId is null || Name is null || Lang is null || Set is null || CollectorNumber is null)
        {
            return null;
        }

        ImageAddresses[] images = ImageUris is not null
            ? [ImageUris]
            : [.. faces.Select(face => face.ImageUris).OfType<ImageAddresses>()];
        images = [.. images.Where(image => image.Small is not null && image.Normal is not null)];
        var colors = Colors ?? faces.SelectMany(face => face.Colors ?? []);
        var printing = new Printing
        {
            Id = Id,
            OracleId = oracleId.Value,
            Name = Name,
            PrintedName = ReadPrintedName(faces),
            SetCode = Set,
            SetName = SetName ?? Set.ToUpperInvariant(),
            CollectorNumber = CollectorNumber,
            Language = Lang,
            ReleasedAt = ReleasedAt,
            Rarity = Rarity ?? "",
            Colors = string.Concat(ColorOrder.Where(color => colors.Contains(color.ToString()))),
            TypeLine = TypeLine ?? string.Join(" // ", faces.Select(face => face.TypeLine).OfType<string>()),
            Finishes = Finishes ?? [],
            ImageStatus = ImageStatus ?? "missing",
            SmallImages = [.. images.Select(image => image.Small!)],
            NormalImages = [.. images.Select(image => image.Normal!)],
            PriceEur = ReadPrice(Prices?.Eur),
            PriceEurFoil = ReadPrice(Prices?.EurFoil),
            PriceEurEtched = ReadPrice(Prices?.EurEtched),
        };
        if (printing.PriceEur is not null || printing.PriceEurFoil is not null || printing.PriceEurEtched is not null)
        {
            printing.PricesDate = fileDate;
        }

        return printing;
    }

    /// <summary>Ogni nome con cui la carta si può cercare, comprese le singole facce.</summary>
    public IEnumerable<string> SearchableNames()
    {
        var faces = CardFaces ?? [];
        return new[] { Name, PrintedName, FlavorName }
            .Concat(faces.SelectMany(face => new[] { face.Name, face.PrintedName, face.FlavorName }))
            .OfType<string>();
    }

    private string? ReadPrintedName(Face[] faces)
    {
        if (PrintedName is not null)
        {
            return PrintedName;
        }

        if (faces.Any(face => face.PrintedName is not null))
        {
            return string.Join(" // ", faces.Select(face => face.PrintedName ?? face.Name));
        }

        // Alcune edizioni speciali portano un nome diverso, per esempio "Godzilla, Primeval Champion".
        return FlavorName;
    }

    // Con le impostazioni italiane il punto sarebbe letto come separatore delle migliaia.
    private static decimal? ReadPrice(string? text) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price) ? price : null;

    public sealed class Face
    {
        public Guid? OracleId { get; set; }
        public string? Name { get; set; }
        public string? PrintedName { get; set; }
        public string? FlavorName { get; set; }
        public string? TypeLine { get; set; }
        public string[]? Colors { get; set; }
        public ImageAddresses? ImageUris { get; set; }
    }

    public sealed class ImageAddresses
    {
        public string? Small { get; set; }
        public string? Normal { get; set; }
    }

    public sealed class PriceList
    {
        public string? Eur { get; set; }
        public string? EurFoil { get; set; }
        public string? EurEtched { get; set; }
    }
}
