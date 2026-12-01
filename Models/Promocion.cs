using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class Promocion
    {
        public long Id { get; set; }
        public string Nombre { get; set; }
        public string Descripcion { get; set; }
        public string Tipo { get; set; } = "BENEFICIO";
        public decimal Valor { get; set; }
        public DateTime FechaInicio { get; set; } = DateTime.Today;
        public DateTime FechaFin { get; set; } = DateTime.Today.AddYears(10);
        public bool Activa { get; set; } = true;

        public string Etiqueta { get { return Tipo == "PORCENTAJE" ? Valor.ToString("0.##") + "%" : Tipo == "FIJO" ? "S/ " + Valor.ToString("0.00") : "Beneficio"; } }
        public bool Vigente { get { return Activa && FechaInicio.Date <= DateTime.Today && FechaFin.Date >= DateTime.Today; } }
        public string EstadoTexto { get { return Vigente ? "Vigente" : Activa ? "Fuera de vigencia" : "Inactiva"; } }
        public string EstadoClase { get { return Vigente ? "pill pill-disponible" : Activa ? "pill pill-pendiente" : "pill pill-cancelado"; } }

        private const string Select =
            "SELECT id, nombre, descripcion, tipo, valor, fecha_inicio, fecha_fin, activa FROM promocion ";

        private static Promocion Leer(SqlDataReader r)
        {
            return new Promocion
            {
                Id = (long)r["id"],
                Nombre = r["nombre"].ToString(),
                Descripcion = r["descripcion"] == DBNull.Value ? "" : r["descripcion"].ToString(),
                Tipo = r["tipo"].ToString(),
                Valor = Convert.ToDecimal(r["valor"]),
                FechaInicio = Convert.ToDateTime(r["fecha_inicio"]),
                FechaFin = Convert.ToDateTime(r["fecha_fin"]),
                Activa = Convert.ToBoolean(r["activa"])
            };
        }

        public static List<Promocion> ObtenerTodas()
        {
            var lista = new List<Promocion>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(Select + "ORDER BY activa DESC, nombre", con);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read()) lista.Add(Leer(r));
            }
            return lista;
        }

        public static List<Promocion> ObtenerActivas()
        {
            var lista = new List<Promocion>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    Select + "WHERE activa=1 AND CAST(GETDATE() AS DATE) BETWEEN CAST(fecha_inicio AS DATE) AND CAST(fecha_fin AS DATE) ORDER BY nombre", con);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read()) lista.Add(Leer(r));
            }
            return lista;
        }

        public static Promocion ObtenerPorId(long id, SqlConnection conexion = null, SqlTransaction transaccion = null)
        {
            if (conexion != null)
            {
                using var consulta = new SqlCommand(Select + "WHERE id=@Id", conexion, transaccion);
                consulta.Parameters.AddWithValue("@Id", id);
                using var lector = consulta.ExecuteReader();
                return lector.Read() ? Leer(lector) : null;
            }
            Promocion item = null;
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(Select + "WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                SqlDataReader r = cmd.ExecuteReader();
                if (r.Read()) item = Leer(r);
            }
            return item;
        }

        public static bool Crear(Promocion p, out string error)
        {
            error = Validar(p);
            if (error != null) return false;
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand cmd = new SqlCommand(
                        "INSERT INTO promocion (nombre, descripcion, tipo, valor, fecha_inicio, fecha_fin, activa) " +
                        "VALUES (@N, @D, @T, @V, @I, @F, @A)", con);
                    Parametros(cmd, p);
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (SqlException ex)
            {
                error = ex.Number == 2627 ? "Ya existe una promoción con ese nombre." : "No se pudo guardar la promoción.";
                return false;
            }
        }

        public static bool Editar(Promocion p, out string error)
        {
            error = Validar(p);
            if (error != null) return false;
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand cmd = new SqlCommand(
                        "UPDATE promocion SET nombre=@N, descripcion=@D, tipo=@T, valor=@V, " +
                        "fecha_inicio=@I, fecha_fin=@F, activa=@A WHERE id=@Id", con);
                    Parametros(cmd, p);
                    cmd.Parameters.AddWithValue("@Id", p.Id);
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (SqlException ex)
            {
                error = ex.Number == 2627 ? "Ya existe una promoción con ese nombre." : "No se pudo actualizar la promoción.";
                return false;
            }
        }

        public static void CambiarEstado(long id)
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "UPDATE promocion SET activa = CASE WHEN activa=1 THEN 0 ELSE 1 END WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public static bool Eliminar(long id, out string error)
        {
            error = null;
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand consulta = new SqlCommand("SELECT nombre FROM promocion WHERE id=@Id", con);
                    consulta.Parameters.AddWithValue("@Id", id);
                    object nombre = consulta.ExecuteScalar();
                    if (nombre == null)
                    {
                        error = "La promoción ya no existe.";
                        return false;
                    }
                    if (EsBeneficioBase(nombre.ToString()))
                    {
                        error = "Los tres beneficios base no se pueden eliminar.";
                        return false;
                    }

                    SqlCommand usos = new SqlCommand("SELECT COUNT(*) FROM pago WHERE promocion_id=@Id", con);
                    usos.Parameters.AddWithValue("@Id", id);
                    if (Convert.ToInt32(usos.ExecuteScalar()) > 0)
                    {
                        error = "No se puede eliminar: la promoción ya fue usada en una cuenta. Puedes desactivarla.";
                        return false;
                    }

                    SqlCommand cmd = new SqlCommand("DELETE FROM promocion WHERE id=@Id", con);
                    cmd.Parameters.AddWithValue("@Id", id);
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (SqlException)
            {
                error = "No se pudo eliminar la promoción.";
                return false;
            }
        }

        public static bool EsBeneficioBase(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return false;
            string valor = nombre.Trim();
            return valor == "Regalo por cumpleaños" ||
                   valor == "Descuentos para clientes frecuentes" ||
                   valor == "Descuento por grupos";
        }

        public static decimal CalcularDescuento(string tipo, decimal valor, decimal subtotal)
        {
            decimal descuento = tipo == "PORCENTAJE" ? subtotal * valor / 100m : tipo == "FIJO" ? valor : 0m;
            return Math.Round(Math.Min(Math.Max(0m, descuento), Math.Max(0m, subtotal)), 2, MidpointRounding.AwayFromZero);
        }

        private static string Validar(Promocion p)
        {
            if (string.IsNullOrWhiteSpace(p.Nombre)) return "El nombre de la promoción es obligatorio.";
            if (p.Nombre.Trim().Length > 100) return "El nombre no puede superar los 100 caracteres.";
            if (string.IsNullOrWhiteSpace(p.Descripcion)) return "La descripción de la promoción es obligatoria.";
            if (p.Descripcion.Trim().Length > 255) return "La descripción no puede superar los 255 caracteres.";
            if (p.FechaFin.Date < p.FechaInicio.Date) return "La fecha de fin debe ser posterior a la de inicio.";
            if (p.Tipo != "BENEFICIO" && p.Tipo != "PORCENTAJE" && p.Tipo != "FIJO") return "Tipo de promoción inválido.";
            if (p.Tipo == "BENEFICIO") p.Valor = 0;
            else if (p.Valor <= 0 || p.Valor > 99999999.99m || decimal.Round(p.Valor, 2) != p.Valor) return "El descuento debe ser positivo y tener como máximo dos decimales.";
            if (p.Tipo == "PORCENTAJE" && p.Valor >= 100) return "El porcentaje debe ser menor a 100.";
            return null;
        }

        private static void Parametros(SqlCommand cmd, Promocion p)
        {
            cmd.Parameters.AddWithValue("@N", p.Nombre.Trim());
            cmd.Parameters.AddWithValue("@D", p.Descripcion.Trim());
            cmd.Parameters.AddWithValue("@T", p.Tipo);
            cmd.Parameters.AddWithValue("@V", p.Valor);
            cmd.Parameters.AddWithValue("@I", p.FechaInicio.Date);
            cmd.Parameters.AddWithValue("@F", p.FechaFin.Date);
            cmd.Parameters.AddWithValue("@A", p.Activa);
        }
    }
}
