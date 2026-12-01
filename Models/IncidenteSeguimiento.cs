using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class IncidenteSeguimiento
    {
        public long Id { get; set; }
        public long IncidenteId { get; set; }
        public long UsuarioId { get; set; }
        public DateTime Fecha { get; set; }
        public string Accion { get; set; }
        public string Observacion { get; set; }
        public string UsuarioNombre { get; set; }

        public static List<IncidenteSeguimiento> ObtenerPorIncidente(long incidenteId)
        {
            var lista = new List<IncidenteSeguimiento>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT s.id, s.incidente_id, s.usuario_id, s.fecha, s.accion, s.observacion, " +
                    "ISNULL(u.nombre + ' ' + u.apellido, '') AS usuario_nombre " +
                    "FROM incidente_seguimiento s INNER JOIN usuario u ON s.usuario_id=u.id " +
                    "WHERE s.incidente_id=@Incidente ORDER BY s.fecha DESC, s.id DESC", con);
                cmd.Parameters.AddWithValue("@Incidente", incidenteId);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read())
                {
                    lista.Add(new IncidenteSeguimiento
                    {
                        Id = (long)r["id"],
                        IncidenteId = (long)r["incidente_id"],
                        UsuarioId = (long)r["usuario_id"],
                        Fecha = Convert.ToDateTime(r["fecha"]),
                        Accion = r["accion"].ToString(),
                        Observacion = r["observacion"] == DBNull.Value ? "" : r["observacion"].ToString(),
                        UsuarioNombre = r["usuario_nombre"].ToString()
                    });
                }
            }
            return lista;
        }

        public static bool Crear(long incidenteId, long usuarioId, string accion, string observacion, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(accion))
            {
                error = "Describe la acción realizada en el seguimiento.";
                return false;
            }
            if (accion.Trim().Length > 255)
            {
                error = "La acción no puede superar los 255 caracteres.";
                return false;
            }
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand cmd = new SqlCommand(
                        "INSERT INTO incidente_seguimiento (incidente_id, usuario_id, accion, observacion) VALUES (@Incidente, @Usuario, @Accion, @Observacion)",
                        con);
                    cmd.Parameters.AddWithValue("@Incidente", incidenteId);
                    cmd.Parameters.AddWithValue("@Usuario", usuarioId);
                    cmd.Parameters.AddWithValue("@Accion", accion.Trim());
                    cmd.Parameters.AddWithValue("@Observacion", Conexion.V(observacion));
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (SqlException)
            {
                error = "No se pudo registrar el seguimiento.";
                return false;
            }
        }
    }
}
