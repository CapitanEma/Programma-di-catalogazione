using System.Security.Cryptography;
using System.Text;
using MagicCatalog.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MagicCatalog.Web.Catalog;

public enum ImageSize
{
    Small,
    Normal,
}

/// <param name="IsCurrent">Falso se è un'immagine superata, usata perché la nuova non si riesce a scaricare.</param>
public sealed record StoredImage(string Path, bool IsCurrent);

/// <summary>Immagini delle carte sul disco del server: si scaricano la prima volta che servono.</summary>
public sealed class ImageStore(
    CatalogDbContext database, ScryfallClient scryfall, IConfiguration configuration, ILogger<ImageStore> logger)
{
    /// <summary>Codice che cambia quando Scryfall pubblica una nuova immagine, perché cambia il suo indirizzo.</summary>
    public static string Version(string address) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(address)))[..12];

    /// <summary>File sul disco, oppure null se l'immagine non esiste o non si riesce a scaricarla.</summary>
    public async Task<StoredImage?> GetAsync(Guid printingId, int face, ImageSize size, CancellationToken cancel)
    {
        var printing = await database.Printings.Where(row => row.Id == printingId)
            .Select(row => new { row.ImageStatus, Addresses = size == ImageSize.Small ? row.SmallImages : row.NormalImages })
            .SingleOrDefaultAsync(cancel);
        if (printing is null || !PrintingImages.IsReal(printing.ImageStatus)
            || face < 0 || face >= printing.Addresses.Length)
        {
            return null;
        }

        var address = printing.Addresses[face];
        var id = printingId.ToString("N");
        var folder = Path.Combine(RootPath, id[..2]);
        var prefix = $"{id}-{face}-{(size == ImageSize.Small ? "small" : "normal")}.";
        var path = Path.Combine(folder, $"{prefix}{Version(address)}.jpg");
        if (File.Exists(path))
        {
            return new StoredImage(path, IsCurrent: true);
        }

        try
        {
            var bytes = await scryfall.DownloadImageAsync(address, cancel);
            Directory.CreateDirectory(folder);
            var temporary = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
            try
            {
                await File.WriteAllBytesAsync(temporary, bytes, cancel);
                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
                File.Delete(temporary);
            }

            foreach (var old in Directory.EnumerateFiles(folder, prefix + "*.jpg").Where(file => file != path))
            {
                File.Delete(old);
            }

            return new StoredImage(path, IsCurrent: true);
        }
        catch (Exception error) when (error is ScryfallException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(error, "Immagine {Address} non disponibile.", address);
            // Meglio l'immagine precedente di nessuna.
            return Directory.Exists(folder) && Directory.EnumerateFiles(folder, prefix + "*.jpg").FirstOrDefault() is { } old
                ? new StoredImage(old, IsCurrent: false)
                : null;
        }
    }

    private string RootPath => configuration["Images:Path"] is { Length: > 0 } path
        ? path
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MagicCatalog", "images");
}
