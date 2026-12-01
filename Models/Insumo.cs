using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class Insumo
    {
        public long Id { get; set; }
        public string Nombre { get; set; }
        public string Unidad { get; set; }
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }
        public bool Activo { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public List<Movimiento> Movimientos { get; set; } = new List<Movimiento>();

        public class Movimiento
        {
            public long Id { get; set; }
            public long InsumoId { get; set; }
            public string InsumoNombre { get; set; }
            public string Tipo { get; set; }
            public decimal Cantidad { get; set; }
            public string Usuario { get; set; }
            public DateTime Fecha { get; set; }
            public string Motivo { get; set; }
        }

        private const string Select =
            "SELECT id, nombre, unidad, stock_actual, stock_minimo, activo, created_at FROM insumo ";

        private static decimal Redondear(decimal valor)
        {
            return Math.Round(valor, 3, MidpointRounding.AwayFromZero);
        }

        private static Insumo Leer(SqlDataReader r)
        {
            return new Insumo
            {
                Id = (long)r["id"],
                Nombre = r["nombre"].ToString(),
                Unidad = r["unidad"].ToString(),
                StockActual = Convert.ToDecimal(r["stock_actual"]),
                StockMinimo = Convert.ToDecimal(r["stock_minimo"]),
                Activo = Convert.ToBoolean(r["activo"]),
                CreatedAt = r["created_at"] == DBNull.Value ? DateTime.Now : Convert.ToDateTime(r["created_at"])
            };
        }

        public static List<Insumo> ObtenerTodos(bool soloActivos = true)
        {
            var lista = new List<Insumo>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    Select + "WHERE @Solo = 0 OR activo = 1 ORDER BY nombre", con);
                cmd.Parameters.AddWithValue("@Solo", soloActivos ? 1 : 0);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read()) lista.Add(Leer(r));
            }
            return lista;
        }

        public static List<Insumo> ObtenerStockBajo()
        {
            var lista = new List<Insumo>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    Select + "WHERE activo = 1 AND stock_actual <= stock_minimo ORDER BY (stock_actual - stock_minimo), nombre", con);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read()) lista.Add(Leer(r));
            }
            return lista;
        }

        public static Insumo ObtenerPorId(long id)
        {
            Insumo insumo = null;
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(Select + "WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                SqlDataReader r = cmd.ExecuteReader();
                if (r.Read()) insumo = Leer(r);
                r.Close();
                if (insumo != null) insumo.Movimientos = LeerMovimientos(con, id, null);
            }
            return insumo;
        }

        public static bool ExisteNombre(string nombre, long id = 0)
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT COUNT(*) FROM insumo WHERE nombre=@N AND id<>@Id", con);
                cmd.Parameters.AddWithValue("@N", nombre.Trim());
                cmd.Parameters.AddWithValue("@Id", id);
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        public void Guardar()
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "INSERT INTO insumo (nombre, unidad, stock_actual, stock_minimo, activo) " +
                    "VALUES (@N, @U, @A, @M, 1); SELECT SCOPE_IDENTITY()", con);
                cmd.Parameters.AddWithValue("@N", Nombre.Trim());
                cmd.Parameters.AddWithValue("@U", Unidad.Trim().ToUpperInvariant());
                cmd.Parameters.AddWithValue("@A", Redondear(StockActual));
                cmd.Parameters.AddWithValue("@M", Redondear(StockMinimo));
                Id = Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        public void Actualizar()
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "UPDATE insumo SET nombre=@N, unidad=@U, stock_actual=@A, stock_minimo=@M WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@N", Nombre.Trim());
                cmd.Parameters.AddWithValue("@U", Unidad.Trim().ToUpperInvariant());
                cmd.Parameters.AddWithValue("@A", Redondear(StockActual));
                cmd.Parameters.AddWithValue("@M", Redondear(StockMinimo));
                cmd.Parameters.AddWithValue("@Id", Id);
                cmd.ExecuteNonQuery();
            }
        }

        public static void CambiarEstado(long id)
        {
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "UPDATE insumo SET activo = CASE WHEN activo=1 THEN 0 ELSE 1 END WHERE id=@Id", con);
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public static bool RegistrarMovimiento(long insumoId, string tipo, decimal cantidad, long usuarioId, string motivo, out string error)
        {
            error = null;
            tipo = (tipo ?? "").Trim().ToUpperInvariant();
            if (tipo != "ENTRADA" && tipo != "SALIDA")
            {
                error = "Selecciona un tipo de movimiento válido.";
                return false;
            }

            decimal valor = Redondear(cantidad);
            if (valor <= 0)
            {
                error = "La cantidad debe ser mayor que 0.";
                return false;
            }
            if ((motivo ?? "").Length > 255)
            {
                error = "El motivo no puede superar los 255 caracteres.";
                return false;
            }

            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlTransaction tx = con.BeginTransaction();
                try
                {
                    SqlCommand buscar = new SqlCommand(
                        "SELECT stock_actual FROM insumo WITH (UPDLOCK, ROWLOCK) WHERE id=@Id", con, tx);
                    buscar.Parameters.AddWithValue("@Id", insumoId);
                    object actual = buscar.ExecuteScalar();
                    if (actual == null)
                    {
                        tx.Rollback();
                        error = "No se encontró el insumo.";
                        return false;
                    }

                    if (tipo == "SALIDA" && Convert.ToDecimal(actual) < valor)
                    {
                        tx.Rollback();
                        error = "Stock insuficiente. Disponible: " + Convert.ToDecimal(actual).ToString("0.000") + ".";
                        return false;
                    }

                    string operacion = tipo == "ENTRADA" ? "+" : "-";
                    SqlCommand actualizar = new SqlCommand(
                        "UPDATE insumo SET stock_actual = stock_actual " + operacion + " @C WHERE id=@Id", con, tx);
                    actualizar.Parameters.AddWithValue("@C", valor);
                    actualizar.Parameters.AddWithValue("@Id", insumoId);
                    actualizar.ExecuteNonQuery();

                    SqlCommand mov = new SqlCommand(
                        "INSERT INTO movimiento_inventario (insumo_id, tipo, cantidad, usuario_id, motivo) " +
                        "VALUES (@I, @T, @C, @U, @M)", con, tx);
                    mov.Parameters.AddWithValue("@I", insumoId);
                    mov.Parameters.AddWithValue("@T", tipo);
                    mov.Parameters.AddWithValue("@C", valor);
                    mov.Parameters.AddWithValue("@U", UsuarioMovimiento(con, tx, usuarioId));
                    mov.Parameters.AddWithValue("@M", Conexion.V(string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim()));
                    mov.ExecuteNonQuery();

                    tx.Commit();
                    return true;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        public static long UsuarioMovimiento(SqlConnection con, SqlTransaction tx, long preferido)
        {
            if (preferido > 0)
            {
                SqlCommand existe = new SqlCommand("SELECT COUNT(*) FROM usuario WHERE id=@Id AND activo=1", con, tx);
                existe.Parameters.AddWithValue("@Id", preferido);
                if (Convert.ToInt32(existe.ExecuteScalar()) > 0) return preferido;
            }
            SqlCommand cmd = new SqlCommand("SELECT TOP 1 id FROM usuario WHERE activo=1 ORDER BY id", con, tx);
            object id = cmd.ExecuteScalar();
            return id == null ? 1 : Convert.ToInt64(id);
        }

        public static List<Movimiento> ObtenerMovimientos(long? insumoId)
        {
            var lista = new List<Movimiento>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                lista = LeerMovimientos(con, insumoId ?? 0, insumoId.HasValue ? 1 : 0);
            }
            return lista;
        }

        private static List<Movimiento> LeerMovimientos(SqlConnection con, long insumoId, int? filtrar)
        {
            var lista = new List<Movimiento>();
            SqlCommand cmd = new SqlCommand(
                "SELECT TOP 200 m.id, m.insumo_id, i.nombre AS insumo, m.tipo, m.cantidad, " +
                "u.nombre + ' ' + u.apellido AS usuario, m.fecha, m.motivo " +
                "FROM movimiento_inventario m INNER JOIN insumo i ON m.insumo_id=i.id " +
                "INNER JOIN usuario u ON m.usuario_id=u.id " +
                "WHERE @Filtrar = 0 OR m.insumo_id=@Id ORDER BY m.fecha DESC, m.id DESC", con);
            cmd.Parameters.AddWithValue("@Filtrar", filtrar.HasValue ? filtrar.Value : 0);
            cmd.Parameters.AddWithValue("@Id", insumoId);
            SqlDataReader r = cmd.ExecuteReader();
            while (r.Read())
            {
                lista.Add(new Movimiento
                {
                    Id = (long)r["id"],
                    InsumoId = (long)r["insumo_id"],
                    InsumoNombre = r["insumo"].ToString(),
                    Tipo = r["tipo"].ToString(),
                    Cantidad = Convert.ToDecimal(r["cantidad"]),
                    Usuario = r["usuario"] as string,
                    Fecha = Convert.ToDateTime(r["fecha"]),
                    Motivo = r["motivo"] as string
                });
            }
            r.Close();
            return lista;
        }

        public static List<RecetaItem> ObtenerReceta(long platoId)
        {
            var lista = new List<RecetaItem>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT i.id, i.nombre, i.unidad, ISNULL(pi.cantidad, 0) AS cantidad " +
                    "FROM insumo i LEFT JOIN plato_insumo pi ON pi.insumo_id=i.id AND pi.plato_id=@P " +
                    "WHERE i.activo=1 ORDER BY i.nombre", con);
                cmd.Parameters.AddWithValue("@P", platoId);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read())
                {
                    lista.Add(new RecetaItem
                    {
                        InsumoId = (long)r["id"],
                        InsumoNombre = r["nombre"].ToString(),
                        Unidad = r["unidad"].ToString(),
                        Cantidad = Convert.ToDecimal(r["cantidad"])
                    });
                }
            }
            return lista;
        }

        public static bool GuardarReceta(long platoId, List<RecetaItem> items, out string error)
        {
            error = null;
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlTransaction tx = con.BeginTransaction();
                try
                {
                    SqlCommand plato = new SqlCommand("SELECT COUNT(*) FROM plato WHERE id=@Id", con, tx);
                    plato.Parameters.AddWithValue("@Id", platoId);
                    if (Convert.ToInt32(plato.ExecuteScalar()) == 0)
                    {
                        tx.Rollback();
                        error = "No se encontró el plato.";
                        return false;
                    }

                    var vistos = new HashSet<long>();
                    foreach (var item in items ?? new List<RecetaItem>())
                    {
                        if (item == null || item.InsumoId <= 0) continue;
                        if (item.Cantidad < 0)
                        {
                            tx.Rollback();
                            error = "La cantidad de la receta no puede ser negativa.";
                            return false;
                        }
                        if (!vistos.Add(item.InsumoId)) continue;
                        if (item.Cantidad == 0) continue;

                        SqlCommand valido = new SqlCommand(
                            "SELECT COUNT(*) FROM insumo WHERE id=@Id AND activo=1", con, tx);
                        valido.Parameters.AddWithValue("@Id", item.InsumoId);
                        if (Convert.ToInt32(valido.ExecuteScalar()) == 0)
                        {
                            tx.Rollback();
                            error = "Uno de los insumos de la receta no existe o está inactivo.";
                            return false;
                        }
                    }

                    SqlCommand borrar = new SqlCommand("DELETE FROM plato_insumo WHERE plato_id=@P", con, tx);
                    borrar.Parameters.AddWithValue("@P", platoId);
                    borrar.ExecuteNonQuery();

                    var insertados = new HashSet<long>();
                    foreach (var item in items ?? new List<RecetaItem>())
                    {
                        if (item == null || item.InsumoId <= 0 || item.Cantidad <= 0) continue;
                        if (!insertados.Add(item.InsumoId)) continue;
                        SqlCommand insertar = new SqlCommand(
                            "INSERT INTO plato_insumo (plato_id, insumo_id, cantidad) VALUES (@P, @I, @C)", con, tx);
                        insertar.Parameters.AddWithValue("@P", platoId);
                        insertar.Parameters.AddWithValue("@I", item.InsumoId);
                        insertar.Parameters.AddWithValue("@C", Redondear(item.Cantidad));
                        insertar.ExecuteNonQuery();
                    }

                    tx.Commit();
                    return true;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        public static Dictionary<long, int> ObtenerConteoRecetas()
        {
            var resultado = new Dictionary<long, int>();
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand("SELECT plato_id, COUNT(*) AS cantidad FROM plato_insumo GROUP BY plato_id", con);
                SqlDataReader r = cmd.ExecuteReader();
                while (r.Read()) resultado[(long)r["plato_id"]] = Convert.ToInt32(r["cantidad"]);
            }
            return resultado;
        }
    }
}
