using MagicCatalog.Web.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace MagicCatalog.Web.Controllers;

public class ImagesController(ImageStore images) : Controller
{
    /// <summary>Il parametro "v" dell'indirizzo cambia con l'immagine, quindi il browser può conservarla a lungo.</summary>
    [HttpGet("immagini/{id:guid}/{face:int}/{size}")]
    public async Task<IActionResult> Get(Guid id, int face, ImageSize size, CancellationToken cancel)
    {
        if (!ModelState.IsValid || await images.GetAsync(id, face, size, cancel) is not { } image)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = image.IsCurrent ? "private, max-age=2592000" : "no-cache";
        return PhysicalFile(image.Path, "image/jpeg");
    }
}
