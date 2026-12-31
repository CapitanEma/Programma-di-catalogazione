using Microsoft.AspNetCore.Mvc;

namespace MagicCatalog.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();
}
