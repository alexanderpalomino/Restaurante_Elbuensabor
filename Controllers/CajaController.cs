using System.Security.Claims;
using ElBuenSabor.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElBuenSabor.Controllers
{
    [Authorize(Roles = "ADMIN,CAJERO")]
    public class CajaController : Controller
    {
        private long ObtenerCajeroId()
        {
            long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long id);
            return id;
        }

        public IActionResult Index()
        {
            long cajeroId = ObtenerCajeroId();
            ViewBag.CajaAbierta = CajaSesion.ObtenerAbierta(cajeroId);
            var resumen = Dashboard.Obtener();
            ViewBag.VentasHoy = resumen.VentasHoy;
            ViewBag.CobrosHoy = resumen.VentasHoyCantidad;
            return View(Cuenta.ObtenerPendientes());
        }

        [HttpPost]
        public IActionResult Abrir(decimal montoInicial)
        {
            if (CajaSesion.Abrir(ObtenerCajeroId(), montoInicial, out string error))
            {
                TempData["Ok"] = "Caja abierta con S/ " + montoInicial.ToString("0.00") + ".";
            }
            else
            {
                TempData["Error"] = error;
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Cerrar(decimal montoFinal)
        {
            var sesion = CajaSesion.ObtenerAbierta(ObtenerCajeroId());
            if (sesion == null)
            {
                TempData["Error"] = "No hay una caja abierta para cerrar.";
                return RedirectToAction("Index");
            }

            if (CajaSesion.Cerrar(sesion.Id, montoFinal, out string error))
            {
                decimal esperado = sesion.MontoEsperado;
                decimal diferencia = montoFinal - esperado;
                string detalle = diferencia == 0 ? "Sin diferencia." :
                    (diferencia > 0 ? "Sobrante: S/ " : "Faltante: S/ ") + Math.Abs(diferencia).ToString("0.00") + ".";
                TempData["Ok"] = "Caja cerrada. Esperado S/ " + esperado.ToString("0.00") + ", contado S/ " + montoFinal.ToString("0.00") + ". " + detalle;
            }
            else
            {
                TempData["Error"] = error;
            }
            return RedirectToAction("Index");
        }

        public IActionResult GenerarCuenta(long id, long? promocionId = null)
        {
            long cajeroId = ObtenerCajeroId();
            var sesion = CajaSesion.ObtenerAbierta(cajeroId);
            if (sesion == null)
            {
                TempData["Error"] = "Abre la caja antes de generar cuentas.";
                return RedirectToAction("Index");
            }

            var cuenta = Cuenta.ObtenerPorMesa(id, promocionId);
            if (cuenta == null || !cuenta.Pedidos.Any())
            {
                TempData["Error"] = "La mesa no tiene una cuenta lista para cobrar. Entrega todos sus pedidos primero.";
                return RedirectToAction("Index");
            }
            ViewBag.Promociones = Promocion.ObtenerActivas();
            ViewBag.CajaAbierta = sesion;
            return View(cuenta);
        }

        [HttpPost]
        public IActionResult Pagar(long id, List<PagoDetalle> pagos, long? promocionId = null, string pedidosEsperados = null)
        {
            long cajeroId = ObtenerCajeroId();
            var sesion = CajaSesion.ObtenerAbierta(cajeroId);
            if (sesion == null)
            {
                TempData["Error"] = "Abre la caja antes de registrar cobros.";
                return RedirectToAction("Index");
            }

            var cuenta = Cuenta.ObtenerPorMesa(id, promocionId);
            if (cuenta == null || !cuenta.Pedidos.Any())
            {
                TempData["Error"] = "La mesa no tiene pedidos entregados por cobrar.";
                return RedirectToAction("Index");
            }

            if (Cuenta.RegistrarPago(id, pagos, cajeroId, sesion.Id, promocionId, pedidosEsperados, out string error))
            {
                var detalles = pagos.Where(p => p != null && !string.IsNullOrWhiteSpace(p.Metodo) && p.Monto > 0)
                    .Select(p => p.Metodo.Trim().ToUpperInvariant().Replace("_", " ") + " S/ " + p.Monto.ToString("0.00"));
                string promo = string.IsNullOrWhiteSpace(cuenta.PromocionNombre) ? "" : " Promoción: " + cuenta.PromocionNombre + ".";
                TempData["Ok"] = "Pago registrado: Mesa " + cuenta.MesaNumero + ", total S/ " + cuenta.Total.ToString("0.00") + ". Métodos: " + string.Join(" · ", detalles) + "." + promo;
                return RedirectToAction("Index");
            }

            TempData["Error"] = error;
            return RedirectToAction("GenerarCuenta", new { id, promocionId });
        }
    }
}
