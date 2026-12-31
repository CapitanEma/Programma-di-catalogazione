using MagicCatalog.Web.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace MagicCatalog.Web.Controllers;

[Route("carte")]
public class CardsController(CatalogSearch catalog) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, CancellationToken cancel) =>
        View(await catalog.SearchAsync(q, cancel));

    /// <summary>Solo i risultati, per aggiornarli mentre si scrive.</summary>
    [HttpGet("risultati")]
    public async Task<IActionResult> Results(string? q, CancellationToken cancel) =>
        PartialView("_Results", await catalog.SearchAsync(q, cancel));

    [HttpGet("{oracleId:guid}")]
    public async Task<IActionResult> Details(Guid oracleId, string? set, int page, CancellationToken cancel) =>
        await catalog.GetCardAsync(oracleId, set, page, cancel) is { } card ? View(card) : NotFound();

    [HttpGet("stampa/{id:guid}")]
    public async Task<IActionResult> Printing(Guid id, CancellationToken cancel) =>
        await catalog.GetPrintingAsync(id, cancel) is { } printing ? View(printing) : NotFound();
}
