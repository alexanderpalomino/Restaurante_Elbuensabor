using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class IncidenteEvidencia
    {
        public long Id { get; set; }
        public long IncidenteId { get; set; }
        public string NombreArchivo { get; set; }
        public string Ruta { get; set; }
        public string Tipo { get; set; }
        public long Peso { get; set; }
        public long UsuarioId { get; set; }
        public DateTime Fecha { get; set; }
        public string UsuarioNombre { get; set; }

        public bool EsImagen { get { return Tipo == "IMAGEN"; } }
        public string PesoTexo { get { return Peso >= 1048576 ? (Peso / 1048576.0).ToString("0.0") + " MB" : (Peso / 1024.0).ToString("0") + " KB"; } }

        public static List<IncidenteEvidencia> ObtenerPorIncidente(long incidenteId)
        {
            var lista = new List<IncidenteEvidencia>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT e.id, e.incidente_id, e.nombre_archivo, e.ruta, e.tipo, e.peso, e.usuario_id, e.fecha, " +
                    "ISNULL(u.nombre + ' ' + u.apellido, '') AS usuario_nombre " +
                    "FROM incidente_evidencia e INNER JOIN usuario u ON e.usuario_id=u.id " +
                    "WHERE e.incidente_id=@Incidente ORDER BY e.fecha DESC, e.id DESC", con);
                cmd.Parameters.AddWithValue("@Incidente", incidenteId);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read())
                {
                    lista.Add(new IncidenteEvidencia
                    {
                        Id = (long)r["id"],
                        IncidenteId = (long)r["incidente_id"],
                        NombreArchivo = r["nombre_archivo"].ToString(),
                        Ruta = r["ruta"].ToString(),
                        Tipo = r["tipo"].ToString(),
                        Peso = Convert.ToInt64(r["peso"]),
                        UsuarioId = (long)r["usuario_id"],
                        Fecha = Convert.ToDateTime(r["fecha"]),
                        UsuarioNombre = r["usuario_nombre"].ToString()
                    });
                }
            }
            return lista;
        }

        public static IncidenteEvidencia ObtenerPorId(long id)
        {
            IncidenteEvidencia item = null;
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT id, incidente_id, nombre_archivo, ruta, tipo, peso, usuario_id, fecha FROM incidente_evidencia WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                SqlDataReader r = cmd.ExecuteReader();
                if (r.Read())
                {
                    item = new IncidenteEvidencia
                    {
                        Id = (long)r["id"],
                        IncidenteId = (long)r["incidente_id"],
                        NombreArchivo = r["nombre_archivo"].ToString(),
                        Ruta = r["ruta"].ToString(),
                        Tipo = r["tipo"].ToString(),
                        Peso = Convert.ToInt64(r["peso"]),
                        UsuarioId = (long)r["usuario_id"],
                        Fecha = Convert.ToDateTime(r["fecha"])
                    };
                }
            }
            return item;
        }

        public static void Crear(IncidenteEvidencia e)
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "INSERT INTO incidente_evidencia (incidente_id, nombre_archivo, ruta, tipo, peso, usuario_id) " +
                    "VALUES (@Incidente, @Nombre, @Ruta, @Tipo, @Peso, @Usuario)", con);
                cmd.Parameters.AddWithValue("@Incidente", e.IncidenteId);
                cmd.Parameters.AddWithValue("@Nombre", e.NombreArchivo);
                cmd.Parameters.AddWithValue("@Ruta", e.Ruta);
                cmd.Parameters.AddWithValue("@Tipo", e.Tipo);
                cmd.Parameters.AddWithValue("@Peso", e.Peso);
                cmd.Parameters.AddWithValue("@Usuario", e.UsuarioId);
                cmd.ExecuteNonQuery();
            }
        }

        public static bool Eliminar(long id)
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand("DELETE FROM incidente_evidencia WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                return cmd.ExecuteNonQuery() > 0;
            }
        }
    }
}
