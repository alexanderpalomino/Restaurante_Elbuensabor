using ElBuenSabor.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElBuenSabor.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View(Dashboard.Obtener());
        }

        [AllowAnonymous]
        public IActionResult Error() { return View("~/Views/Shared/Error.cshtml"); }
    }
}
