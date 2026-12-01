using System.Security.Claims;
using ElBuenSabor.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElBuenSabor.Controllers
{
    [Authorize(Roles = "ADMIN")]
    public class IncidenteController : Controller
    {
        private static readonly string[] ExtensionesImagen = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        private static readonly string[] ExtensionesDocumento = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt" };
        private const long TamanoMaximo = 5242880;
        private readonly IWebHostEnvironment _entorno;

        public IncidenteController(IWebHostEnvironment entorno)
        {
            _entorno = entorno;
        }

        public IActionResult Index(string estado, string categoria, string prioridad, string buscar)
        {
            ViewBag.Estado = estado ?? "";
            ViewBag.Categoria = categoria ?? "";
            ViewBag.Prioridad = prioridad ?? "";
            ViewBag.Buscar = buscar ?? "";
            ViewBag.Resumen = Incidente.ObtenerResumen();
            return View(Incidente.ObtenerTodos(estado, categoria, prioridad, buscar));
        }

        public IActionResult Details(long id)
        {
            var incidente = Incidente.ObtenerPorId(id);
            if (incidente == null)
            {
                TempData["Error"] = "El incidente no existe.";
                return RedirectToAction("Index");
            }
            incidente.Seguimientos = IncidenteSeguimiento.ObtenerPorIncidente(id);
            incidente.Evidencias = IncidenteEvidencia.ObtenerPorIncidente(id);
            return View(incidente);
        }

        public IActionResult Create()
        {
            var incidente = new Incidente
            {
                Fecha = DateTime.Today,
                Hora = DateTime.Now.ToString("HH:mm"),
                ResponsableId = IdUsuarioActual()
            };
            PrepararFormulario(incidente, false);
            return View("Form", incidente);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Incidente incidente, List<IFormFile> evidencias)
        {
            incidente.ResponsableId = IdUsuarioActual();
            Validar(incidente);
            if (!ModelState.IsValid)
            {
                PrepararFormulario(incidente, false);
                return View("Form", incidente);
            }

            if (!Incidente.Crear(incidente, out long id, out string error))
            {
                ModelState.AddModelError("", error);
                PrepararFormulario(incidente, false);
                return View("Form", incidente);
            }

            int guardadas = GuardarEvidencias(id, evidencias, out string errorArchivos);
            TempData["Ok"] = "Incidente registrado correctamente.";
            if (guardadas > 0) TempData["Ok"] = "Incidente registrado con " + guardadas + " evidencia(s).";
            if (!string.IsNullOrEmpty(errorArchivos))
                TempData["Error"] = errorArchivos;
            return RedirectToAction("Details", new { id });
        }

        public IActionResult Edit(long id)
        {
            var incidente = Incidente.ObtenerPorId(id);
            if (incidente == null)
            {
                TempData["Error"] = "El incidente no existe.";
                return RedirectToAction("Index");
            }
            PrepararFormulario(incidente, true);
            return View("Form", incidente);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Incidente incidente, List<IFormFile> evidencias)
        {
            var actual = Incidente.ObtenerPorId(incidente.Id);
            if (actual == null)
            {
                TempData["Error"] = "El incidente no existe.";
                return RedirectToAction("Index");
            }

            incidente.ResponsableId = actual.ResponsableId;
            Validar(incidente);
            if (!ModelState.IsValid)
            {
                PrepararFormulario(incidente, true);
                return View("Form", incidente);
            }

            if (!Incidente.Editar(incidente, out string error))
            {
                ModelState.AddModelError("", error);
                PrepararFormulario(incidente, true);
                return View("Form", incidente);
            }

            if (actual.Estado != incidente.Estado)
            {
                IncidenteSeguimiento.Crear(incidente.Id, IdUsuarioActual(),
                    "Cambio de estado a " + Incidente.EtiquetaEstado(incidente.Estado), null, out string _);
            }

            int guardadas = GuardarEvidencias(incidente.Id, evidencias, out string errorArchivos);
            TempData["Ok"] = "Incidente actualizado.";
            if (guardadas > 0) TempData["Ok"] = "Incidente actualizado con " + guardadas + " nueva(s) evidencia(s).";
            if (!string.IsNullOrEmpty(errorArchivos)) TempData["Error"] = errorArchivos;
            return RedirectToAction("Details", new { id = incidente.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CambiarEstado(long id, string estado, string comentario)
        {
            if (Incidente.CambiarEstado(id, estado, IdUsuarioActual(), comentario, out string error))
                TempData["Ok"] = "Estado actualizado a " + Incidente.EtiquetaEstado(estado) + ".";
            else
                TempData["Error"] = error;
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AgregarSeguimiento(long id, string accion, string observacion)
        {
            if (IncidenteSeguimiento.Crear(id, IdUsuarioActual(), accion, observacion, out string error))
                TempData["Ok"] = "Seguimiento registrado.";
            else
                TempData["Error"] = error;
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SubirEvidencia(long id, List<IFormFile> evidencias)
        {
            int guardadas = GuardarEvidencias(id, evidencias, out string error);
            if (guardadas > 0) TempData["Ok"] = guardadas + " evidencia(s) adjuntada(s).";
            if (!string.IsNullOrEmpty(error)) TempData["Error"] = error;
            if (guardadas == 0 && string.IsNullOrEmpty(error)) TempData["Error"] = "Selecciona al menos un archivo.";
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EliminarEvidencia(long id, long evidencia)
        {
            var archivo = IncidenteEvidencia.ObtenerPorId(evidencia);
            if (archivo != null && archivo.IncidenteId == id)
            {
                IncidenteEvidencia.Eliminar(evidencia);
                BorrarArchivo(archivo.Ruta);
                TempData["Ok"] = "Evidencia eliminada.";
            }
            else
            {
                TempData["Error"] = "La evidencia no existe.";
            }
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(long id)
        {
            var incidente = Incidente.ObtenerPorId(id);
            if (incidente == null)
            {
                TempData["Error"] = "El incidente no existe.";
                return RedirectToAction("Index");
            }

            var evidencias = IncidenteEvidencia.ObtenerPorIncidente(id);
            if (Incidente.Eliminar(id))
            {
                foreach (var archivo in evidencias) BorrarArchivo(archivo.Ruta);
                TempData["Ok"] = "Incidente eliminado. Su historial de seguimiento ya no está disponible.";
            }
            else
            {
                TempData["Error"] = "No se pudo eliminar el incidente.";
            }
            return RedirectToAction("Index");
        }

        private int GuardarEvidencias(long incidenteId, List<IFormFile> archivos, out string error)
        {
            error = null;
            if (archivos == null || archivos.Count == 0) return 0;

            var errores = new List<string>();
            int guardadas = 0;
            string carpeta = Path.Combine(_entorno.WebRootPath, "uploads", "incidentes", incidenteId.ToString());
            Directory.CreateDirectory(carpeta);

            foreach (var archivo in archivos)
            {
                if (archivo == null || archivo.Length == 0) continue;
                if (archivo.Length > TamanoMaximo)
                {
                    errores.Add(archivo.FileName + ": supera el máximo de 5 MB.");
                    continue;
                }

                string extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
                string tipo;
                if (ExtensionesImagen.Contains(extension)) tipo = "IMAGEN";
                else if (ExtensionesDocumento.Contains(extension)) tipo = "DOCUMENTO";
                else
                {
                    errores.Add(archivo.FileName + ": formato no permitido.");
                    continue;
                }

                string nombre = Guid.NewGuid().ToString("N") + extension;
                string destino = Path.Combine(carpeta, nombre);
                using (var flujo = System.IO.File.Create(destino))
                {
                    archivo.CopyTo(flujo);
                }

                string nombreOriginal = Path.GetFileName(archivo.FileName);
                if (nombreOriginal.Length > 255) nombreOriginal = nombreOriginal.Substring(0, 255);
                IncidenteEvidencia.Crear(new IncidenteEvidencia
                {
                    IncidenteId = incidenteId,
                    NombreArchivo = nombreOriginal,
                    Ruta = "uploads/incidentes/" + incidenteId + "/" + nombre,
                    Tipo = tipo,
                    Peso = archivo.Length,
                    UsuarioId = IdUsuarioActual()
                });
                guardadas++;
            }

            if (errores.Any()) error = string.Join(" ", errores);
            return guardadas;
        }

        private void BorrarArchivo(string ruta)
        {
            if (string.IsNullOrWhiteSpace(ruta)) return;
            string baseCarpeta = Path.GetFullPath(Path.Combine(_entorno.WebRootPath, "uploads"));
            string archivo = Path.GetFullPath(Path.Combine(_entorno.WebRootPath, ruta.Replace('/', Path.DirectorySeparatorChar)));
            if (archivo.StartsWith(baseCarpeta, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(archivo))
                System.IO.File.Delete(archivo);
        }

        private void PrepararFormulario(Incidente incidente, bool edicion)
        {
            ViewBag.Empleados = Usuario.ObtenerTodos("", "");
            ViewBag.Responsable = incidente.ResponsableId > 0 ? Usuario.ObtenerPorId(incidente.ResponsableId) : Usuario.ObtenerPorId(IdUsuarioActual());
            ViewBag.EsEdicion = edicion;
        }

        private void Validar(Incidente incidente)
        {
            if (string.IsNullOrWhiteSpace(incidente.Descripcion))
                ModelState.AddModelError("", "La descripción del incidente es obligatoria.");
            else if (incidente.Descripcion.Trim().Length > 2000)
                ModelState.AddModelError("", "La descripción no puede superar los 2000 caracteres.");

            if (string.IsNullOrWhiteSpace(incidente.Categoria) || !Incidente.Categorias.Contains(incidente.Categoria))
                ModelState.AddModelError("", "Selecciona una categoría válida.");

            if (string.IsNullOrWhiteSpace(incidente.Prioridad) || !Incidente.Prioridades.Contains(incidente.Prioridad))
                ModelState.AddModelError("", "Selecciona una prioridad válida.");

            if (string.IsNullOrWhiteSpace(incidente.Estado) || !Incidente.Estados.Contains(incidente.Estado))
                ModelState.AddModelError("", "Selecciona un estado válido.");

            if (incidente.Fecha == default(DateTime))
                ModelState.AddModelError("", "La fecha del incidente es obligatoria.");

            TimeSpan hora;
            if (!TimeSpan.TryParse(incidente.Hora, out hora))
                ModelState.AddModelError("", "La hora del incidente es obligatoria.");

            if (incidente.AsignadoId.HasValue && incidente.AsignadoId.Value <= 0)
                ModelState.AddModelError("", "Selecciona un responsable válido.");
        }

        private long IdUsuarioActual()
        {
            long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long id);
            return id;
        }
    }
}
