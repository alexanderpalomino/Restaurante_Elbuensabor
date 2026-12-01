using System.Security.Claims;
using ElBuenSabor.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElBuenSabor.Controllers
{
    [Authorize(Roles = "ADMIN,COCINERO")]
    public class InsumoController : Controller
    {
        public IActionResult Index()
        {
            ViewBag.StockBajo = Insumo.ObtenerStockBajo();
            ViewBag.Movimientos = Insumo.ObtenerMovimientos(null).Take(12).ToList();
            return View(Insumo.ObtenerTodos(true));
        }

        public IActionResult Create()
        {
            return View("Form", new Insumo());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Insumo insumo)
        {
            Validar(insumo);
            if (!ModelState.IsValid) return View("Form", insumo);
            insumo.Guardar();
            TempData["Ok"] = "Insumo registrado con stock inicial de " + insumo.StockActual.ToString("0.000") + " " + insumo.Unidad + ".";
            return RedirectToAction("Index");
        }

        public IActionResult Edit(long id)
        {
            var insumo = Insumo.ObtenerPorId(id);
            if (insumo == null) return RedirectToAction("Index");
            return View("Form", insumo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Insumo insumo)
        {
            var actual = Insumo.ObtenerPorId(insumo.Id);
            if (actual == null) return RedirectToAction("Index");
            insumo.Activo = actual.Activo;
            insumo.StockActual = actual.StockActual;
            Validar(insumo);
            if (!ModelState.IsValid) return View("Form", insumo);
            insumo.Actualizar();
            TempData["Ok"] = "Insumo actualizado. El stock contable se ajusta con entradas y salidas.";
            return RedirectToAction("Index");
        }

        public IActionResult CambiarEstado(long id)
        {
            Insumo.CambiarEstado(id);
            return RedirectToAction("Index");
        }

        public IActionResult Detalles(long id)
        {
            var insumo = Insumo.ObtenerPorId(id);
            if (insumo == null) return RedirectToAction("Index");
            return View(insumo);
        }

        public IActionResult Movimiento(long id)
        {
            var insumo = Insumo.ObtenerPorId(id);
            if (insumo == null) return RedirectToAction("Index");
            ViewBag.Insumo = insumo;
            return View(new MovimientoInsumoForm { InsumoId = id, Tipo = "ENTRADA" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Movimiento(MovimientoInsumoForm form)
        {
            ViewBag.Insumo = Insumo.ObtenerPorId(form.InsumoId);
            if (ViewBag.Insumo == null) return RedirectToAction("Index");

            if (form.InsumoId <= 0)
                ModelState.AddModelError("", "Selecciona un insumo.");
            else if (form.Tipo != "ENTRADA" && form.Tipo != "SALIDA")
                ModelState.AddModelError("", "Selecciona un tipo de movimiento válido.");
            else if (form.Cantidad <= 0)
                ModelState.AddModelError("", "La cantidad debe ser mayor que 0.");
            else if ((form.Motivo ?? "").Length > 255)
                ModelState.AddModelError("", "El motivo no puede superar los 255 caracteres.");
            else if (Insumo.RegistrarMovimiento(form.InsumoId, form.Tipo, form.Cantidad, IdUsuarioActual(), form.Motivo, out string error))
            {
                TempData["Ok"] = form.Tipo + " de " + form.Cantidad.ToString("0.000") + " registrada correctamente.";
                return RedirectToAction("Detalles", new { id = form.InsumoId });
            }
            else
            {
                ModelState.AddModelError("", error);
            }

            return View(form);
        }

        public IActionResult Movimientos(long? id = null)
        {
            ViewBag.Insumos = Insumo.ObtenerTodos(false);
            ViewBag.InsumoId = id;
            return View(Insumo.ObtenerMovimientos(id));
        }

        private long IdUsuarioActual()
        {
            long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long id);
            return id;
        }

        private void Validar(Insumo insumo)
        {
            if (string.IsNullOrWhiteSpace(insumo.Nombre))
                ModelState.AddModelError("", "El nombre del insumo es obligatorio.");
            else if (Insumo.ExisteNombre(insumo.Nombre.Trim(), insumo.Id))
                ModelState.AddModelError("", "Ya existe un insumo con ese nombre.");
            else if (insumo.StockActual < 0 || insumo.StockMinimo < 0)
                ModelState.AddModelError("", "Los stock no pueden ser negativos.");

            if (string.IsNullOrWhiteSpace(insumo.Unidad))
                ModelState.AddModelError("", "Indica la unidad de medida, por ejemplo KG o UND.");
        }
    }
}
