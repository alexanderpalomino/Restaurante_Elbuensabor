using ElBuenSabor.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElBuenSabor.Controllers
{
    [Authorize(Roles = "ADMIN,CAJERO,MESERO")]
    public class PromocionController : Controller
    {
        public IActionResult Index()
        {
            return View(Promocion.ObtenerTodas());
        }

        [Authorize(Roles = "ADMIN")]
        public IActionResult Create()
        {
            return View("Form", new Promocion());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "ADMIN")]
        public IActionResult Create(Promocion promocion)
        {
            if (!ModelState.IsValid) return View("Form", promocion);
            if (!Promocion.Crear(promocion, out string error))
            {
                ModelState.AddModelError("", error);
                return View("Form", promocion);
            }
            TempData["Ok"] = "Promoción registrada.";
            return RedirectToAction("Index");
        }

        [Authorize(Roles = "ADMIN")]
        public IActionResult Edit(long id)
        {
            var promocion = Promocion.ObtenerPorId(id);
            if (promocion == null) return RedirectToAction("Index");
            ViewBag.EsBase = Promocion.EsBeneficioBase(promocion.Nombre);
            return View("Form", promocion);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "ADMIN")]
        public IActionResult Edit(Promocion promocion)
        {
            var actual = Promocion.ObtenerPorId(promocion.Id);
            if (actual == null) return RedirectToAction("Index");
            if (Promocion.EsBeneficioBase(actual.Nombre))
            {
                promocion.Nombre = actual.Nombre;
                ViewBag.EsBase = true;
            }

            if (!ModelState.IsValid) return View("Form", promocion);
            if (!Promocion.Editar(promocion, out string error))
            {
                ModelState.AddModelError("", error);
                return View("Form", promocion);
            }
            TempData["Ok"] = "Promoción actualizada.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "ADMIN")]
        public IActionResult CambiarEstado(long id)
        {
            var promocion = Promocion.ObtenerPorId(id);
            if (promocion == null)
            {
                TempData["Error"] = "La promoción ya no existe.";
            }
            else if (Promocion.EsBeneficioBase(promocion.Nombre) && promocion.Activa)
            {
                TempData["Error"] = "Los beneficios base deben permanecer activos.";
            }
            else
            {
                Promocion.CambiarEstado(id);
                TempData["Ok"] = "Estado de la promoción actualizado.";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "ADMIN")]
        public IActionResult Delete(long id)
        {
            if (Promocion.Eliminar(id, out string error)) TempData["Ok"] = "Promoción eliminada.";
            else TempData["Error"] = error;
            return RedirectToAction("Index");
        }
    }
}
