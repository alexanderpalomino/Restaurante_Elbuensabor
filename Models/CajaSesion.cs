using Microsoft.Data.SqlClient;

namespace ElBuenSabor.Models
{
    public class CajaSesion
    {
        public long Id { get; set; }
        public long CajeroId { get; set; }
        public string CajeroNombre { get; set; }
        public DateTime FechaApertura { get; set; }
        public decimal MontoInicial { get; set; }
        public DateTime? FechaCierre { get; set; }
        public decimal? MontoFinal { get; set; }
        public decimal? Diferencia { get; set; }
        public decimal TotalEfectivo { get; set; }
        public decimal TotalYapePlin { get; set; }
        public decimal TotalTarjeta { get; set; }

        public string Estado { get { return FechaCierre.HasValue ? "CERRADA" : "ABIERTA"; } }
        public decimal TotalVentas { get { return TotalEfectivo + TotalYapePlin + TotalTarjeta; } }
        public decimal MontoEsperado { get { return MontoInicial + TotalEfectivo; } }

        public static CajaSesion ObtenerAbierta(long cajeroId)
        {
            CajaSesion sesion = null;
            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlCommand cmd = new SqlCommand(
                    "SELECT s.id, s.cajero_id, u.nombre + ' ' + u.apellido AS cajero, s.fecha_apertura, s.monto_inicial, " +
                    "s.fecha_cierre, s.monto_final, s.diferencia FROM caja_sesion s " +
                    "INNER JOIN usuario u ON s.cajero_id = u.id " +
                    "WHERE s.cajero_id=@C AND s.fecha_cierre IS NULL", con);
                cmd.Parameters.AddWithValue("@C", cajeroId);
                SqlDataReader r = cmd.ExecuteReader();
                if (r.Read()) sesion = Leer(r);
                r.Close();
                if (sesion != null) CalcularResumen(con, null, sesion);
            }
            return sesion;
        }

        public static bool Abrir(long cajeroId, decimal montoInicial, out string error)
        {
            error = null;
            if (montoInicial < 0)
            {
                error = "El monto inicial no puede ser negativo.";
                return false;
            }

            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.Cadena))
                {
                    con.Open();
                    SqlTransaction tx = con.BeginTransaction();
                    SqlCommand existe = new SqlCommand(
                        "SELECT COUNT(*) FROM caja_sesion WHERE cajero_id=@C AND fecha_cierre IS NULL", con, tx);
                    existe.Parameters.AddWithValue("@C", cajeroId);
                    if (Convert.ToInt32(existe.ExecuteScalar()) > 0)
                    {
                        tx.Rollback();
                        error = "Ya tienes una caja abierta. Ciérrala antes de abrir otra.";
                        return false;
                    }

                    SqlCommand cmd = new SqlCommand(
                        "INSERT INTO caja_sesion (cajero_id, monto_inicial) VALUES (@C, @M)", con, tx);
                    cmd.Parameters.AddWithValue("@C", cajeroId);
                    cmd.Parameters.AddWithValue("@M", Math.Round(montoInicial, 2, MidpointRounding.AwayFromZero));
                    cmd.ExecuteNonQuery();
                    tx.Commit();
                    return true;
                }
            }
            catch (SqlException)
            {
                error = "No se pudo abrir la caja. Verifica la conexión con la base de datos.";
                return false;
            }
        }

        public static bool Cerrar(long sesionId, decimal montoFinal, out string error)
        {
            error = null;
            if (montoFinal < 0)
            {
                error = "El monto final no puede ser negativo.";
                return false;
            }

            using (SqlConnection con = new SqlConnection(Conexion.Cadena))
            {
                con.Open();
                SqlTransaction tx = con.BeginTransaction();
                try
                {
                    SqlCommand buscar = new SqlCommand(
                        "SELECT id, monto_inicial FROM caja_sesion WHERE id=@Id AND fecha_cierre IS NULL", con, tx);
                    buscar.Parameters.AddWithValue("@Id", sesionId);
                    SqlDataReader r = buscar.ExecuteReader();
                    long id = 0;
                    decimal inicial = 0;
                    if (r.Read())
                    {
                        id = (long)r["id"];
                        inicial = Convert.ToDecimal(r["monto_inicial"]);
                    }
                    r.Close();
                    if (id == 0)
                    {
                        tx.Rollback();
                        error = "La caja ya está cerrada o no existe.";
                        return false;
                    }

                    var sesion = new CajaSesion { Id = id, MontoInicial = inicial };
                    CalcularResumen(con, tx, sesion);
                    decimal final = Math.Round(montoFinal, 2, MidpointRounding.AwayFromZero);
                    decimal diferencia = Math.Round(final - sesion.MontoEsperado, 2, MidpointRounding.AwayFromZero);

                    SqlCommand cmd = new SqlCommand(
                        "UPDATE caja_sesion SET fecha_cierre=SYSDATETIME(), monto_final=@F, diferencia=@D WHERE id=@Id", con, tx);
                    cmd.Parameters.AddWithValue("@F", final);
                    cmd.Parameters.AddWithValue("@D", diferencia);
                    cmd.Parameters.AddWithValue("@Id", id);
                    cmd.ExecuteNonQuery();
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

        private static void CalcularResumen(SqlConnection con, SqlTransaction tx, CajaSesion sesion)
        {
            SqlCommand cmd = new SqlCommand(
                "SELECT ISNULL(SUM(CASE WHEN pm.metodo='EFECTIVO' THEN pm.monto ELSE 0 END),0) AS efectivo, " +
                "ISNULL(SUM(CASE WHEN pm.metodo='YAPE_PLIN' THEN pm.monto ELSE 0 END),0) AS yape, " +
                "ISNULL(SUM(CASE WHEN pm.metodo='TARJETA_POS' THEN pm.monto ELSE 0 END),0) AS tarjeta " +
                "FROM pago_metodo pm INNER JOIN pago p ON pm.pago_id = p.id " +
                "WHERE p.caja_sesion_id=@Id", con, tx);
            cmd.Parameters.AddWithValue("@Id", sesion.Id);
            SqlDataReader r = cmd.ExecuteReader();
            if (r.Read())
            {
                sesion.TotalEfectivo = Convert.ToDecimal(r["efectivo"]);
                sesion.TotalYapePlin = Convert.ToDecimal(r["yape"]);
                sesion.TotalTarjeta = Convert.ToDecimal(r["tarjeta"]);
            }
            r.Close();
        }

        private static CajaSesion Leer(SqlDataReader r)
        {
            return new CajaSesion
            {
                Id = (long)r["id"],
                CajeroId = (long)r["cajero_id"],
                CajeroNombre = r["cajero"] == DBNull.Value ? "" : r["cajero"].ToString(),
                FechaApertura = Convert.ToDateTime(r["fecha_apertura"]),
                MontoInicial = Convert.ToDecimal(r["monto_inicial"]),
                FechaCierre = r["fecha_cierre"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["fecha_cierre"]),
                MontoFinal = r["monto_final"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r["monto_final"]),
                Diferencia = r["diferencia"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r["diferencia"])
            };
        }
    }
}
