using MagicCatalog.Web.Data;
using MagicCatalog.Web.Models;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MagicCatalog.Web.Controllers;

// La richiesta fallita viene rieseguita qui con il suo metodo, anche POST: il token è già stato controllato.
[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ErrorController : Controller
{
    public IActionResult Index(int code)
    {
        var exception = HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (DatabaseSettings.IsDatabaseUnavailable(exception))
        {
            code = StatusCodes.Status503ServiceUnavailable;
        }

        var model = code switch
        {
            400 => new ErrorViewModel("Richiesta non valida",
                "La pagina potrebbe essere scaduta. Torna indietro, ricaricala e riprova."),
            404 => new ErrorViewModel("Pagina non trovata", "L'indirizzo richiesto non esiste."),
            503 => new ErrorViewModel("Database non raggiungibile",
                "Il catalogo non riesce a collegarsi al database. Riprova tra poco; se il problema continua, controlla che il database sia avviato sul server."),
            _ => new ErrorViewModel("Si è verificato un errore", "L'operazione non è riuscita. Riprova tra poco."),
        };

        Response.StatusCode = code is >= 400 and <= 599 ? code : StatusCodes.Status404NotFound;
        return View(model);
    }
}
