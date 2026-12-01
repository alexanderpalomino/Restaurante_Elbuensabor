using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class Incidente
    {
        public static readonly string[] Categorias = { "COCINA", "ATENCION_CLIENTE", "CAJA", "INVENTARIO", "INFRAESTRUCTURA", "SEGURIDAD" };
        public static readonly string[] Prioridades = { "BAJO", "MEDIO", "ALTO", "CRITICO" };
        public static readonly string[] Estados = { "PENDIENTE", "EN_PROCESO", "RESUELTO", "CERRADO" };

        public class Resumen
        {
            public int Total { get; set; }
            public int Pendientes { get; set; }
            public int EnProceso { get; set; }
            public int Criticos { get; set; }
            public int Resueltos { get; set; }
            public int Cerrados { get; set; }
        }

        public long Id { get; set; }
        public string Descripcion { get; set; }
        public string Categoria { get; set; } = "COCINA";
        public string Prioridad { get; set; } = "MEDIO";
        public string Estado { get; set; } = "PENDIENTE";
        public long ResponsableId { get; set; }
        public long? AsignadoId { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Today;
        public string Hora { get; set; } = DateTime.Now.ToString("HH:mm");
        public string Acciones { get; set; }
        public string Observaciones { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime? FechaCierre { get; set; }
        public string ResponsableNombre { get; set; }
        public string AsignadoNombre { get; set; }
        public int TotalSeguimientos { get; set; }
        public int TotalEvidencias { get; set; }
        public List<IncidenteSeguimiento> Seguimientos { get; set; } = new List<IncidenteSeguimiento>();
        public List<IncidenteEvidencia> Evidencias { get; set; } = new List<IncidenteEvidencia>();

        private const string Select =
            "SELECT i.id, i.descripcion, i.categoria, i.prioridad, i.estado, i.responsable_id, i.asignado_id, " +
            "i.fecha, i.hora, i.acciones, i.observaciones, i.fecha_cierre, i.created_at, " +
            "ISNULL(r.nombre + ' ' + r.apellido, '') AS responsable_nombre, " +
            "ISNULL(a.nombre + ' ' + a.apellido, '') AS asignado_nombre, " +
            "(SELECT COUNT(*) FROM incidente_seguimiento s WHERE s.incidente_id=i.id) AS total_seguimientos, " +
            "(SELECT COUNT(*) FROM incidente_evidencia e WHERE e.incidente_id=i.id) AS total_evidencias " +
            "FROM incidente i INNER JOIN usuario r ON i.responsable_id=r.id LEFT JOIN usuario a ON i.asignado_id=a.id ";

        private static Incidente Leer(SqlDataReader r)
        {
            return new Incidente
            {
                Id = (long)r["id"],
                Descripcion = r["descripcion"].ToString(),
                Categoria = r["categoria"].ToString(),
                Prioridad = r["prioridad"].ToString(),
                Estado = r["estado"].ToString(),
                ResponsableId = (long)r["responsable_id"],
                AsignadoId = r["asignado_id"] == DBNull.Value ? (long?)null : (long)r["asignado_id"],
                Fecha = Convert.ToDateTime(r["fecha"]),
                Hora = ((TimeSpan)r["hora"]).ToString(@"hh\:mm"),
                Acciones = r["acciones"] == DBNull.Value ? "" : r["acciones"].ToString(),
                Observaciones = r["observaciones"] == DBNull.Value ? "" : r["observaciones"].ToString(),
                FechaCierre = r["fecha_cierre"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["fecha_cierre"]),
                FechaCreacion = Convert.ToDateTime(r["created_at"]),
                ResponsableNombre = r["responsable_nombre"].ToString(),
                AsignadoNombre = r["asignado_nombre"].ToString(),
                TotalSeguimientos = Convert.ToInt32(r["total_seguimientos"]),
                TotalEvidencias = Convert.ToInt32(r["total_evidencias"])
            };
        }

        public static List<Incidente> ObtenerTodos(string estado, string categoria, string prioridad, string buscar)
        {
            var lista = new List<Incidente>();
            string sql = Select + "WHERE 1=1 ";
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                SqlCommand cmd = new SqlCommand();
                if (!string.IsNullOrWhiteSpace(estado))
                {
                    sql += "AND i.estado=@Estado ";
                    cmd.Parameters.AddWithValue("@Estado", estado);
                }
                if (!string.IsNullOrWhiteSpace(categoria))
                {
                    sql += "AND i.categoria=@Categoria ";
                    cmd.Parameters.AddWithValue("@Categoria", categoria);
                }
                if (!string.IsNullOrWhiteSpace(prioridad))
                {
                    sql += "AND i.prioridad=@Prioridad ";
                    cmd.Parameters.AddWithValue("@Prioridad", prioridad);
                }
                if (!string.IsNullOrWhiteSpace(buscar))
                {
                    sql += "AND (i.descripcion LIKE @Buscar OR i.acciones LIKE @Buscar OR i.observaciones LIKE @Buscar " +
                           "OR r.nombre + ' ' + r.apellido LIKE @Buscar OR a.nombre + ' ' + a.apellido LIKE @Buscar) ";
                    cmd.Parameters.AddWithValue("@Buscar", "%" + buscar.Trim() + "%");
                }
                sql += "ORDER BY CASE i.estado WHEN 'PENDIENTE' THEN 0 WHEN 'EN_PROCESO' THEN 1 WHEN 'RESUELTO' THEN 2 ELSE 3 END, " +
                       "i.fecha DESC, i.hora DESC, i.id DESC";
                cmd.CommandText = sql;
                cmd.Connection = con;
                con.Open();
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read()) lista.Add(Leer(r));
            }
            return lista;
        }

        public static Incidente ObtenerPorId(long id)
        {
            Incidente item = null;
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(Select + "WHERE i.id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                SqlDataReader r = cmd.ExecuteReader();
                if (r.Read()) item = Leer(r);
            }
            return item;
        }

        public static bool Crear(Incidente i, out long id, out string error)
        {
            id = 0;
            error = Validar(i);
            if (error != null) return false;
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    using (SqlTransaction tran = con.BeginTransaction())
                    {
                        SqlCommand cmd = new SqlCommand(
                            "INSERT INTO incidente (descripcion, categoria, prioridad, estado, responsable_id, asignado_id, fecha, hora, acciones, observaciones, fecha_cierre) " +
                            "VALUES (@Descripcion, @Categoria, @Prioridad, @Estado, @Responsable, @Asignado, @Fecha, @Hora, @Acciones, @Observaciones, " +
                            "CASE WHEN @Estado='CERRADO' THEN SYSDATETIME() ELSE NULL END); " +
                            "SELECT CAST(SCOPE_IDENTITY() AS BIGINT);", con, tran);
                        Parametros(cmd, i);
                        id = (long)cmd.ExecuteScalar();

                        SqlCommand seguimiento = new SqlCommand(
                            "INSERT INTO incidente_seguimiento (incidente_id, usuario_id, accion, observacion) VALUES (@Incidente, @Usuario, @Accion, @Observacion)",
                            con, tran);
                        seguimiento.Parameters.AddWithValue("@Incidente", id);
                        seguimiento.Parameters.AddWithValue("@Usuario", i.ResponsableId);
                        seguimiento.Parameters.AddWithValue("@Accion", "Incidente registrado");
                        seguimiento.Parameters.AddWithValue("@Observacion", Conexion.V(i.Acciones));
                        seguimiento.ExecuteNonQuery();
                        tran.Commit();
                    }
                }
                return true;
            }
            catch (SqlException)
            {
                error = "No se pudo registrar el incidente.";
                return false;
            }
        }

        public static bool Editar(Incidente i, out string error)
        {
            error = Validar(i);
            if (error != null) return false;
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlCommand cmd = new SqlCommand(
                        "UPDATE incidente SET descripcion=@Descripcion, categoria=@Categoria, prioridad=@Prioridad, " +
                        "estado=@Estado, asignado_id=@Asignado, fecha=@Fecha, hora=@Hora, acciones=@Acciones, " +
                        "observaciones=@Observaciones, " +
                        "fecha_cierre=CASE WHEN @Estado='CERRADO' THEN ISNULL(fecha_cierre, SYSDATETIME()) ELSE NULL END, " +
                        "updated_at=SYSDATETIME() WHERE id=@Id", con);
                    Parametros(cmd, i);
                    cmd.Parameters.AddWithValue("@Id", i.Id);
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (SqlException)
            {
                error = "No se pudo actualizar el incidente.";
                return false;
            }
        }

        public static bool CambiarEstado(long id, string estado, long usuarioId, string comentario, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(estado) || !Estados.Contains(estado))
            {
                error = "Selecciona un estado válido.";
                return false;
            }
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    using (SqlTransaction tran = con.BeginTransaction())
                    {
                        SqlCommand cmd = new SqlCommand(
                            "UPDATE incidente SET estado=@Estado, " +
                            "fecha_cierre=CASE WHEN @Estado='CERRADO' THEN ISNULL(fecha_cierre, SYSDATETIME()) ELSE NULL END, " +
                            "updated_at=SYSDATETIME() WHERE id=@Id", con, tran);
                        cmd.Parameters.AddWithValue("@Estado", estado);
                        cmd.Parameters.AddWithValue("@Id", id);
                        if (cmd.ExecuteNonQuery() == 0)
                        {
                            error = "El incidente ya no existe.";
                            tran.Rollback();
                            return false;
                        }

                        string accion = "Cambio de estado a " + EtiquetaEstado(estado);
                        SqlCommand seguimiento = new SqlCommand(
                            "INSERT INTO incidente_seguimiento (incidente_id, usuario_id, accion, observacion) VALUES (@Incidente, @Usuario, @Accion, @Observacion)",
                            con, tran);
                        seguimiento.Parameters.AddWithValue("@Incidente", id);
                        seguimiento.Parameters.AddWithValue("@Usuario", usuarioId);
                        seguimiento.Parameters.AddWithValue("@Accion", accion);
                        seguimiento.Parameters.AddWithValue("@Observacion", Conexion.V(comentario));
                        seguimiento.ExecuteNonQuery();
                        tran.Commit();
                    }
                }
                return true;
            }
            catch (SqlException)
            {
                error = "No se pudo cambiar el estado del incidente.";
                return false;
            }
        }

        public static bool Eliminar(long id)
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand("DELETE FROM incidente WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        public static Resumen ObtenerResumen()
        {
            var r = new Resumen();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT COUNT(*) AS total, " +
                    "ISNULL(SUM(CASE WHEN estado='PENDIENTE' THEN 1 ELSE 0 END),0) AS pendientes, " +
                    "ISNULL(SUM(CASE WHEN estado='EN_PROCESO' THEN 1 ELSE 0 END),0) AS en_proceso, " +
                    "ISNULL(SUM(CASE WHEN prioridad='CRITICO' AND estado IN ('PENDIENTE','EN_PROCESO') THEN 1 ELSE 0 END),0) AS criticos, " +
                    "ISNULL(SUM(CASE WHEN estado='RESUELTO' THEN 1 ELSE 0 END),0) AS resueltos, " +
                    "ISNULL(SUM(CASE WHEN estado='CERRADO' THEN 1 ELSE 0 END),0) AS cerrados " +
                    "FROM incidente", con);
                SqlDataReader lector = cmd.ExecuteReader();
                if (lector.Read())
                {
                    r.Total = Convert.ToInt32(lector["total"]);
                    r.Pendientes = Convert.ToInt32(lector["pendientes"]);
                    r.EnProceso = Convert.ToInt32(lector["en_proceso"]);
                    r.Criticos = Convert.ToInt32(lector["criticos"]);
                    r.Resueltos = Convert.ToInt32(lector["resueltos"]);
                    r.Cerrados = Convert.ToInt32(lector["cerrados"]);
                }
            }
            return r;
        }

        private static string Validar(Incidente i)
        {
            if (string.IsNullOrWhiteSpace(i.Descripcion)) return "La descripción del incidente es obligatoria.";
            if (i.Descripcion.Trim().Length > 2000) return "La descripción no puede superar los 2000 caracteres.";
            if (string.IsNullOrWhiteSpace(i.Categoria) || !Categorias.Contains(i.Categoria)) return "Selecciona una categoría válida.";
            if (string.IsNullOrWhiteSpace(i.Prioridad) || !Prioridades.Contains(i.Prioridad)) return "Selecciona una prioridad válida.";
            if (string.IsNullOrWhiteSpace(i.Estado) || !Estados.Contains(i.Estado)) return "Selecciona un estado válido.";
            if (i.Fecha == default(DateTime)) return "La fecha del incidente es obligatoria.";
            TimeSpan hora;
            if (!TimeSpan.TryParse(i.Hora, out hora)) return "La hora del incidente es obligatoria.";
            if (i.ResponsableId <= 0) return "El responsable del registro es obligatorio.";
            if ((i.Acciones ?? "").Length > 2000) return "Las acciones tomadas no pueden superar los 2000 caracteres.";
            if ((i.Observaciones ?? "").Length > 2000) return "Las observaciones no pueden superar los 2000 caracteres.";
            return null;
        }

        private static void Parametros(SqlCommand cmd, Incidente i)
        {
            TimeSpan hora;
            if (!TimeSpan.TryParse(i.Hora, out hora)) hora = DateTime.Now.TimeOfDay;
            cmd.Parameters.AddWithValue("@Descripcion", i.Descripcion.Trim());
            cmd.Parameters.AddWithValue("@Categoria", i.Categoria);
            cmd.Parameters.AddWithValue("@Prioridad", i.Prioridad);
            cmd.Parameters.AddWithValue("@Estado", i.Estado);
            cmd.Parameters.AddWithValue("@Responsable", i.ResponsableId);
            cmd.Parameters.AddWithValue("@Asignado", i.AsignadoId.HasValue && i.AsignadoId.Value > 0 ? (object)i.AsignadoId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@Fecha", i.Fecha.Date);
            cmd.Parameters.AddWithValue("@Hora", hora);
            cmd.Parameters.AddWithValue("@Acciones", Conexion.V(i.Acciones));
            cmd.Parameters.AddWithValue("@Observaciones", Conexion.V(i.Observaciones));
        }

        public static string EtiquetaCategoria(string categoria)
        {
            return categoria switch
            {
                "COCINA" => "Cocina",
                "ATENCION_CLIENTE" => "Atención al cliente",
                "CAJA" => "Caja",
                "INVENTARIO" => "Inventario",
                "INFRAESTRUCTURA" => "Infraestructura",
                "SEGURIDAD" => "Seguridad",
                _ => categoria
            };
        }

        public static string EtiquetaPrioridad(string prioridad)
        {
            return prioridad switch
            {
                "BAJO" => "Bajo",
                "MEDIO" => "Medio",
                "ALTO" => "Alto",
                "CRITICO" => "Crítico",
                _ => prioridad
            };
        }

        public static string EtiquetaEstado(string estado)
        {
            return estado switch
            {
                "PENDIENTE" => "Pendiente",
                "EN_PROCESO" => "En proceso",
                "RESUELTO" => "Resuelto",
                "CERRADO" => "Cerrado",
                _ => estado
            };
        }

        public static string ClasePrioridad(string prioridad)
        {
            return prioridad switch
            {
                "BAJO" => "pill pill-bajo",
                "MEDIO" => "pill pill-medio",
                "ALTO" => "pill pill-alto",
                "CRITICO" => "pill pill-critico",
                _ => "pill pill-categoria"
            };
        }

        public static string ClaseEstado(string estado)
        {
            return estado switch
            {
                "PENDIENTE" => "pill pill-pendiente",
                "EN_PROCESO" => "pill pill-preparacion",
                "RESUELTO" => "pill pill-disponible",
                "CERRADO" => "pill pill-cerrado",
                _ => "pill pill-categoria"
            };
        }
    }
}
