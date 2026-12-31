namespace MagicCatalog.Web.Catalog;

/// <summary>Immagini da mostrare per una stampa: le sue, oppure quelle inglesi se Scryfall ha solo un segnaposto.</summary>
public sealed record PrintingImages(Guid PrintingId, string[] Versions, bool IsEnglishFallback)
{
    /// <summary>"placeholder" e "missing" non sono immagini della carta.</summary>
    public static bool IsReal(string status) => status is "lowres" or "highres_scan";

    /// <param name="printing">La stampa da mostrare.</param>
    /// <param name="size">Il formato da mostrare.</param>
    /// <param name="sameNumber">Le stampe con lo stesso set e numero, in ogni lingua.</param>
    public static PrintingImages? Choose(Printing printing, ImageSize size, IEnumerable<Printing> sameNumber)
    {
        var source = HasImages(printing)
            ? printing
            : sameNumber.FirstOrDefault(other => other.Language == "en" && HasImages(other));
        return source is null
            ? null
            : new PrintingImages(
                source.Id,
                [.. (size == ImageSize.Small ? source.SmallImages : source.NormalImages).Select(ImageStore.Version)],
                IsEnglishFallback: source != printing);
    }

    private static bool HasImages(Printing printing) => IsReal(printing.ImageStatus) && printing.SmallImages.Length > 0;
}
