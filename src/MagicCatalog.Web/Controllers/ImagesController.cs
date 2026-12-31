using MagicCatalog.Web.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace MagicCatalog.Web.Controllers;

public class ImagesController(ImageStore images) : Controller
{
    /// <summary>Il parametro "v" dell'indirizzo cambia con l'immagine, quindi il browser può conservarla a lungo.</summary>
    [HttpGet("immagini/{id:guid}/{face:int}/{size}")]
    public async Task<IActionResult> Get(Guid id, int face, ImageSize size, CancellationToken cancel)
    {
        if (!ModelState.IsValid || await images.GetPathAsync(id, face, size, cancel) is not { } path)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "private, max-age=2592000";
        return PhysicalFile(path, "image/jpeg");
    }
}
